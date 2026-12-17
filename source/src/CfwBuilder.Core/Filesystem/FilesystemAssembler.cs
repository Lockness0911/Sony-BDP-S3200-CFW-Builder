using CfwBuilder.SquashFs;

namespace CfwBuilder.Filesystem;

public sealed record Placement(string FileName, string Destination, ushort Permissions, uint UserId, uint GroupId, string? DistributionSource = null);

public static class ComponentPlacement
{
    public const long CapacityBytes = 71_806_976;

    public static readonly IReadOnlyList<Placement> All = new Placement[]
    {
        new("sony_homebrew", "usr/bin/sony_homebrew", 0x1ff, 1000, 1000),
        new("sony_homebrew_session.sh", "usr/bin/sony_homebrew_session.sh", 0x1ff, 1000, 1000),
        new("doom_sony", "usr/bin/doom_sony", 0x1ff, 1000, 1000),
        new("dfb_resource_stress", "usr/bin/dfb_resource_stress", 0x1ff, 1000, 1000),
        new("dfb_shutdown_diag", "usr/bin/dfb_shutdown_diag", 0x1ff, 1000, 1000),
        new("libdirectfb-1.2.so.0.7.0", "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0.7.0", 0x1ff, 1000, 1000),
        new("libdirectfb-public.so", "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0.7.0", 0x1ff, 1000, 1000),
        new("libdirect-1.2.so.0.7.0", "usr/local/cfw_graphics/lib/libdirect-1.2.so.0.7.0", 0x1ff, 1000, 1000),
        new("libfusion-1.2.so.0.7.0", "usr/local/cfw_graphics/lib/libfusion-1.2.so.0.7.0", 0x1ff, 1000, 1000),
        new("libsawman-1.4.so.0.0.0", "usr/local/cfw_graphics/lib/libsawman-1.4.so.0.0.0", 0x1ff, 1000, 1000),
        new("libdirectfbwm_sawman.so", "usr/local/cfw_graphics/modules/wm/libdirectfbwm_sawman.so", 0x1ff, 1000, 1000),
        new("libdirectfbwm_default.so", "usr/local/cfw_graphics/modules/wm/libdirectfbwm_default.so", 0x1ff, 1000, 1000),
        new("libdirectfb_lirc.so", "usr/local/cfw_graphics/modules/inputdrivers/libdirectfb_lirc.so", 0x1ff, 1000, 1000),
        new("libdirectfb_ps2mouse.so", "usr/local/cfw_graphics/modules/inputdrivers/libdirectfb_ps2mouse.so", 0x1ff, 1000, 1000),
        new("libidirectfbimageprovider_dfiff.so", "usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_dfiff.so", 0x1ff, 1000, 1000),
        new("libidirectfbimageprovider_gif.so", "usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_gif.so", 0x1ff, 1000, 1000),
        new("libidirectfbimageprovider_jpeg.so", "usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_jpeg.so", 0x1ff, 1000, 1000),
        new("libidirectfbimageprovider_png.so", "usr/local/cfw_graphics/modules/interfaces/IDirectFBImageProvider/libidirectfbimageprovider_png.so", 0x1ff, 1000, 1000),
        new("libidirectfbvideoprovider_gif.so", "usr/local/cfw_graphics/modules/interfaces/IDirectFBVideoProvider/libidirectfbvideoprovider_gif.so", 0x1ff, 1000, 1000),
        new("doom1.wad", "usr/share/homebrew/doom/doom1.wad", 0x1ff, 1000, 1000),
        new("sony_doom_launcher.sh", "usr/bin/sony_doom_launcher.sh", 0x1ff, 1000, 1000, "Original/doom_runtime/sony_doom_launcher.sh"),
        new("sony_doom_audio_probe.sh", "usr/bin/sony_doom_audio_probe.sh", 0x1ff, 1000, 1000, "Original/doom_runtime/sony_doom_audio_probe.sh"),
        new("sony_doom_save_fingerprint.sh", "usr/bin/sony_doom_save_fingerprint.sh", 0x1ff, 1000, 1000, "Original/doom_runtime/sony_doom_save_fingerprint.sh"),
        new("sony_doom_save_paths.sh", "usr/bin/sony_doom_save_paths.sh", 0x1ff, 1000, 1000, "Original/doom_runtime/sony_doom_save_paths.sh"),
        new("sony_doom_usb_sync.sh", "usr/bin/sony_doom_usb_sync.sh", 0x1ff, 1000, 1000, "Original/doom_runtime/sony_doom_usb_sync.sh"),
        new("sony_dfb_shutdown_diag_launcher.sh", "usr/bin/sony_dfb_shutdown_diag_launcher.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/sony_dfb_shutdown_diag_launcher.sh"),
        new("sony_dfb_resource_stress_launcher.sh", "usr/bin/sony_dfb_resource_stress_launcher.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/sony_dfb_resource_stress_launcher.sh"),
        new("run_all_modes.sh", "usr/share/dfb_shutdown_diag/run_all_modes.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/dfb_shutdown_diag/run_all_modes.sh"),
        new("run_probe_modes.sh", "usr/share/dfb_shutdown_diag/run_probe_modes.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/dfb_shutdown_diag/run_probe_modes.sh"),
        new("dfb_stress_report_identity.sh", "usr/share/dfb_resource_stress/dfb_stress_report_identity.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/dfb_resource_stress/dfb_stress_report_identity.sh"),
        new("generate_stress_combined_report.sh", "usr/share/dfb_resource_stress/generate_stress_combined_report.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/dfb_resource_stress/generate_stress_combined_report.sh"),
        new("shutdown_generate_combined_report.sh", "usr/share/dfb_shutdown_diag/generate_combined_report.sh", 0x1ff, 1000, 1000, "Original/dfb_shutdown_diag/generate_combined_report.sh"),
        new("shutdown_dfb_diag_posix.sh", "usr/share/dfb_shutdown_diag/dfb_diag_posix.sh", 0x1ff, 1000, 1000, "Original/dfb_shutdown_diag/dfb_diag_posix.sh"),
        new("stress_dfb_diag_posix.sh", "usr/share/dfb_resource_stress/dfb_diag_posix.sh", 0x1ff, 1000, 1000, "Original/dfb_resource_stress/dfb_diag_posix.sh"),
        new("hb_runtime_identity.sh", "usr/bin/hb_runtime_identity.sh", 0x1ff, 1000, 1000, "Original/supervisor/hb_runtime_identity.sh"),
        new("sony_homebrew_usb_storage.sh", "usr/bin/sony_homebrew_usb_storage.sh", 0x1ff, 1000, 1000, "Original/supervisor/sony_homebrew_usb_storage.sh"),
        new("sony_homebrew_start.sh", "usr/bin/sony_homebrew_start.sh", 0x1ff, 1000, 1000, "Original/supervisor/sony_homebrew_start.sh"),
        new("hb_session_time.sh", "usr/bin/hb_session_time.sh", 0x1ff, 1000, 1000, "Original/supervisor/hb_session_time.sh"),
        new("sony_homebrew_usb_log.sh", "usr/bin/sony_homebrew_usb_log.sh", 0x1ff, 1000, 1000, "Original/supervisor/sony_homebrew_usb_log.sh"),
        new("shutdown_share_launcher.sh", "usr/share/dfb_shutdown_diag/sony_dfb_shutdown_diag_launcher.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/sony_dfb_shutdown_diag_launcher.sh"),
        new("stress_share_launcher.sh", "usr/share/dfb_resource_stress/sony_dfb_resource_stress_launcher.sh", 0x1ff, 1000, 1000, "Original/runtime_v236/sony_dfb_resource_stress_launcher.sh"),
    };

