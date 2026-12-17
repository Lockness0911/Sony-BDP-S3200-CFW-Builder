using System.Text;
using CfwBuilder.SquashFs;

namespace CfwBuilder;

public static class ReleaseIdentity
{
    private static readonly string[] Binaries =
    {
        "usr/bin/sony_homebrew",
        "usr/bin/doom_sony",
        "usr/bin/dfb_resource_stress",
        "usr/bin/dfb_shutdown_diag",
    };

    private static readonly string[] Scripts =
    {
        "usr/bin/sony_homebrew_session.sh",
        "usr/bin/sony_homebrew_start.sh",
        "usr/bin/sony_doom_launcher.sh",
        "usr/bin/sony_dfb_shutdown_diag_launcher.sh",
        "usr/bin/sony_dfb_resource_stress_launcher.sh",
        "usr/share/dfb_resource_stress/dfb_stress_report_identity.sh",
        "usr/share/dfb_resource_stress/generate_stress_combined_report.sh",
        "usr/share/dfb_resource_stress/sony_dfb_resource_stress_launcher.sh",
        "usr/share/dfb_shutdown_diag/sony_dfb_shutdown_diag_launcher.sh",
        "usr/share/dfb_shutdown_diag/generate_combined_report.sh",
    };

    public static string? Verify(SquashNode root)
    {
        if (!string.Equals(BuilderIdentity.IdentityInstallPath, "usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal))
            return "The release identity path is not the read-only root filesystem path. No firmware package was written.";
        var copies = new List<string>();
        Collect(root, "", "hb_runtime_identity.sh", copies);
        if (copies.Count != 1 || !string.Equals(copies[0], BuilderIdentity.IdentityInstallPath, StringComparison.Ordinal))
            return "The release identity file must be the single regular file usr/bin/hb_runtime_identity.sh. No firmware package was written.";
        var identity = Find(root, BuilderIdentity.IdentityInstallPath);
        if (identity is not { Kind: SquashKind.File } || identity.Data.Length == 0)
            return "The release identity file is missing from the root filesystem. No firmware package was written.";
        var script = Encoding.ASCII.GetString(identity.Data).Replace("\r\n", "\n", StringComparison.Ordinal);
        if (!string.Equals(script, BuilderIdentity.RuntimeIdentityScript(), StringComparison.Ordinal))
            return "The packaged release identity does not match the Builder. No firmware package was written.";

        foreach (var path in Binaries)
        {
            var binary = Find(root, path);
            if (binary is not { Kind: SquashKind.File })
                return path + " is missing. No firmware package was written.";
            var reason = CheckProgram(path, binary.Data, requireReader: true);
            if (reason is not null)
                return reason;
        }

        foreach (var path in Scripts)
        {
            var file = Find(root, path);
            if (file is not { Kind: SquashKind.File })
                return path + " is missing. No firmware package was written.";
            var reason = CheckProgram(path, file.Data, requireReader: false);
            if (reason is not null)
                return reason;
        }

        return null;
    }

    public static string? CheckProgram(string path, byte[] bytes, bool requireReader)
    {
        var text = Encoding.ASCII.GetString(bytes);
        if (text.Contains("> /usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal)
            || text.Contains(">> /usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal)
            || text.Contains("rm /usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal)
            || text.Contains("rm -f /usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal))
            return path + " writes or deletes the release identity file. No firmware package was written.";
        if (text.Contains("M19.R.", StringComparison.Ordinal))
            return path + " contains a hardcoded firmware revision. No firmware package was written.";
        if (text.Contains("0.4.29", StringComparison.Ordinal) || text.Contains("HB069", StringComparison.Ordinal) || text.Contains("V10_HB069", StringComparison.Ordinal))
            return path + " contains an obsolete Homebrew identity. No firmware package was written.";
        if (text.Contains(BuilderIdentity.FirmwareTarget, StringComparison.Ordinal)
            || text.Contains(BuilderIdentity.HomebrewVersion, StringComparison.Ordinal)
            || text.Contains(BuilderIdentity.HomebrewBuild, StringComparison.Ordinal))
            return path + " repeats the release identity instead of reading it. No firmware package was written.";
        if (requireReader && !text.Contains("/usr/bin/hb_runtime_identity.sh", StringComparison.Ordinal))
            return path + " does not read the release identity file. No firmware package was written.";
        return null;
    }

    private static SquashNode? Find(SquashNode root, string path)
    {
        var node = root;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            node = node.Children.FirstOrDefault(child => child.Name == part);
            if (node is null)
                return null;
        }

        return node;
    }

    private static void Collect(SquashNode node, string path, string name, List<string> found)
    {
        var here = path.Length == 0 ? node.Name : path + "/" + node.Name;
        if (node.Kind != SquashKind.Directory && string.Equals(node.Name, name, StringComparison.Ordinal))
            found.Add(here.TrimStart('/'));
        foreach (var child in node.Children)
            Collect(child, node.Name.Length == 0 ? path : here, name, found);
    }
}
