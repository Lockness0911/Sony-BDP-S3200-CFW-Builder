namespace CfwBuilder;

/// <summary>
/// Python, OpenSSL, and the approved packaging scripts that travel inside the Builder.
/// keys.ukf is not one of these files.
/// </summary>
public static class HostRuntime
{
    public const string KeyMaterial =
        "keys.ukf is not included. The Builder asks for a separate authorised firmware key resource and does not download it. sony_crypto.py reads only that file and gives MSB19-23 to the bundled OpenSSL as AES-128-OFB. The key bytes stay outside the executable.";

    public static bool TryLocate(string baseDirectory, out string python, out string openSslDirectory, out string scriptDirectory)
    {
        if (Ready(baseDirectory, out python, out openSslDirectory, out scriptDirectory))
            return true;
        var cache = Path.Combine(BuilderIdentity.DefaultAppDataRoot(), "bundled");
        if (ExtractBundle(cache) && Ready(cache, out python, out openSslDirectory, out scriptDirectory))
            return true;
        python = "";
        openSslDirectory = "";
        scriptDirectory = "";
        return false;
    }

    public static string BundleDirectory()
    {
        if (Ready(AppContext.BaseDirectory, out _, out _, out var scripts))
            return Path.GetFullPath(Path.Combine(scripts, ".."));
        var cache = Path.Combine(BuilderIdentity.DefaultAppDataRoot(), "bundled");
        if (ExtractBundle(cache))
            return cache;
        return AppContext.BaseDirectory;
    }

    private static bool Ready(string root, out string python, out string openSslDirectory, out string scriptDirectory)
    {
        python = Path.Combine(root, "runtime", "python", "python.exe");
        openSslDirectory = Path.Combine(root, "runtime", "openssl");
        scriptDirectory = Path.Combine(root, "host");
        var scripts = scriptDirectory;
        return File.Exists(python)
            && File.Exists(Path.Combine(openSslDirectory, "openssl.exe"))
            && File.Exists(Path.Combine(openSslDirectory, "LICENSE.txt"))
            && File.Exists(Path.Combine(root, "runtime", "python", "LICENSE.txt"))
            && ToolchainHost.ScriptNames.All(name => File.Exists(Path.Combine(scripts, name)));
    }

    private static bool ExtractBundle(string cache)
    {
        var assembly = FindBundleAssembly();
        if (assembly is null)
            return false;
        var names = assembly.GetManifestResourceNames()
            .Where(name => Normal(name).StartsWith("bundle/", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        if (names.Length == 0)
            return false;

        Directory.CreateDirectory(cache);
        var stampPath = Path.Combine(cache, "bundle-stamp.txt");
        var stamp = string.Join('\n', names);
        if (File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp && Ready(cache, out _, out _, out _))
            return true;

        foreach (var name in names)
        {
            var relative = Normal(name)["bundle/".Length..];
            if (relative.Contains("..", StringComparison.Ordinal) || relative.Contains("keys.ukf", StringComparison.OrdinalIgnoreCase))
                continue;
            var destination = Path.Combine(cache, relative.Replace('/', Path.DirectorySeparatorChar));
            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            using var source = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException("Missing bundled file " + relative);
            using var output = File.Create(destination);
            source.CopyTo(output);
        }

        File.WriteAllText(stampPath, stamp);
        return Ready(cache, out _, out _, out _);
    }

    private static System.Reflection.Assembly? FindBundleAssembly()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                if (assembly.GetManifestResourceNames().Any(name => Normal(name).Contains("bundle/runtime/python/", StringComparison.Ordinal)))
                    return assembly;
            }
            catch (System.Reflection.ReflectionTypeLoadException)
            {
            }
            catch (System.IO.FileNotFoundException)
            {
            }
        }

        return null;
    }

    private static string Normal(string name) => name.Replace('\\', '/');
}