    public static bool Fits(long bytes) => bytes >= 0 && bytes <= CapacityBytes;
}

public sealed class DistributionFile
{
    public required string RelativePath { get; init; }
    public required byte[] Bytes { get; init; }
}

public static class DistributionFiles
{
    public static IReadOnlyList<DistributionFile> Load()
    {
        var assembly = typeof(DistributionFiles).Assembly;
        var files = new List<DistributionFile>();
        foreach (var name in assembly.GetManifestResourceNames().OrderBy(item => item, StringComparer.Ordinal))
        {
            if (!name.StartsWith("distribution", StringComparison.OrdinalIgnoreCase))
                continue;
            using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException("Missing embedded resource " + name);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            var relative = name["distribution".Length..].TrimStart('/', '\\').Replace('\\', '/');
            files.Add(new DistributionFile { RelativePath = relative, Bytes = copy.ToArray() });
        }

        return files;
    }
}

public sealed class ManifestInstall
{
    public List<string> Placed { get; init; } = new();
    public string? Mismatch { get; init; }
}

public sealed class FilesystemResult
{
    public bool Verified { get; init; }
    public string Summary { get; init; } = "";
    public int ComponentsPlaced { get; init; }
    public long BytesUsed { get; init; }
    public bool WithinCapacity { get; init; }
    public string? ImagePath { get; init; }
    public IReadOnlyList<string> Differences { get; init; } = Array.Empty<string>();
}

