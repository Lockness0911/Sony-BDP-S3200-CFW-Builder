using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using CfwBuilder.Filesystem;
using CfwBuilder.SquashFs;

namespace CfwBuilder;

public sealed class StockPrepareRequest
{
    public required string OfficialFirmwareZip { get; init; }
    public required string WorkDirectory { get; init; }
    public required string PythonPath { get; init; }
    public required string OpenSslDirectory { get; init; }
    public required string OriginalToolsDirectory { get; init; }
    public required string ExtractorPath { get; init; }
}

public sealed class StockPrepareReport
{
    public required bool InstallablePackageProduced { get; init; }
    public required string Summary { get; init; }
    public required IReadOnlyList<StageResult> Stages { get; init; }
}

/// <summary>
/// Developer-only preparation from the official zip. Tools and key material stay where they are.
/// Output is written only to the caller’s work directory.
/// </summary>
public static class StockWorkflow
{
    public static StockPrepareReport Prepare(StockPrepareRequest request, CancellationToken cancellationToken = default)
    {
        var work = Path.GetFullPath(request.WorkDirectory);
        var tools = Path.GetFullPath(request.OriginalToolsDirectory);
        RefuseInsideBuilder(work, "work directory");
        RefuseInsideBuilder(tools, "original tools");
        RefuseInsideBuilder(Path.GetFullPath(request.ExtractorPath), "extractor");
        Directory.CreateDirectory(work);
        var stages = new List<StageResult>();
        var extracted = Path.Combine(work, "extracted");
        var decrypted = Path.Combine(work, "decrypted");
        Directory.CreateDirectory(decrypted);
        Extract(request.OfficialFirmwareZip, extracted, cancellationToken);

        var main = Decrypt(request, Path.Combine(extracted, "MSB19-FW.BIN"), Path.Combine(decrypted, "MSB19-FW.BIN.dec"), cancellationToken);
        stages.Add(HeaderStage("decrypt-main", "Decrypt main member", main));
        var multiboot = Decrypt(request, Path.Combine(extracted, "MSB19-FW_MB.BIN"), Path.Combine(decrypted, "MSB19-FW_MB.BIN.dec"), cancellationToken);
        stages.Add(HeaderStage("decrypt-multiboot", "Decrypt multiboot member", multiboot));
        var identity = Decrypt(request, Path.Combine(extracted, "MSB19-FW.ID"), Path.Combine(decrypted, "MSB19-FW.ID.dec"), cancellationToken);
        stages.Add(identity.StartsWith("MSB19", StringComparison.Ordinal) && identity.Contains("M19.R.0181", StringComparison.Ordinal)
            ? Passed("decrypt-id", "Decrypt ID member", "The official ID member decrypts to an MSB19 record containing M19.R.0181.")
            : Failed("decrypt-id", "Decrypt ID member", "The decrypted ID member does not contain the M19.R.0181 record."));

        var opened = Path.Combine(work, "opened");
        var extractedComponent = FirmwareWorkflow.OpenWithLocalExtractor(
            request.ExtractorPath,
            Path.Combine(extracted, "MSB19-FW.BIN"),
            opened,
            cancellationToken);
        if (extractedComponent.ExitCode != 0)
        {
            stages.Add(Failed("mediatek-layout", "Read stock MediaTek layout", "The local extractor did not finish the main member."));
            return Finish(stages);
        }

        var component = Path.Combine(opened, "4.bin");
        var listed = Run(
            request.PythonPath,
            tools,
            request.OpenSslDirectory,
            new[] { Path.Combine(tools, "mtk_repack.py"), component, "--list" },
            cancellationToken);
        if (listed.ExitCode != 0 || !TryReadRootfs(listed.Output, out var offset, out var capacity))
        {
            stages.Add(Failed("mediatek-layout", "Read stock MediaTek layout", "rootfs_normal_1 was not listed in the stock MediaTek image."));
            return Finish(stages);
        }

        var super = ReadSuperblock(component, offset);
        if (!super.IsGzipSquashFs)
        {
            stages.Add(Failed("mediatek-layout", "Read stock MediaTek layout", "The stock rootfs is not a gzip SquashFS 4 image."));
            return Finish(stages);
        }

        stages.Add(Passed(
            "mediatek-layout",
            "Read stock MediaTek layout",
            "rootfs_normal_1 is a " + capacity + " byte gzip SquashFS 4 image. " + super.BytesUsed + " bytes are used."));
        var wad = ComponentResources.LoadPermitted().Single(item => item.Component.FileName == "doom1.wad").Bytes.Length;
        var free = capacity - super.BytesUsed;
        stages.Add(Blocked(
            "overlay-rootfs",
            "Apply the public manifest to stock",
            "The stock rootfs has " + free + " bytes free in its partition. doom1.wad is " + wad +
            " bytes. " + DescribeStockPaths(component, offset, super.BytesUsed) +
            " The manifest is not a player rootfs, so it was not written over rootfs_normal_1."));
        return Finish(stages);
    }

    private static string Decrypt(StockPrepareRequest request, string source, string destination, CancellationToken cancellationToken)
    {
        var ran = Run(
            request.PythonPath,
            request.OriginalToolsDirectory,
            request.OpenSslDirectory,
            new[] { Path.Combine(request.OriginalToolsDirectory, "sony_crypto.py"), "--mode", "decrypt", source, destination },
            cancellationToken);
        if (ran.ExitCode != 0 || !File.Exists(destination))
            throw new InvalidOperationException("The local decrypt tool did not write " + Path.GetFileName(destination) + ".");
        var header = new byte[48];
        using (var stream = File.OpenRead(destination))
            stream.ReadExactly(header);
        return Encoding.ASCII.GetString(header);
    }

