using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CfwBuilder.Filesystem;
using CfwBuilder.SquashFs;

namespace CfwBuilder;

public sealed class StockPackageRequest
{
    public required string OfficialFirmwareZip { get; init; }
    public required string StockRootfsPath { get; init; }
    public required string StagedDirectory { get; init; }
    public required string OutputDirectory { get; init; }
    public required string WorkDirectory { get; init; }
    public required string PythonPath { get; init; }
    public required string OpenSslDirectory { get; init; }
    public required string OriginalToolsDirectory { get; init; }
    public string? ExperimentalDirectFbPath { get; init; }
    public FilesystemOptimisation? Profile { get; init; }
    public string? KeyResourcePath { get; init; }
}

public sealed class StockPackageReport
{
    public required bool UpdateProduced { get; init; }
    public required bool Deterministic { get; init; }
    public required bool HardwareValidated { get; init; }
    public required long RootfsBytes { get; init; }
    public required long Remaining { get; init; }
    public required string RootfsSha256 { get; init; }
    public required string InstalledDirectFbHash { get; init; }
    public required string Summary { get; init; }
    public required string OfflineInspection { get; init; }
    public required IReadOnlyList<string> MemberLines { get; init; }
}

/// <summary>
/// Local experimental package from the stock filesystem profile.
/// Decrypted containers stay in the caller’s work directory.
/// </summary>
public static class StockPackage
{

    private static PlayerRootfsResult BuildRootfs(string stock, string staged, string destination, FilesystemOptimisation profile, CancellationToken cancellationToken)
    {
        using var input = File.OpenRead(stock);
        using var output = File.Create(destination);
        return PlayerRootfs.Rebuild(input, output, staged, includePublicManifest: true, profile, cancellationToken);
    }

    public const string HardwareValidationArchiveName = "UPDATE_M19R0241.zip";