public static class FilesystemAssembler
{
    public const string ImageName = "distribution.squashfs";

    public static FilesystemResult Assemble(string runDirectory, string? stagedDirectory, CancellationToken cancellationToken = default)
    {
        var root = Node(SquashKind.Directory, 0x1ed, 0, 0);
        foreach (var file in DistributionFiles.Load())
        {
            cancellationToken.ThrowIfCancellationRequested();
            Add(root, "distribution/" + file.RelativePath.Replace('\\', '/'), file.Bytes, 0x1a4, 0, 0);
        }

        var installed = InstallPublicManifest(root, stagedDirectory, cancellationToken);
        if (installed.Mismatch is not null)
        {
            return new FilesystemResult
            {
                Verified = false,
                Summary = installed.Mismatch + " does not match the embedded component. No player update was produced.",
                ComponentsPlaced = installed.Placed.Count,
                WithinCapacity = true,
            };
        }

        FilesystemOptimisation.LinkStockModules(root);
        var placed = installed.Placed;

        var imagePath = Path.Combine(runDirectory, ImageName);
        using (var output = File.Create(imagePath))
        {
            SquashArchive.Write(output, root, new SquashWriteOptions { BlockSize = 131_072, Modified = FilesystemTime() });
        }

        SquashImage image;
        using (var input = File.OpenRead(imagePath))
            image = SquashArchive.Read(input);
        var differences = new List<string>();
        Compare(root, image.Root, "", differences);
        var length = new FileInfo(imagePath).Length;
        var fits = ComponentPlacement.Fits(image.BytesUsed) && ComponentPlacement.Fits(length);
        if (differences.Count > 0 || !fits)
        {
            File.Delete(imagePath);
            var reason = differences.Count > 0
                ? "Filesystem verification failed. " + differences[0]
                : "The filesystem is larger than the 71,806,976 byte player partition.";
            return new FilesystemResult
            {
                Verified = false,
                Summary = reason + " No player update was produced.",
                ComponentsPlaced = placed.Count,
                BytesUsed = image.BytesUsed,
                WithinCapacity = fits,
                Differences = differences,
            };
        }

        return new FilesystemResult
        {
            Verified = true,
            Summary = "Verified " + ImageName + " (" + length + " bytes, " + placed.Count +
                " homebrew component(s) placed). This is a distribution filesystem, not a complete player rootfs, and it is not a player update.",
            ComponentsPlaced = placed.Count,
            BytesUsed = image.BytesUsed,
            WithinCapacity = true,
            ImagePath = imagePath,
        };
    }

    public static ManifestInstall InstallPublicManifest(SquashNode root, string? stagedDirectory, CancellationToken cancellationToken = default)
    {
        var placed = new List<string>();
        var embedded = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (component, bytes) in ComponentResources.LoadPermitted())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rule = ComponentPlacement.All.FirstOrDefault(item => string.Equals(item.FileName, component.FileName, StringComparison.OrdinalIgnoreCase));
            if (rule is null)
                throw new InvalidOperationException(component.FileName + " is permitted but has no player path.");
            var playerName = Path.GetFileName(rule.Destination.Replace('/', Path.DirectorySeparatorChar));
            if (!string.Equals(playerName, component.FileName, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(stagedDirectory)
                && File.Exists(Path.Combine(stagedDirectory, playerName)))
                continue;
            Place(root, rule, bytes, placed);
            embedded[component.FileName] = bytes;
        }

        var shareware = DistributionFiles.Load().FirstOrDefault(file =>
            file.RelativePath.Replace('\\', '/').EndsWith("Licences/DOOM-1.9-SHAREWARE.txt", StringComparison.OrdinalIgnoreCase));
        if (embedded.ContainsKey("doom1.wad"))
        {
            if (shareware is null)
                throw new InvalidOperationException("doom1.wad is embedded without its shareware terms.");
            Add(root, "usr/share/homebrew/doom/DOOM-1.9-SHAREWARE.txt", shareware.Bytes, 0x1a4, 0, 0);
        }

