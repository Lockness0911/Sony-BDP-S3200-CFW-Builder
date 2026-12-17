using System.Text.RegularExpressions;

namespace CfwBuilder;

public sealed class FirmwareKeyCheck
{
    public required bool Accepted { get; init; }
    public required string Detail { get; init; }
}

/// <summary>
/// Checks a firmware key file supplied by the user. The file is not copied or downloaded.
/// </summary>
public static class FirmwareKeyResource
{
    private static readonly Regex Entry = new(
        "\"MSB19-23\"\\s*:\\s*\\{x\"([0-9A-Fa-f]+)\",\\s*x\"([0-9A-Fa-f]+)\"\\}",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static FirmwareKeyCheck Validate(string? path, string applicationDirectory, string outputDirectory, string workDirectory)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Reject("Choose the authorised firmware key resource. The Builder does not download it and does not include it.");
        }

        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Reject("The firmware key resource path is not usable. " + ex.Message);
        }

        if (Directory.Exists(full))
            return Reject("The firmware key resource must be a file.");
        if (!File.Exists(full))
            return Reject("The firmware key resource was not found: " + full);
        if (IsInside(full, applicationDirectory) || IsInside(full, outputDirectory) || IsInside(full, workDirectory) || IsProjectPath(full))
            return Reject("The firmware key resource must stay outside the application, the output folder, the working folder, and the project tree.");

        try
        {
            var info = new FileInfo(full);
            if (info.Length <= 0 || info.Length > 2_000_000)
                return Reject("The firmware key resource is empty or larger than the expected key file.");
            var text = File.ReadAllText(full);
            if (!Entry.IsMatch(text))
                return Reject("MSB19-23 was not found in the firmware key resource.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Reject("The firmware key resource could not be read. " + ex.Message);
        }

        return new FirmwareKeyCheck
        {
            Accepted = true,
            Detail = "Authorised firmware key resource accepted (" + Path.GetFileName(full) + "). It was not copied into the application or the output folder.",
        };
    }

    private static FirmwareKeyCheck Reject(string detail)
    {
        return new FirmwareKeyCheck { Accepted = false, Detail = detail };
    }

    private static bool IsInside(string full, string root)
    {
        if (string.IsNullOrWhiteSpace(root))
            return false;
        try
        {
            var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full.StartsWith(prefix + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || string.Equals(full, prefix, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool IsProjectPath(string full)
    {
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        foreach (var name in new[] { "Sony_BDP-S3200", "CFW_Builder", "unixtract", "Firmware_Tools" })
        {
            foreach (var separator in separators)
            {
                if (full.Contains(separator + name + separator, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }
}