    private static (int ExitCode, string Output) Run(
        string python,
        string workingDirectory,
        string openSslDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = python,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        var current = Environment.GetEnvironmentVariable("PATH") ?? "";
        start.Environment["PATH"] = openSslDirectory + Path.PathSeparator + current;
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
                stdout.AppendLine(eventArgs.Data);
        };
        process.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
                stderr.AppendLine(eventArgs.Data);
        };
        if (!process.Start())
            throw new InvalidOperationException("Python did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(120_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("A local firmware tool did not finish within 120 seconds.");
        }

        process.WaitForExit();
        cancellationToken.ThrowIfCancellationRequested();
        return (process.ExitCode, stdout + stderr.ToString());
    }

    private static bool TryReadRootfs(string listing, out long offset, out long capacity)
    {
        offset = 0;
        capacity = 0;
        foreach (var line in listing.Split('\n'))
        {
            var name = line.IndexOf("rootfs_normal_1", StringComparison.Ordinal);
            var offsetMark = line.IndexOf("offset=0x", StringComparison.Ordinal);
            var sizeMark = line.IndexOf("size=", StringComparison.Ordinal);
            if (name < 0 || offsetMark < 0 || sizeMark < 0)
                continue;
            var offsetText = line[(offsetMark + "offset=0x".Length)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            var sizeText = line[(sizeMark + "size=".Length)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            offset = long.Parse(offsetText, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            capacity = long.Parse(sizeText, CultureInfo.InvariantCulture);
            return true;
        }

        return false;
    }

    private static string DescribeStockPaths(string component, long offset, long bytesUsed)
    {
        try
        {
            using var slice = new MemoryStream();
            using (var stream = File.OpenRead(component))
            {
                stream.Position = offset;
                var buffer = new byte[81920];
                var left = bytesUsed;
                while (left > 0)
                {
                    var read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (read == 0)
                        break;
                    slice.Write(buffer, 0, read);
                    left -= read;
                }
            }

            slice.Position = 0;
            var image = SquashArchive.Read(slice);
            var missing = ComponentPlacement.All.Count(rule => !ContainsPath(image.Root, rule.Destination));
            return missing + " of " + ComponentPlacement.All.Count + " public manifest paths are absent from the stock rootfs.";
        }
        catch (InvalidDataException ex)
        {
            return "The Builder filesystem reader stopped on the stock rootfs: " + ex.Message;
        }
    }

    private static bool ContainsPath(SquashNode node, string path)
    {
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (node.Kind != SquashKind.Directory)
                return false;
            var child = node.Children.FirstOrDefault(item => item.Name == part);
            if (child is null)
                return false;
            node = child;
        }

        return true;
    }

    private static (bool IsGzipSquashFs, long BytesUsed) ReadSuperblock(string path, long offset)
    {
        var super = new byte[96];
        using var stream = File.OpenRead(path);
        stream.Position = offset;
        stream.ReadExactly(super);
        var magic = Encoding.ASCII.GetString(super, 0, 4) == "hsqs";
        var compression = BitConverter.ToUInt16(super, 20);
        var major = BitConverter.ToUInt16(super, 28);
        var bytesUsed = BitConverter.ToInt64(super, 40);
        return (magic && compression == 1 && major == 4, bytesUsed);
    }

    private static void Extract(string zipPath, string directory, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(directory);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var member in OfficialFirmware.Members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.GetEntry(member.EntryName.Replace('\\', '/'))
                ?? throw new InvalidDataException("The official zip is missing " + member.EntryName + ".");
            using var input = entry.Open();
            using var output = File.Create(Path.Combine(directory, Path.GetFileName(member.EntryName)));
            input.CopyTo(output);
        }
    }

    private static void RefuseInsideBuilder(string path, string label)
    {
        if (path.Contains($"{Path.DirectorySeparatorChar}CFW_Builder{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The " + label + " must stay outside the Builder directory.");
    }

    private static StockPrepareReport Finish(List<StageResult> stages)
    {
        return new StockPrepareReport
        {
            InstallablePackageProduced = false,
            Summary = "Stock members were opened. No player update was produced.",
            Stages = stages,
        };
    }

    private static StageResult HeaderStage(string id, string title, string header)
    {
        return header.StartsWith("MSB19", StringComparison.Ordinal) && header.Contains("M19.R.0181", StringComparison.Ordinal)
            ? Passed(id, title, "The decrypted member is an MSB19 container and its version field is M19.R.0181.")
            : Failed(id, title, "The decrypted member does not have the M19.R.0181 MSB19 header.");
    }

    private static StageResult Passed(string id, string title, string detail) => new()
    {
        Id = id, Title = title, Status = StageStatus.Passed, Detail = detail,
    };

    private static StageResult Failed(string id, string title, string detail) => new()
    {
        Id = id, Title = title, Status = StageStatus.Failed, Detail = detail,
    };

    private static StageResult Blocked(string id, string title, string detail) => new()
    {
        Id = id, Title = title, Status = StageStatus.Blocked, Detail = detail,
    };
}