        var distribution = DistributionFiles.Load();
        foreach (var rule in ComponentPlacement.All.Where(item => item.DistributionSource is not null))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = distribution.FirstOrDefault(file =>
                file.RelativePath.Replace('\\', '/').Equals(rule.DistributionSource, StringComparison.OrdinalIgnoreCase));
            if (source is null)
                throw new InvalidOperationException(rule.Destination + " is in the placement manifest but its V236 script is not embedded.");
            Place(root, rule, source.Bytes, placed);
        }

        if (!string.IsNullOrWhiteSpace(stagedDirectory) && Directory.Exists(stagedDirectory))
        {
            foreach (var path in Directory.GetFiles(stagedDirectory))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);
                var rule = ComponentPlacement.All.FirstOrDefault(item => string.Equals(item.FileName, name, StringComparison.OrdinalIgnoreCase));
                if (rule is null)
                    continue;
                var bytes = File.ReadAllBytes(path);
                if (embedded.TryGetValue(name, out var expected))
                {
                    if (!bytes.AsSpan().SequenceEqual(expected))
                        return new ManifestInstall { Placed = placed, Mismatch = name };
                    continue;
                }

                Place(root, rule, bytes, placed);
            }
        }

        return new ManifestInstall { Placed = placed };
    }

    public static SquashNode Node(SquashKind kind, ushort permissions, uint user, uint group, byte[]? data = null, string target = "")
    {
        return new SquashNode
        {
            Kind = kind,
            Permissions = permissions,
            UserId = user,
            GroupId = group,
            Modified = FilesystemTime(),
            Data = data ?? Array.Empty<byte>(),
            Target = target,
        };
    }

    private static uint FilesystemTime()
    {
        return (uint)new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private static readonly Dictionary<string, string> Sonames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["libdirectfb-1.2.so.0.7.0"] = "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0",
        ["libdirectfb-public.so"] = "usr/local/cfw_graphics/lib/libdirectfb-1.2.so.0",
        ["libdirect-1.2.so.0.7.0"] = "usr/local/cfw_graphics/lib/libdirect-1.2.so.0",
        ["libfusion-1.2.so.0.7.0"] = "usr/local/cfw_graphics/lib/libfusion-1.2.so.0",
        ["libsawman-1.4.so.0.0.0"] = "usr/local/cfw_graphics/lib/libsawman-1.4.so.0",
    };

    private static void Place(SquashNode root, Placement rule, byte[] bytes, List<string> placed)
    {
        Add(root, rule.Destination, bytes, rule.Permissions, rule.UserId, rule.GroupId);
        placed.Add(rule.Destination);
        if (!Sonames.TryGetValue(rule.FileName, out var soname))
            return;
        Add(root, soname, bytes, rule.Permissions, rule.UserId, rule.GroupId);
        placed.Add(soname);
    }

    private static void Add(SquashNode root, string path, byte[] data, ushort permissions, uint user, uint group)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var directory = current.Children.FirstOrDefault(child => child.Name == parts[i] && child.Kind == SquashKind.Directory);
            if (directory is null)
            {
                directory = Node(SquashKind.Directory, 0x1ed, user, group);
                directory.Name = parts[i];
                current.Children.Add(directory);
            }

            current = directory;
        }

        var file = Node(SquashKind.File, permissions, user, group, data);
        file.Name = parts[^1];
        current.Children.Add(file);
    }

    internal static void Compare(SquashNode expected, SquashNode actual, string path, List<string> differences)
    {
        if (expected.Kind != actual.Kind || expected.Permissions != actual.Permissions || expected.UserId != actual.UserId || expected.GroupId != actual.GroupId)
            differences.Add(path + " metadata does not match.");
        if (expected.Kind == SquashKind.File && !expected.Data.AsSpan().SequenceEqual(actual.Data))
            differences.Add(path + " bytes do not match.");
        if (expected.Kind == SquashKind.Symlink && expected.Target != actual.Target)
            differences.Add(path + " symlink target does not match.");
        if (expected.Kind != SquashKind.Directory)
            return;
        var expectedChildren = expected.Children.ToDictionary(child => child.Name, StringComparer.Ordinal);
        var actualChildren = actual.Children.ToDictionary(child => child.Name, StringComparer.Ordinal);
        foreach (var name in expectedChildren.Keys)
        {
            if (!actualChildren.TryGetValue(name, out var child))
            {
                differences.Add(path + "/" + name + " is missing.");
                continue;
            }

            Compare(expectedChildren[name], child, path + "/" + name, differences);
        }

        foreach (var name in actualChildren.Keys.Where(name => !expectedChildren.ContainsKey(name)))
            differences.Add(path + "/" + name + " was not requested.");
    }
}
