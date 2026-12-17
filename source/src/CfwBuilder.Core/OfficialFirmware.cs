namespace CfwBuilder;

public sealed record OfficialMember(string EntryName, long Size, string Sha256);

/// <summary>
/// The official Sony update this project has already identified.
/// Sony publishes the download page, the file name, and the size.
/// The member hashes are from the copy tested in this project. Sony does not publish them.
/// </summary>
public static class OfficialFirmware
{
    public const string FileName = "UPDATE_M19R0181.zip";
    public const string Version = "M19.R.0181";
    public const long ZipSize = 94_486_373;
    public const string ZipSha256 = "e75da8856ac8d1b87c1469000cf5a53c44e588f0c48eb111722c7c5b910cb796";

    public const string DownloadPage = "https://www.sony.com/electronics/support/downloads/00015894";
    public const string ModelDownloadsPage = "https://www.sony.com/electronics/support/product/bdp-s3200/downloads";

    public const string FactoryFileName = "UPDATE_M19R0116.ZIP";
    public const long FactoryZipSize = 94_856_616;
    public const string FactoryZipSha256 = "ea96c6f12915594dcf94d0408e3cf7dd6c0115a64223bb1b9efbccc00d463946";

    public static readonly IReadOnlyList<OfficialMember> Members = new OfficialMember[]
    {
        new("UPDATE/MSB19-FW.BIN", 76_660_032, "db04b6e1aee0ebee024dd5bed28a3fd1f77c89ecd73ced8ffee0eb62c8776b44"),
        new("UPDATE/MSB19-FW.ID", 160, "7db002140bbbd21e9c655109f4d0d923a9cd72a3bc984e61d0c2b9f1e716e7e0"),
        new("UPDATE/MSB19-FW_MB.BIN", 17_796_720, "017b880df73ff6c350c0e40e1cfe5308344c9ef4f84b31fb24b0d3bee5886788"),
        new("UPDATE/MSB19-FW_MB.ID", 160, "fa25f8e11953aafe34b8584e1279345ba00311bd0e1f93df1655627ce357e048"),
    };

    public static string ObtainInstructions { get; } =
        "Obtain UPDATE_M19R0181.zip yourself from Sony's page for the BDP-S3200. " +
        "This application does not download it and does not accept a licence for you. " +
        "Sony USA lists that file name at 94,486,373 bytes. " +
        "This project recognises the update by the four member hashes, which Sony does not publish.";
}
