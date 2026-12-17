namespace CfwBuilder;

public enum StageStatus
{
    Passed,
    Failed,
    Blocked,
    Skipped,
}

public enum BuildOutcome
{
    Failed,
    StoppedBeforePackaging,
    PackageVerified,
    Cancelled,
}

public sealed class StageResult
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required StageStatus Status { get; init; }
    public required string Detail { get; init; }
}

public sealed class BuildRequest
{
    public required string OfficialFirmwareZip { get; init; }
    public required string WorkingDirectory { get; init; }
    public required string OutputDirectory { get; init; }
    public string? ComponentsDirectory { get; init; }
    public string? InternalTestDirectory { get; init; }
    public string? FirmwareKeyPath { get; init; }
}

public sealed class BuildReport
{
    public required BuildOutcome Outcome { get; init; }
    public required string Summary { get; init; }
    public required bool InstallablePackageProduced { get; init; }
    public required IReadOnlyList<StageResult> Stages { get; init; }
    public string? RunDirectory { get; init; }
    public string? LogPath { get; init; }
    public string? ReportPath { get; init; }
    public FirmwareCheck? Firmware { get; init; }
}

public sealed record BuildProgress(string StageId, string Message);
