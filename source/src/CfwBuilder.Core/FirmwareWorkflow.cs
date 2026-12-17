using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using CfwBuilder.Filesystem;

namespace CfwBuilder;

public enum IntegrationProfile
{
    Public,
    Developer,
}

public sealed class DeveloperTools
{
    public string? ExtractorPath { get; init; }
    public string? MediaTekContainer { get; init; }
    public string? SonyContainer { get; init; }
    public string? IdTemplate { get; init; }
}

public sealed class WorkflowRequest
{
    public required IntegrationProfile Profile { get; init; }
    public required string OfficialFirmwareZip { get; init; }
    public required string WorkDirectory { get; init; }
    public string? DistributionImage { get; init; }
    public DeveloperTools? Developer { get; init; }
}

public sealed class WorkflowReport
{
    public required bool InstallablePackageProduced { get; init; }
    public required string Summary { get; init; }
    public required string ExtractedDirectory { get; init; }
    public required IReadOnlyList<StageResult> Stages { get; init; }
}

public sealed class ExtractorResult
{
    public required int ExitCode { get; init; }
    public required string Output { get; init; }
    public required string OutputDirectory { get; init; }
}

/// <summary>
/// Moves an official zip through the stages this Builder can perform.
/// The local extractor is referenced from a developer configuration and is not copied.
/// </summary>
public static class FirmwareWorkflow
{
    public static WorkflowReport Run(WorkflowRequest request, CancellationToken cancellationToken = default)
    {
        var stages = new List<StageResult>();
        var extracted = Path.Combine(request.WorkDirectory, "extracted");
        Directory.CreateDirectory(request.WorkDirectory);
        var started = File.GetLastWriteTimeUtc(request.OfficialFirmwareZip);
        var before = Hashing.Sha256File(request.OfficialFirmwareZip, cancellationToken);

        try
        {
            ExtractMembers(request.OfficialFirmwareZip, extracted, cancellationToken);
        }
        catch (InvalidDataException ex)
        {
            stages.Add(Failed("extract-zip", "Extract official zip", ex.Message));
            return Report(false, ex.Message, extracted, stages);
        }

        var after = Hashing.Sha256File(request.OfficialFirmwareZip, cancellationToken);
        var unchanged = before == after && started == File.GetLastWriteTimeUtc(request.OfficialFirmwareZip);
        stages.Add(unchanged
            ? Passed("extract-zip", "Extract official zip", "Four members were copied to the work directory. The official zip was not modified.")
            : Failed("extract-zip", "Extract official zip", "The official zip changed while it was being read."));

        foreach (var member in OfficialFirmware.Members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = Path.Combine(extracted, Path.GetFileName(member.EntryName));
            var hash = Hashing.Sha256File(file, cancellationToken);
            if (!string.Equals(hash, member.Sha256, StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length != member.Size)
            {
                stages.Add(Failed("validate-members", "Validate extracted members", Path.GetFileName(member.EntryName) + " does not match the official member."));
                return Report(false, "Extracted members do not match the official zip.", extracted, stages);
            }
        }

        stages.Add(Passed("validate-members", "Validate extracted members", "The four extracted members match the official sizes and SHA-256 values."));
        stages.Add(DescribeFilesystem(request.DistributionImage));
        stages.Add(DescribeContainers(request));
        stages.Add(Blocked(
            "update-archive",
            "Create UPDATE archive",
            "The archive writer can store the four UPDATE member names. It was not given encrypted CFW members, so no installable archive was written."));
        return Report(
            false,
            "Official members extracted and validated. No player update was produced.",
            extracted,
            stages);
    }

    public static void WriteUpdateArchive(string archivePath, IReadOnlyDictionary<string, byte[]> members)
    {
        var expected = OfficialFirmware.Members.Select(member => member.EntryName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (members.Count != expected.Count || members.Keys.Any(name => !expected.Contains(name)))
            throw new ArgumentException("An UPDATE archive requires the four official member names and no others.");

        var directory = Path.GetDirectoryName(Path.GetFullPath(archivePath));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        if (File.Exists(archivePath))
            File.Delete(archivePath);
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        foreach (var member in OfficialFirmware.Members)
        {
            var entry = archive.CreateEntry(member.EntryName, CompressionLevel.NoCompression);
            entry.LastWriteTime = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
            using var stream = entry.Open();
            stream.Write(members[member.EntryName]);
        }
    }

    public static ExtractorResult OpenWithLocalExtractor(string extractorPath, string inputFile, string outputDirectory, CancellationToken cancellationToken = default)
    {
        var extractor = Path.GetFullPath(extractorPath);
        var input = Path.GetFullPath(inputFile);
        var output = Path.GetFullPath(outputDirectory);
        if (!File.Exists(extractor))
            throw new FileNotFoundException("The local extractor was not found.", extractor);
        if (IsInsideBuilder(extractor) || IsInsideBuilder(output))
            throw new InvalidOperationException("The local extractor and its output stay outside the Builder directory.");
        if (extractor.Contains("keys.ukf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The workflow does not accept a key file.");
        Directory.CreateDirectory(output);

        var start = new ProcessStartInfo
        {
            FileName = extractor,
            WorkingDirectory = output,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(input);
        start.ArgumentList.Add(output);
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
            throw new InvalidOperationException("The local extractor did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(60_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The local extractor did not finish within 60 seconds.");
        }

        process.WaitForExit();
        cancellationToken.ThrowIfCancellationRequested();
        return new ExtractorResult
        {
            ExitCode = process.ExitCode,
            Output = stdout + stderr.ToString(),
            OutputDirectory = output,
        };
    }

    private static void ExtractMembers(string zipPath, string extractedDirectory, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(extractedDirectory);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var member in OfficialFirmware.Members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.GetEntry(member.EntryName.Replace('\\', '/'))
                ?? throw new InvalidDataException("The official zip is missing " + member.EntryName + ".");
            var destination = Path.Combine(extractedDirectory, Path.GetFileName(member.EntryName));
            using var input = entry.Open();
            using var output = File.Create(destination);
            input.CopyTo(output);
        }
    }

    private static StageResult DescribeFilesystem(string? distributionImage)
    {
        if (string.IsNullOrWhiteSpace(distributionImage))
        {
            return Passed(
                "filesystem",
                "Filesystem assembly",
                "The existing distribution assembler was not run again. It remains a separate stage and its image is not an UPDATE member.");
        }

        if (!File.Exists(distributionImage) || !string.Equals(Path.GetFileName(distributionImage), FilesystemAssembler.ImageName, StringComparison.OrdinalIgnoreCase))
        {
            return Failed("filesystem", "Filesystem assembly", "The distribution image is missing or is not named distribution.squashfs.");
        }

        return Passed("filesystem", "Filesystem assembly", "distribution.squashfs is present. It is not written into an UPDATE archive.");
    }

    private static StageResult DescribeContainers(WorkflowRequest request)
    {
        if (request.Profile == IntegrationProfile.Public || request.Developer is null)
        {
            return Blocked(
                "open-container",
                "Open official members",
                "The public configuration does not use the local extractor. The prepared MediaTek and MSB19 containers are not produced from the zip by this application.");
        }

        var tools = request.Developer;
        var present = new List<string>();
        if (ExistsOutside(tools.ExtractorPath))
            present.Add("extractor");
        if (ExistsOutside(tools.MediaTekContainer))
            present.Add("MediaTek container");
        if (ExistsOutside(tools.SonyContainer))
            present.Add("MSB19 container");
        if (ExistsOutside(tools.IdTemplate))
            present.Add("ID template");
        if (present.Count == 0)
        {
            return Blocked(
                "open-container",
                "Open official members",
                "The developer configuration does not point at a local extractor or prepared container.");
        }

        return Blocked(
            "open-container",
            "Open official members",
            "Local files are available and were not copied: " + string.Join(", ", present) + ". Opening a member is a separate call. The official M19.R.0181 zip is the firmware input.");
    }

    private static bool ExistsOutside(string? path)
    {
        return !string.IsNullOrWhiteSpace(path) && File.Exists(path) && !IsInsideBuilder(path);
    }

    private static bool IsInsideBuilder(string path)
    {
        var full = Path.GetFullPath(path);
        return full.Contains($"{Path.DirectorySeparatorChar}CFW_Builder{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
    }

    private static WorkflowReport Report(bool produced, string summary, string extracted, List<StageResult> stages)
    {
        return new WorkflowReport
        {
            InstallablePackageProduced = produced,
            Summary = summary,
            ExtractedDirectory = extracted,
            Stages = stages,
        };
    }

    private static StageResult Passed(string id, string title, string detail) => new()
    {
        Id = id,
        Title = title,
        Status = StageStatus.Passed,
        Detail = detail,
    };

    private static StageResult Failed(string id, string title, string detail) => new()
    {
        Id = id,
        Title = title,
        Status = StageStatus.Failed,
        Detail = detail,
    };

    private static StageResult Blocked(string id, string title, string detail) => new()
    {
        Id = id,
        Title = title,
        Status = StageStatus.Blocked,
        Detail = detail,
    };
}
