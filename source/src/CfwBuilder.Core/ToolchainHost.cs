using System.Diagnostics;
using System.Text;

namespace CfwBuilder;

public sealed class DependencyReport
{
    public string? PythonPath { get; init; }
    public string? PythonVersion { get; init; }
    public string? OpenSslPath { get; init; }
    public required string Summary { get; init; }
}

public sealed class ProgramResult
{
    public required int ExitCode { get; init; }
    public required string Output { get; init; }
}

public sealed class ToolInvocation
{
    public required string ScriptName { get; init; }
    public required int ExitCode { get; init; }
    public required string StandardOutput { get; init; }
    public required string StandardError { get; init; }
    public required string WorkingDirectory { get; init; }
}

/// <summary>
/// Runs the unchanged local Lockness01 scripts. The working directory is the
/// isolated copy. Original Firmware_Tools, key files, and the official zip are refused.
/// </summary>
public static class ToolchainHost
{
    public const string PublicRedistribution =
        "The Lockness01 packaging scripts are approved for distribution with this Builder. keys.ukf is not included. The firmware key resource is supplied separately and is not in this executable. The Builder is approved for public distribution.";

    public static readonly string[] ScriptNames =
    {
        "mtk_repack.py",
        "sony_repack.py",
        "sony_crypto.py",
        "sony_container.py",
        "sony_checksum.py",
    };

    private static readonly string[] RefusedFileNames =
    {
        "keys.ukf",
        "UPDATE_M19R0181.zip",
        "UPDATE_M19R0116.ZIP",
    };

    public static DependencyReport Detect(string? bundledRuntimeDirectory = null)
    {
        var python = FindPython(bundledRuntimeDirectory);
        var openssl = FindBundledOrPath(bundledRuntimeDirectory, "openssl.exe");
        var notes = new List<string>();
        if (python.Path is null)
            notes.Add("Python is not bundled and was not found outside the Microsoft Store alias.");
        else
            notes.Add(python.Version + ".");
        notes.Add(openssl is null
            ? "OpenSSL is not bundled."
            : "OpenSSL is present.");
        notes.Add(PublicRedistribution);
        return new DependencyReport
        {
            PythonPath = python.Path,
            PythonVersion = python.Version,
            OpenSslPath = openssl,
            Summary = string.Join(" ", notes),
        };
    }

