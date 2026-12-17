using CfwBuilder.Filesystem;

namespace CfwBuilder;

/// <summary>
/// Writes the embedded corresponding source and licence notices.
/// Internal test binaries are not part of this export.
/// </summary>
public static class SourceExport
{
    public static int Write(string directory, string? applicationDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("Choose a folder for the source export.");
        Directory.CreateDirectory(directory);
        var count = 0;
        foreach (var file in DistributionFiles.Load())
        {
            var relative = file.RelativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var path = Path.Combine(directory, relative);
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            File.WriteAllBytes(path, file.Bytes);
            count++;
        }

        count += CopyRuntimeLicence(applicationDirectory, directory, Path.Combine("runtime", "python", "LICENSE.txt"), Path.Combine("Licences", "Python-PSF.txt"));
        count += CopyRuntimeLicence(applicationDirectory, directory, Path.Combine("runtime", "openssl", "LICENSE.txt"), Path.Combine("Licences", "OpenSSL-Apache-2.0.txt"));

        File.WriteAllLines(Path.Combine(directory, "EXPORT.txt"), new[]
        {
            "CFW Builder " + BuilderIdentity.Version,
            "Corresponding source and licence notices exported from the executable.",
            "This folder is not a player update and it is not a public redistribution release.",
            "Internal test binaries are not included.",
            "Files: " + count,
        });
        return count;
    }

    private static int CopyRuntimeLicence(string? applicationDirectory, string destination, string relativeSource, string relativeDestination)
    {
        if (string.IsNullOrWhiteSpace(applicationDirectory))
            return 0;
        var source = Path.Combine(applicationDirectory, relativeSource);
        if (!File.Exists(source))
            return 0;
        var path = Path.Combine(destination, relativeDestination);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(source, path, overwrite: true);
        return 1;
    }
}