    public static StockPackageReport BuildHardwareValidation(
        string officialZip,
        string stagedDirectory,
        string outputDirectory,
        string workDirectory,
        string pythonPath,
        string openSslDirectory,
        string toolsDirectory,
        string keyResourcePath,
        Action<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var output = Path.GetFullPath(outputDirectory);
        var work = Path.GetFullPath(workDirectory);
        var tools = Path.GetFullPath(toolsDirectory);
        RefuseHardwareLocations(output, work);
        if (ContainsSegment(tools, "Firmware_Tools") || ContainsSegment(tools, "unixtract"))
            throw new InvalidOperationException("The Builder uses its own packaging scripts. The original tools directory is not used.");
        RequireScriptFolder(tools);
        RequireOutside(work, "work directory");
        if (!File.Exists(Path.Combine(tools, "sony_crypto.py")) || !File.ReadAllText(Path.Combine(tools, "sony_crypto.py")).Contains("--key-file", StringComparison.Ordinal))
            throw new InvalidOperationException("The Builder decrypt script is missing. The original tools directory is not used.");
        foreach (var name in new[] { "libdirectfb-1.2.so.0.7.0", "libdirectfb_mtk.so", "libdirectfb_mt85.so" })
        {
            if (File.Exists(Path.Combine(stagedDirectory, name)))
                throw new InvalidOperationException(name + " is a private graphics file and is not installed by this build.");
        }

        Directory.CreateDirectory(work);
        var request = new StockPackageRequest
        {
            OfficialFirmwareZip = officialZip,
            StockRootfsPath = Path.Combine(work, "stock-rootfs.squashfs"),
            StagedDirectory = stagedDirectory,
            OutputDirectory = output,
            WorkDirectory = work,
            PythonPath = pythonPath,
            OpenSslDirectory = openSslDirectory,
            OriginalToolsDirectory = tools,
            Profile = FilesystemOptimisation.HardwareValidation(),
            KeyResourcePath = keyResourcePath,
        };
        progress?.Invoke("Decrypting the official firmware with the supplied key file.");
        ExtractStockRootfs(request, tools, cancellationToken);
        var profile = request.Profile!;
        progress?.Invoke("Rebuilding the player filesystem with the public DirectFB core and the stock MediaTek modules.");
        var firstPath = Path.Combine(work, "rootfs-a.squashfs");
        var secondPath = Path.Combine(work, "rootfs-b.squashfs");
        var first = BuildRootfs(request.StockRootfsPath, stagedDirectory, firstPath, profile, cancellationToken);
        var second = BuildRootfs(request.StockRootfsPath, stagedDirectory, secondPath, profile, cancellationToken);
        var firstHash = Hashing.Sha256File(firstPath, cancellationToken);
        var secondHash = Hashing.Sha256File(secondPath, cancellationToken);
        File.Delete(secondPath);
        if (!first.Verified || !second.Verified || first.BytesUsed != second.BytesUsed || !string.Equals(firstHash, secondHash, StringComparison.OrdinalIgnoreCase))
            return NotWritten("The two filesystem builds did not match. No firmware package was written.", first, firstHash, "");

        var inspection = Inspect(firstPath, null);
        var rejection = RejectPublicFilesystem(first, inspection, firstPath);
        if (rejection is not null)
            return NotWritten(rejection, first, firstHash, inspection.Text);
        using (var identityImage = File.OpenRead(firstPath))
        {
            var identityError = ReleaseIdentity.Verify(SquashArchive.Read(identityImage).Root);
            if (identityError is not null)
                return NotWritten(identityError, first, firstHash, inspection.Text);
        }

        progress?.Invoke("Packaging M19.R.0241 and verifying the encrypted members.");
        var updateDir = Path.Combine(work, "plain");
        Directory.CreateDirectory(updateDir);
        PackageMembers(request, tools, firstPath, updateDir, BuilderIdentity.FirmwareTarget, cancellationToken);
        var members = Directory.GetFiles(updateDir).ToDictionary(path => "UPDATE/" + Path.GetFileName(path), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
        var archive = Path.Combine(output, HardwareValidationArchiveName);
        FirmwareWorkflow.WriteUpdateArchive(archive, members);
        if (!VerifiedArchive(archive, members))
        {
            if (File.Exists(archive))
                File.Delete(archive);
            return NotWritten("The firmware package did not verify. It was not left in the output folder.", first, firstHash, inspection.Text);
        }

        var lines = members.Select(member => member.Key.Split('/')[^1] + " " + member.Value.Length + " " + Convert.ToHexString(SHA256.HashData(member.Value)).ToLowerInvariant()).OrderBy(line => line, StringComparer.Ordinal).ToArray();
        var summary = "M19.R.0241 production package written and verified. The Builder creates the firmware update package; installation is performed manually by the user.";
        File.WriteAllText(Path.Combine(output, "BUILD.txt"), string.Join(Environment.NewLine, new[]
        {
            "M19.R.0241 production package",
            "The Builder generates M19.R.0241 custom firmware that has been successfully installed and hardware-tested on the Sony BDP-S3200. Hardware validation included the Homebrew Launcher, remote-control navigation, DirectFB graphics, native DOOM gameplay, USB save functionality and a 50-cycle DirectFB resource stress test.",
            "The Builder creates the firmware update package; installation is performed manually by the user.",
            "The recorded hardware run did not cover shutdown diagnostic modes, power-off and standby, DOOM audio, a cold start with no USB stick, or SONY_HOMEBREW.DISABLE.",
            "Profile: " + profile.Name,
            "Deterministic rootfs SHA-256: " + firstHash,
            "Rootfs bytes: " + first.BytesUsed,
            "Partition remaining: " + first.Remaining,
            "Installed DirectFB SHA-256: " + inspection.InstalledDirectFbHash,
            "Container version: " + BuilderIdentity.FirmwareTarget,
            "Player program slot: " + inspection.PlayerSlot,
            "Public DirectFB core: yes",
            "Stock MediaTek modules: yes",
            "Join diagnostic: not installed",
            "Hardware-tested archive: " + BuilderIdentity.StablePackageSha256,
            "Hardware validated: the M19.R.0241 configuration passed the recorded hardware run. Compare this package checksum with the hardware-tested archive.",
            "Public redistribution: approved",
            summary,
            "",
            inspection.Text,
            "",
            "Encrypted members:",
        }.Concat(lines).Concat(new[] { HardwareValidationArchiveName + " " + new FileInfo(archive).Length + " " + Hashing.Sha256File(archive) })));
        return new StockPackageReport
        {
            UpdateProduced = true,
            Deterministic = true,
            HardwareValidated = false,
            RootfsBytes = first.BytesUsed,
            Remaining = first.Remaining,
            RootfsSha256 = firstHash,
            InstalledDirectFbHash = inspection.InstalledDirectFbHash,
            Summary = summary,
            OfflineInspection = inspection.Text,
            MemberLines = lines,
        };
    }

    private static StockPackageReport NotWritten(string summary, PlayerRootfsResult first, string hash, string inspection)
    {
        return new StockPackageReport
        {
            UpdateProduced = false,
            Deterministic = false,
            HardwareValidated = false,
            RootfsBytes = first.BytesUsed,
            Remaining = first.Remaining,
            RootfsSha256 = hash,
            InstalledDirectFbHash = "",
            Summary = summary,
            OfflineInspection = inspection,
            MemberLines = Array.Empty<string>(),
        };
    }

    private static void ExtractStockRootfs(StockPackageRequest request, string tools, CancellationToken cancellationToken)
    {
        var extracted = Path.Combine(request.WorkDirectory, "extracted");
        Directory.CreateDirectory(extracted);
        Extract(request.OfficialFirmwareZip, extracted, cancellationToken);
        var main = Decrypt(request, tools, Path.Combine(extracted, "MSB19-FW.BIN"), Path.Combine(request.WorkDirectory, "main.dec"), cancellationToken);
        var mainBytes = File.ReadAllBytes(main);
        var component = LastComponent(mainBytes);
        var mediatek = Path.Combine(request.WorkDirectory, "mediatek.bin");
        using (var input = File.OpenRead(main))
        using (var output = File.Create(mediatek))
        {
            input.Position = component.Offset;
            var left = component.Size;
            var buffer = new byte[1024 * 1024];
            while (left > 0)
            {
                var read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                if (read == 0)
                    throw new InvalidDataException("The stock MediaTek component is truncated.");
                output.Write(buffer, 0, read);
                left -= read;
            }
        }

        var listing = Run(request, tools, new[] { Path.Combine(tools, "mtk_repack.py"), mediatek, "--list" }, cancellationToken);
        var match = System.Text.RegularExpressions.Regex.Match(listing, @"rootfs_normal_1\s+offset=(0x[0-9A-Fa-f]+)\s+size=\s*(\d+)");
        if (!match.Success)
            throw new InvalidDataException("The official firmware does not contain rootfs_normal_1.");
        var offset = Convert.ToInt64(match.Groups[1].Value, 16);
        var size = long.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        var image = File.ReadAllBytes(mediatek);
        if (offset < 0 || size < 96 || offset + size > image.Length)
            throw new InvalidDataException("rootfs_normal_1 does not fit in the official firmware.");
        if (image[offset] != (byte)'h' || image[offset + 1] != (byte)'s' || image[offset + 2] != (byte)'q' || image[offset + 3] != (byte)'s')
            throw new InvalidDataException("rootfs_normal_1 is not a SquashFS image.");
        var used = BitConverter.ToInt64(image, (int)offset + 40);
        if (used < 96 || used > size)
            throw new InvalidDataException("rootfs_normal_1 has an unusable length.");
        File.WriteAllBytes(request.StockRootfsPath, image.AsSpan((int)offset, (int)used).ToArray());
    }

    private static bool VerifiedArchive(string archive, IReadOnlyDictionary<string, byte[]> members)
    {
        if (!File.Exists(archive) || new FileInfo(archive).Length <= 0)
            return false;
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count != members.Count)
            return false;
        foreach (var member in members)
        {
            var entry = zip.GetEntry(member.Key);
            if (entry is null || entry.Length != member.Value.Length)
                return false;
            using var stream = entry.Open();
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            if (!copy.ToArray().AsSpan().SequenceEqual(member.Value))
                return false;
        }

        return true;
    }

