using System.Runtime.InteropServices;
using CfwBuilder;

namespace CfwBuilder.App;

internal static class Headless
{
    public static int Run(string[] args)
    {
        if (!Console.IsOutputRedirected && !AttachConsole(-1))
            AllocConsole();

        var export = ReadOption(args, "--export-source");
        if (export is not null)
        {
            var count = SourceExport.Write(export);
            Console.WriteLine("Exported " + count + " source and licence files to " + export);
            Console.WriteLine("This export is not a player update.");
            return 0;
        }

        var zip = ReadOption(args, "--zip");
        var work = ReadOption(args, "--work");
        var output = ReadOption(args, "--out");
        var components = ReadOption(args, "--components") ?? DefaultComponentsDirectory();
        if (zip is null || work is null || output is null)
        {
            Console.Error.WriteLine("CFW Builder " + BuilderIdentity.Version);
            Console.Error.WriteLine("Usage: CfwBuilder --zip <UPDATE_M19R0181.zip> --work <folder> --out <folder> --key <firmware-key>");
            Console.Error.WriteLine("       CfwBuilder --export-source <folder>");
            Console.Error.WriteLine(BuilderIdentity.Warning);
            return 1;
        }

        var report = new BuildPipeline().Run(new BuildRequest
        {
            OfficialFirmwareZip = zip,
            WorkingDirectory = work,
            OutputDirectory = output,
            ComponentsDirectory = components,
            FirmwareKeyPath = ReadOption(args, "--key"),
        });

        Console.WriteLine(report.Summary);
        if (!string.IsNullOrEmpty(report.LogPath))
            Console.WriteLine("Log: " + report.LogPath);
        Console.WriteLine("Installable package produced: " + (report.InstallablePackageProduced ? "yes" : "no"));
        if (!string.IsNullOrEmpty(report.RunDirectory))
        {
            var package = Path.Combine(report.RunDirectory, StockPackage.HardwareValidationArchiveName);
            if (report.InstallablePackageProduced && File.Exists(package))
                Console.WriteLine("Package: " + package);
        }

        if (report.Outcome == BuildOutcome.Cancelled)
            return 3;
        return report.InstallablePackageProduced && report.Outcome == BuildOutcome.PackageVerified ? 0 : 2;
    }

    public static string DefaultComponentsDirectory()
    {
        return Path.Combine(AppContext.BaseDirectory, "Components");
    }

    private static string? ReadOption(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }

        return null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();
}