    public static ProgramResult Execute(
        string executable,
        string workingDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default)
    {
        var program = Path.GetFullPath(executable);
        var directory = Path.GetFullPath(workingDirectory);
        RefuseProtectedPath(program);
        RefuseProtectedPath(directory);
        foreach (var argument in arguments)
            RefuseProtectedArgument(argument);
        if (!File.Exists(program))
            throw new FileNotFoundException("The runtime program is missing.", program);

        var start = new ProcessStartInfo
        {
            FileName = program,
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        var ran = RunProcess(start, cancellationToken);
        return new ProgramResult
        {
            ExitCode = ran.ExitCode,
            Output = ran.StandardOutput + ran.StandardError,
        };
    }

    public static ToolInvocation Run(
        string pythonPath,
        string toolchainDirectory,
        string scriptName,
        IReadOnlyList<string>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        return Run(pythonPath, toolchainDirectory, scriptName, arguments, null, cancellationToken);
    }

    public static ToolInvocation Run(
        string pythonPath,
        string toolchainDirectory,
        string scriptName,
        IReadOnlyList<string>? arguments,
        string? pathPrefix,
        CancellationToken cancellationToken = default)
    {
        if (!ScriptNames.Contains(scriptName, StringComparer.Ordinal))
            throw new ArgumentException("The toolchain host only runs the five local Lockness01 scripts.");

        var root = Path.GetFullPath(toolchainDirectory);
        if (root.Contains("Firmware_Tools", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The toolchain host does not run the original Firmware_Tools copies.");

        var script = Path.GetFullPath(Path.Combine(root, scriptName));
        if (!script.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The script path leaves the local toolchain directory.");
        if (!File.Exists(script))
            throw new FileNotFoundException("The local script copy is missing.", script);

        var args = arguments ?? Array.Empty<string>();
        foreach (var argument in args)
            RefuseProtectedArgument(argument);

        var start = new ProcessStartInfo
        {
            FileName = pythonPath,
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        if (!string.IsNullOrWhiteSpace(pathPrefix))
        {
            var current = start.Environment.TryGetValue("PATH", out var path) ? path : "";
            start.Environment["PATH"] = Path.GetFullPath(pathPrefix) + Path.PathSeparator + current;
        }

        start.ArgumentList.Add(script);
        foreach (var argument in args)
            start.ArgumentList.Add(argument);

        var ran = RunProcess(start, cancellationToken, scriptName);
        return new ToolInvocation
        {
            ScriptName = scriptName,
            ExitCode = ran.ExitCode,
            StandardOutput = ran.StandardOutput,
            StandardError = ran.StandardError,
            WorkingDirectory = root,
        };
    }

    private static (int ExitCode, string StandardOutput, string StandardError) RunProcess(
        ProcessStartInfo start,
        CancellationToken cancellationToken,
        string name = "program")
    {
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
            throw new InvalidOperationException(name + " did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var cancel = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
        });

        if (!process.WaitForExit(20_000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            throw new TimeoutException(name + " did not finish within 20 seconds.");
        }

        process.WaitForExit();
        cancellationToken.ThrowIfCancellationRequested();
        return (process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static void RefuseProtectedArgument(string argument)
    {
        var name = Path.GetFileName(argument.Trim('"'));
        if (RefusedFileNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("The toolchain host does not accept key files or the official firmware zip.");
        RefuseProtectedPath(argument);
    }

    private static void RefuseProtectedPath(string path)
    {
        var full = path.Replace('/', Path.DirectorySeparatorChar);
        if (full.Contains("Firmware_Tools", StringComparison.OrdinalIgnoreCase)
            || full.Contains("keys.ukf", StringComparison.OrdinalIgnoreCase)
            || full.Contains($"{Path.DirectorySeparatorChar}unixtract{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The toolchain host does not use Firmware_Tools, unixtract, or key files.");
    }

    private static (string? Path, string? Version) FindPython(string? bundledRuntimeDirectory)
    {
        var bundled = FindBundled(bundledRuntimeDirectory, "python.exe");
        if (bundled is not null && Probe(bundled, "--version") is string bundledVersion)
            return (bundled, bundledVersion);

        var candidates = new List<string>();
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Python");
        if (Directory.Exists(local))
        {
            candidates.AddRange(Directory.EnumerateDirectories(local)
                .Select(directory => Path.Combine(directory, "python.exe")));
        }

        candidates.AddRange(QueryWhere("python"));
        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (candidate.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
                continue;
            if (Probe(candidate, "--version") is string version)
                return (candidate, version);
        }

        return (null, null);
    }

    private static string? FindBundledOrPath(string? bundledRuntimeDirectory, string fileName)
    {
        var bundled = FindBundled(bundledRuntimeDirectory, fileName);
        if (bundled is not null)
            return bundled;
        return QueryWhere(Path.GetFileNameWithoutExtension(fileName))
            .FirstOrDefault(path => path.EndsWith(fileName, StringComparison.OrdinalIgnoreCase)
                && !path.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] RuntimeFolders = { "", "python", "openssl" };

    private static string? FindBundled(string? bundledRuntimeDirectory, string fileName)
    {
        if (string.IsNullOrWhiteSpace(bundledRuntimeDirectory))
            return null;
        foreach (var folder in RuntimeFolders)
        {
            var path = folder.Length == 0
                ? Path.Combine(bundledRuntimeDirectory, fileName)
                : Path.Combine(bundledRuntimeDirectory, folder, fileName);
            if (File.Exists(path))
                return Path.GetFullPath(path);
        }

        return null;
    }

    private static IEnumerable<string> QueryWhere(string name)
    {
        var where = Path.Combine(Environment.SystemDirectory, "where.exe");
        if (!File.Exists(where))
            yield break;

        var start = new ProcessStartInfo
        {
            FileName = where,
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(name);
        using var process = Process.Start(start);
        if (process is null)
            yield break;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(5_000);
        if (process.ExitCode != 0)
            yield break;
        foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            yield return line.Trim();
    }

    private static string? Probe(string path, string argument)
    {
        if (!File.Exists(path))
            return null;
        var start = new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(argument);
        using var process = Process.Start(start);
        if (process is null)
            return null;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(10_000) || process.ExitCode != 0)
            return null;
        var text = (stdout + stderr).Trim();
        return text.StartsWith("Python 3.", StringComparison.Ordinal) ? text : null;
    }
}