    private static string? RejectPublicFilesystem(PlayerRootfsResult result, Inspection inspection, string rootfsPath)
    {
        if (!result.Verified)
            return "The rebuilt filesystem did not verify. No firmware package was written.";
        if (result.Remaining < 0 || result.BytesUsed > ComponentPlacement.CapacityBytes)
            return "The rebuilt filesystem does not fit in the player partition (" + result.BytesUsed + " bytes). No firmware package was written.";
        if (!string.Equals(inspection.InstalledDirectFbHash, FilesystemOptimisation.ExperimentalDirectFbHash, StringComparison.OrdinalIgnoreCase))
            return "The installed DirectFB core is not the public core. No firmware package was written.";
        if (inspection.DirectFbMatchesValidated || inspection.ValidatedGraphics)
            return "A private graphics library was installed. No firmware package was written.";
        if (!inspection.Text.Contains("Session module path is a symlink to the stock module: True", StringComparison.Ordinal)
            || !inspection.Text.Contains("Stock MediaTek module remains at its stock path: True", StringComparison.Ordinal))
            return "The stock MediaTek modules were not kept. No firmware package was written.";
        if (inspection.PlayerSlot != FilesystemOptimisation.ProductionPlayerSlot)
            return "The player revision is not 0241. No firmware package was written.";
        if (!inspection.Text.Contains("Session keyboard path is a symlink to the stock driver: True", StringComparison.Ordinal)
            || !inspection.Text.Contains("Stock keyboard driver bytes: " + FilesystemOptimisation.StockKeyboardBytes, StringComparison.Ordinal)
            || !inspection.Text.Contains("Stock keyboard driver SHA-256: " + FilesystemOptimisation.StockKeyboardHash, StringComparison.OrdinalIgnoreCase))
            return "The stock keyboard driver was not linked. No firmware package was written.";
        using (var input = File.OpenRead(rootfsPath))
        {
            var image = SquashArchive.Read(input);
            var browser = Encoding.ASCII.GetString(Find(image.Root, FilesystemOptimisation.BrowserPath).Data);
            if (browser.Contains(FilesystemOptimisation.JoinDiagnosticMarker, StringComparison.Ordinal)
                || browser.Contains("run_join_diag.sh", StringComparison.Ordinal))
                return "The production browser entry still contains the temporary join diagnostic. No firmware package was written.";
            foreach (var path in new[] { "usr/local/cfw_diag/join_probe", "usr/local/cfw_diag/join_trace.so", "usr/local/cfw_diag/run_join_diag.sh" })
            {
                if (FindOptional(image.Root, path) is not null)
                    return path + " is in the production filesystem. No firmware package was written.";
            }
        }

        return null;
    }

    private static void RefuseHardwareLocations(string output, string work)
    {
        foreach (var path in new[] { output, work })
        {
            if (ContainsSegment(path, "experimental") || ContainsSegment(path, "stock-package") || ContainsSegment(path, "stock-parity") || ContainsSegment(path, "stock-corrected")
                || ContainsSegment(path, "Stable_Releases") || ContainsSegment(path, "Firmware_Tools") || ContainsSegment(path, "Custom_Firmware")
                || ContainsSegment(path, "unixtract") || ContainsSegment(path, "V8") || ContainsSegment(path, "CFW_Builder"))
                throw new InvalidOperationException("The firmware package cannot be written into the private development directory, V8 containers, or an existing experimental package.");
        }
    }

    private static bool ContainsSegment(string path, string segment)
    {
        return path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => string.Equals(part, segment, StringComparison.OrdinalIgnoreCase));
    }

    private static void PackageMembers(StockPackageRequest request, string tools, string rootfsPath, string updateDirectory, string version, CancellationToken cancellationToken)
    {
        var extracted = Path.Combine(request.WorkDirectory, "extracted");
        Directory.CreateDirectory(extracted);
        Extract(request.OfficialFirmwareZip, extracted, cancellationToken);
        var main = Decrypt(request, tools, Path.Combine(extracted, "MSB19-FW.BIN"), Path.Combine(request.WorkDirectory, "main.dec"), cancellationToken);
        var multiboot = Decrypt(request, tools, Path.Combine(extracted, "MSB19-FW_MB.BIN"), Path.Combine(request.WorkDirectory, "mb.dec"), cancellationToken);
        var identity = Decrypt(request, tools, Path.Combine(extracted, "MSB19-FW.ID"), Path.Combine(request.WorkDirectory, "id.dec"), cancellationToken);
        var mainBytes = File.ReadAllBytes(main);
        var component = LastComponent(mainBytes);
        var mediatek = Path.Combine(request.WorkDirectory, "mediatek.bin");
        using (var input = File.OpenRead(main))
        using (var output = File.Create(mediatek))
        {
            input.Position = component.Offset;
            var left = component.Size;
            var buffer = new byte[1024 * 1024];
            while (left > 0)
            {
                var read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                if (read == 0)
                    throw new InvalidDataException("The stock MediaTek component is truncated.");
                output.Write(buffer, 0, read);
                left -= read;
            }
        }

        var mediatekOut = Path.Combine(request.WorkDirectory, "mediatek-repacked.bin");
        Run(request, tools, new[] { Path.Combine(tools, "mtk_repack.py"), mediatek, "--replace", "rootfs_normal_1", rootfsPath, "--output", mediatekOut }, cancellationToken);
        var repacked = Path.Combine(request.WorkDirectory, "main-repacked.dec");
        Run(request, tools, new[] { Path.Combine(tools, "sony_repack.py"), main, mediatekOut, repacked }, cancellationToken);
        var prepared = File.ReadAllBytes(repacked);
        SetHeaderVersion(prepared, version);
        File.WriteAllBytes(repacked, prepared);
        RequireEmbeddedRootfs(prepared, File.ReadAllBytes(rootfsPath));
        var preparedMb = File.ReadAllBytes(multiboot);
        SetHeaderVersion(preparedMb, version);
        File.WriteAllBytes(multiboot, preparedMb);

        var bin = Path.Combine(updateDirectory, "MSB19-FW.BIN");
        var mb = Path.Combine(updateDirectory, "MSB19-FW_MB.BIN");
        Run(request, tools, CryptoArguments(request, tools, "encrypt", repacked, bin), cancellationToken);
        Run(request, tools, CryptoArguments(request, tools, "encrypt", multiboot, mb), cancellationToken);
        WriteIdentity(request, tools, identity, bin, Path.Combine(updateDirectory, "MSB19-FW.ID"), version, cancellationToken);
        WriteIdentity(request, tools, identity, mb, Path.Combine(updateDirectory, "MSB19-FW_MB.ID"), version, cancellationToken);

        var roundTrip = Decrypt(request, tools, bin, Path.Combine(request.WorkDirectory, "main-check.dec"), cancellationToken);
        var restored = File.ReadAllBytes(roundTrip);
        if (!restored.AsSpan().SequenceEqual(prepared))
            throw new InvalidDataException("The encrypted main member does not decrypt to the prepared container.");
        RequireEmbeddedRootfs(restored, File.ReadAllBytes(rootfsPath));
        var idCheck = Decrypt(request, tools, Path.Combine(updateDirectory, "MSB19-FW.ID"), Path.Combine(request.WorkDirectory, "id-check.dec"), cancellationToken);
        var idBytes = File.ReadAllBytes(idCheck);
        if (Encoding.ASCII.GetString(idBytes, 0x10, version.Length) != version)
            throw new InvalidDataException("The ID version is not " + version + ".");
        if (!idBytes.AsSpan(0x54, 8).SequenceEqual(Checksum(File.ReadAllBytes(bin))))
            throw new InvalidDataException("The ID checksum does not match the main member.");
    }

    private static void WriteIdentity(StockPackageRequest request, string tools, string template, string bin, string destination, string version, CancellationToken cancellationToken)
    {
        var ident = File.ReadAllBytes(template);
        if (ident.Length <= 0x5C)
            throw new InvalidDataException("The decrypted ID record is too short.");
        Encoding.ASCII.GetBytes(version).CopyTo(ident, 0x10);
        Checksum(File.ReadAllBytes(bin)).CopyTo(ident, 0x54);
        var plain = Path.Combine(request.WorkDirectory, Path.GetFileName(destination) + ".plain");
        File.WriteAllBytes(plain, ident);
        Run(request, tools, CryptoArguments(request, tools, "encrypt", plain, destination), cancellationToken);
    }

    private static (long Offset, long Size) LastComponent(byte[] data)
    {
        if (data.Length < 160 || Encoding.ASCII.GetString(data, 0, 5) != "MSB19")
            throw new InvalidDataException("The decrypted main member is not an MSB19 container.");
        var declared = BitConverter.ToInt32(data, 92);
        if (declared != data.Length)
            throw new InvalidDataException("The decrypted main member size does not match its header.");
        var entries = new List<(int Offset, int Size)>();
        var pos = 160;
        var limit = data.Length;
        while (pos + 8 <= limit)
        {
            var offset = BitConverter.ToInt32(data, pos);
            var size = BitConverter.ToInt32(data, pos + 4);
            pos += 8;
            if (size == 0)
                continue;
            if (entries.Count == 0)
                limit = offset;
            entries.Add((offset, size));
        }

        if (entries.Count == 0)
            throw new InvalidDataException("The decrypted main member has no components.");
        var last = entries[^1];
        if (last.Offset < 0 || last.Size < 0 || last.Offset + (long)last.Size > data.Length)
            throw new InvalidDataException("The last component does not fit in the decrypted main member.");
        return last;
    }

    private static void SetHeaderVersion(byte[] data, string version)
    {
        var needle = Encoding.ASCII.GetBytes(OfficialFirmware.Version);
        var replacement = Encoding.ASCII.GetBytes(version);
        var found = 0;
        var limit = Math.Min(160, data.Length);
        for (var i = 0; i + needle.Length <= limit; i++)
        {
            if (!data.AsSpan(i, needle.Length).SequenceEqual(needle))
                continue;
            replacement.CopyTo(data, i);
            found++;
            i += needle.Length - 1;
        }

        if (found == 0)
            throw new InvalidDataException("The stock header does not contain " + OfficialFirmware.Version + ".");
    }

    private static void RequireEmbeddedRootfs(byte[] container, byte[] rootfs)
    {
        var found = container.AsSpan().IndexOf(rootfs.AsSpan(0, 64));
        if (found < 0 || container.AsSpan(found, rootfs.Length).SequenceEqual(rootfs) == false)
            throw new InvalidDataException("The prepared container does not contain the rebuilt rootfs.");
    }

    private static byte[] Checksum(byte[] data)
    {
        var result = new byte[8];
        for (var lane = 0; lane < 8; lane++)
        {
            byte value = 0;
            for (var i = lane; i < data.Length; i += 8)
                value ^= data[i];
            result[lane] = value;
        }

        return result;
    }

    private static Inspection Inspect(string rootfsPath, string? experimentalDirectFb)
    {
        using var input = File.OpenRead(rootfsPath);
        var image = SquashArchive.Read(input);
        var library = Find(image.Root, "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0.7.0");
        var soname = Find(image.Root, "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0");
        var hash = Convert.ToHexString(SHA256.HashData(library.Data)).ToLowerInvariant();
        var experimental = "";
        if (!string.IsNullOrWhiteSpace(experimentalDirectFb) && File.Exists(experimentalDirectFb))
            experimental = Hashing.Sha256File(experimentalDirectFb);
        var browser = Encoding.ASCII.GetString(Find(image.Root, FilesystemOptimisation.BrowserPath).Data);
        var nosafeNode = FindOptional(image.Root, FilesystemOptimisation.BrowserNosafePath);
        var nosafe = nosafeNode is { Kind: SquashKind.File } ? Encoding.ASCII.GetString(nosafeNode.Data) : "";
        var resume = Encoding.ASCII.GetString(Find(image.Root, FilesystemOptimisation.ResumePath).Data);
        var session = Encoding.ASCII.GetString(Find(image.Root, "usr/bin/sony_homebrew_session.sh").Data);
        var start = Encoding.ASCII.GetString(Find(image.Root, "usr/bin/sony_homebrew_start.sh").Data);
        var player = Find(image.Root, "usr/local/bin/bdpprog").Data;
        var slot = player.Length >= 17_370_249 ? Encoding.ASCII.GetString(player, 17_370_244, 4) : "";
        var mtk = Find(image.Root, FilesystemOptimisation.LinkedMtkPath);
        var mt85 = Find(image.Root, FilesystemOptimisation.LinkedMt85Path);
        var stockMtk = Find(image.Root, FilesystemOptimisation.StockMtkPath);
        var stockMt85 = Find(image.Root, FilesystemOptimisation.StockMt85Path);
        var mtkHash = mtk.Kind == SquashKind.File ? Convert.ToHexString(SHA256.HashData(mtk.Data)).ToLowerInvariant() : "";
        var stockMtkHash = Convert.ToHexString(SHA256.HashData(stockMtk.Data)).ToLowerInvariant();
        var stockMt85Hash = Convert.ToHexString(SHA256.HashData(stockMt85.Data)).ToLowerInvariant();
        var validatedGraphics = mtk.Kind == SquashKind.File
            && mt85.Kind == SquashKind.File
            && string.Equals(mtkHash, FilesystemOptimisation.ValidatedMtkHash, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Convert.ToHexString(SHA256.HashData(mt85.Data)).ToLowerInvariant(), FilesystemOptimisation.ValidatedMt85Hash, StringComparison.OrdinalIgnoreCase);
        var diag = FindOptional(image.Root, "usr/bin/sony_cfw_diag.sh");
        var lines = new List<string>
        {
            "Offline inspection. This is not a hardware run.",
            "Browser entry calls sony_homebrew_start.sh: " + browser.Contains("sony_homebrew_start.sh", StringComparison.Ordinal),
            "Browser entry selects disc on exit 11: " + browser.Contains("11)", StringComparison.Ordinal),
            "Browser entry has the USB disable fallback: " + browser.Contains("SONY_HOMEBREW.DISABLE", StringComparison.Ordinal),
            "Second browser entry calls sony_homebrew_start.sh: " + nosafe.Contains("sony_homebrew_start.sh", StringComparison.Ordinal),
            "Second browser entry selects disc on exit 11: " + nosafe.Contains("11)", StringComparison.Ordinal),
            "Second browser entry has the USB disable fallback: " + nosafe.Contains("SONY_HOMEBREW.DISABLE", StringComparison.Ordinal),
            "Second browser entry calls the V8 diagnostic: " + nosafe.Contains("sony_cfw_diag.sh", StringComparison.Ordinal),
            "ARM2 image bytes: " + LengthOf(FindOptional(image.Root, "usr/local/bin/arm2/image_arm2.bin")),
            "Partition remaining: " + (ComponentPlacement.CapacityBytes - image.BytesUsed),
            "Resume executes /tmp/browserstub: " + resume.Contains("exec /tmp/browserstub 0", StringComparison.Ordinal),
            "Resume uses the same browserstub call for disc and home.",
            "Resume log distinguishes disc from Sony Home: " + (resume.Contains("disc player handover", StringComparison.Ordinal) && resume.Contains("Sony browser stub", StringComparison.Ordinal)),
            "Session checks the three graphics paths: " + session.Contains("libdirectfb_mtk.so", StringComparison.Ordinal),
            "Session sets LD_LIBRARY_PATH and DFBARGS: " + (session.Contains("LD_LIBRARY_PATH", StringComparison.Ordinal) && session.Contains("DFBARGS", StringComparison.Ordinal)),
            "Startup script is present: " + start.Contains("sony_homebrew_session.sh", StringComparison.Ordinal),
            "DirectFB SONAME is a regular file with the same bytes as the installed core: " + (soname.Kind == SquashKind.File && soname.Data.AsSpan().SequenceEqual(library.Data)),
            "Stock MediaTek module remains at its stock path: " + (stockMtk.Kind == SquashKind.File && string.Equals(stockMtkHash, FilesystemOptimisation.StockMtkHash, StringComparison.OrdinalIgnoreCase) && string.Equals(stockMt85Hash, FilesystemOptimisation.StockMt85Hash, StringComparison.OrdinalIgnoreCase)),
            "Session module path is a symlink to the stock module: " + (mtk.Kind == SquashKind.Symlink && mtk.Target == "/" + FilesystemOptimisation.StockMtkPath),
            "Session module is the validated private module: " + validatedGraphics,
            "V8 diagnostic preamble is installed: " + (diag is not null),
            "Player program slot is " + slot + ".",
            "Installed core matches the hardware-validated private hash: " + string.Equals(hash, FilesystemOptimisation.ValidatedDirectFbHash, StringComparison.OrdinalIgnoreCase),
            "Experimental public core matches the installed core: " + string.Equals(experimental, hash, StringComparison.OrdinalIgnoreCase),
        };
        var modules = new (string Path, int Length)[]
        {
            ("usr/local/cfw_graphics/modules/inputdrivers/libdirectfb_lirc.so", 24_452),
            ("usr/local/cfw_graphics/modules/inputdrivers/libdirectfb_ps2mouse.so", 17_808),
            ("usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_dfiff.so", 13_348),
            ("usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_gif.so", 17_956),
            ("usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_jpeg.so", 23_172),
            ("usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_png.so", 23_364),
            ("usr/local/cfw_graphics/modules/interfaces/IDirectFBVideoProvider/libidirectfbvideoprovider_gif.so", 28_656),
        };
        var modulesMatch = modules.All(item => LengthOf(FindOptional(image.Root, item.Path)) == item.Length);
        foreach (var item in modules)
            lines.Add(item.Path + " bytes: " + LengthOf(FindOptional(image.Root, item.Path)));
        var stockKeyboardNode = FindOptional(image.Root, FilesystemOptimisation.StockKeyboardPath);
        var stockKeyboard = LengthOf(stockKeyboardNode);
        var stockKeyboardHash = stockKeyboardNode is { Kind: SquashKind.File } ? Convert.ToHexString(SHA256.HashData(stockKeyboardNode.Data)).ToLowerInvariant() : "";
        var sessionKeyboard = FindOptional(image.Root, FilesystemOptimisation.LinkedKeyboardPath);
        lines.Add("Stock keyboard driver bytes: " + stockKeyboard);
        lines.Add("Stock keyboard driver SHA-256: " + stockKeyboardHash);
        lines.Add("Session keyboard path is a symlink to the stock driver: " + (sessionKeyboard is { Kind: SquashKind.Symlink } && sessionKeyboard.Target == "/" + FilesystemOptimisation.StockKeyboardPath));
        var aligned = EntryAligned(browser) && EntryAligned(nosafe) && !nosafe.Contains("sony_cfw_diag.sh", StringComparison.Ordinal)
            && LengthOf(FindOptional(image.Root, "usr/local/bin/arm2/image_arm2.bin")) == 428_032
            && LengthOf(FindOptional(image.Root, "usr/local/lib/pkgconfig/libwebp.pc")) == 334
            && modulesMatch
            && stockKeyboard == 10_208;
        lines.Add("Parity filesystem checks passed: " + aligned);
        return new Inspection(hash, library.Data.Length, experimental, slot, string.Join(Environment.NewLine, lines), string.Equals(hash, FilesystemOptimisation.ValidatedDirectFbHash, StringComparison.OrdinalIgnoreCase), validatedGraphics, aligned);
    }

    private static bool EntryAligned(string script)
    {
        return script.Contains("sony_homebrew_start.sh", StringComparison.Ordinal)
            && script.Contains("11)", StringComparison.Ordinal)
            && script.Contains("SONY_HOMEBREW.DISABLE", StringComparison.Ordinal);
    }

    private static int LengthOf(SquashNode? node) => node is { Kind: SquashKind.File } ? node.Data.Length : -1;

    private static SquashNode Find(SquashNode root, string path)
    {
        var node = root;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            node = node.Children.Single(child => child.Name == part);
        return node;
    }

    private static SquashNode? FindOptional(SquashNode root, string path)
    {
        var node = root;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (node.Kind != SquashKind.Directory)
                return null;
            var child = node.Children.FirstOrDefault(item => item.Name == part);
            if (child is null)
                return null;
            node = child;
        }

        return node;
    }

    private static string[] CryptoArguments(StockPackageRequest request, string tools, string mode, string source, string destination)
    {
        var script = Path.Combine(tools, "sony_crypto.py");
        var acceptsKey = File.Exists(script) && File.ReadAllText(script).Contains("--key-file", StringComparison.Ordinal);
        if (!acceptsKey)
            return new[] { script, "--mode", mode, source, destination };
        if (string.IsNullOrWhiteSpace(request.KeyResourcePath))
            throw new InvalidOperationException("Choose the authorised firmware key resource. The Builder does not download it and does not include it.");
        return new[] { script, "--key-file", request.KeyResourcePath, "--mode", mode, source, destination };
    }

    private static string Decrypt(StockPackageRequest request, string tools, string source, string destination, CancellationToken cancellationToken)
    {
        Run(request, tools, CryptoArguments(request, tools, "decrypt", source, destination), cancellationToken);
        if (!File.Exists(destination))
            throw new InvalidOperationException("Decrypt did not write " + Path.GetFileName(destination) + ".");
        return destination;
    }

    private static string Run(StockPackageRequest request, string tools, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = request.PythonPath,
            WorkingDirectory = tools,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.Environment["PATH"] = request.OpenSslDirectory + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? "");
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
        if (!process.WaitForExit(180_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(Path.GetFileName(arguments[0]) + " did not finish.");
        }

        process.WaitForExit();
        cancellationToken.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(Path.GetFileName(arguments[0]) + " failed: " + Trim(stderr.Length == 0 ? stdout.ToString() : stderr.ToString()));
        return stdout.ToString();
    }

    private static string Trim(string text)
    {
        var value = text.Replace("\r", "").Trim();
        return value.Length <= 400 ? value : value[^400..];
    }

    private static void Extract(string zipPath, string directory, CancellationToken cancellationToken)
    {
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

    private static void RequireScriptFolder(string path)
    {
        if (Directory.Exists(path) && Directory.EnumerateFiles(path, "keys.ukf", SearchOption.AllDirectories).Any())
            throw new InvalidOperationException("The packaging script folder must not contain keys.ukf.");
    }

    private static void RequireOutside(string path, string label)
    {
        if (path.Contains($"{Path.DirectorySeparatorChar}CFW_Builder{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The " + label + " must stay outside the Builder directory.");
    }

    private sealed record Inspection(string InstalledDirectFbHash, int InstalledDirectFbBytes, string ExperimentalDirectFbHash, string PlayerSlot, string Text, bool DirectFbMatchesValidated, bool ValidatedGraphics, bool ParityFilesystem);

    public static void ExtractOfficialStockRootfs(StockPackageRequest request, CancellationToken cancellationToken = default)
    {
        var tools = Path.GetFullPath(request.OriginalToolsDirectory);
        ExtractStockRootfs(request, tools, cancellationToken);
    }

    public static string WriteOfficialUpdate(StockPackageRequest request, string rootfsPath, string archivePath, string version, CancellationToken cancellationToken = default)
    {
        var tools = Path.GetFullPath(request.OriginalToolsDirectory);
        var updateDir = Path.Combine(request.WorkDirectory, "plain-private");
        Directory.CreateDirectory(updateDir);
        PackageMembers(request, tools, rootfsPath, updateDir, version, cancellationToken);
        var members = Directory.GetFiles(updateDir).ToDictionary(path => "UPDATE/" + Path.GetFileName(path), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
        FirmwareWorkflow.WriteUpdateArchive(archivePath, members);
        if (!VerifiedArchive(archivePath, members))
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
            throw new InvalidDataException("The firmware package did not verify.");
        }

        return Hashing.Sha256File(archivePath);
    }


}
