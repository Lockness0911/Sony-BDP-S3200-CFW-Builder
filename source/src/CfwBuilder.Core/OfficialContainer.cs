using System.IO.Compression;

namespace CfwBuilder;

public sealed class ContainerScan
{
    public bool SquashFsFound { get; init; }
    public int SharedPrefixLength { get; init; }
    public bool ReadableVersion { get; init; }
    public string Summary { get; init; } = "";
}

/// <summary>
/// Looks at the official update members. It does not decrypt them and it does not write them.
/// </summary>
public static class OfficialContainer
{
    private const int HeaderBytes = 256;
    private static readonly byte[] SquashMagic = { 0x68, 0x73, 0x71, 0x73 };

    public static ContainerScan Scan(string zipPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(zipPath))
        {
            return new ContainerScan
            {
                Summary = "The official zip was not available to scan.",
            };
        }

        using var archive = ZipFile.OpenRead(zipPath);
        var found = false;
        var heads = new List<byte[]>();
        var readableVersion = false;
        foreach (var member in OfficialFirmware.Members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.GetEntry(member.EntryName.Replace('\\', '/'));
            if (entry is null)
                continue;
            using var stream = entry.Open();
            var inspected = Inspect(stream, cancellationToken);
            heads.Add(inspected.Head);
            found |= inspected.SquashFsFound;
            if (member.EntryName.EndsWith(".ID", StringComparison.OrdinalIgnoreCase) && HasReadableVersion(inspected.Head))
                readableVersion = true;
        }

        var prefix = SharedPrefix(heads);
        var openFormat = heads.Any(IsOpenFormat);
        var summary = found
            ? "A SquashFS image is present in an official member."
            : "None of the four official members is a SquashFS image. " +
              "Processing stops at byte 0. The members share a " + prefix + "-byte header" +
              (openFormat ? "." : ", and none begins as zip, gzip, xz, or ELF.") +
              (readableVersion ? "" : " The ID members do not contain a readable version.");
        return new ContainerScan
        {
            SquashFsFound = found,
            SharedPrefixLength = prefix,
            ReadableVersion = readableVersion,
            Summary = summary,
        };
    }

    private static (bool SquashFsFound, byte[] Head) Inspect(Stream stream, CancellationToken cancellationToken)
    {
        var head = new List<byte>(HeaderBytes);
        var window = new byte[SquashMagic.Length - 1];
        var buffer = new byte[1024 * 1024];
        var found = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0)
                break;
            if (head.Count < HeaderBytes)
            {
                var take = Math.Min(HeaderBytes - head.Count, read);
                for (var i = 0; i < take; i++)
                    head.Add(buffer[i]);
            }

            if (!found && IndexOf(window, buffer, read) >= 0)
                found = true;
            if (found && head.Count >= HeaderBytes)
                break;
            if (read >= window.Length)
                Buffer.BlockCopy(buffer, read - window.Length, window, 0, window.Length);
            else
            {
                var combined = new byte[window.Length];
                Buffer.BlockCopy(window, read, combined, 0, window.Length - read);
                Buffer.BlockCopy(buffer, 0, combined, window.Length - read, read);
                window = combined;
            }
        }

        return (found, head.ToArray());
    }

    private static int SharedPrefix(IReadOnlyList<byte[]> heads)
    {
        if (heads.Count == 0)
            return 0;
        var limit = heads.Min(head => head.Length);
        var length = 0;
        for (; length < limit; length++)
        {
            var value = heads[0][length];
            if (heads.Any(head => head[length] != value))
                break;
        }

        return length;
    }

    private static bool IsOpenFormat(byte[] head)
    {
        if (head.Length >= 4 && head[0] == 0x50 && head[1] == 0x4b && head[2] == 0x03 && head[3] == 0x04)
            return true;
        if (head.Length >= 4 && head[0] == SquashMagic[0] && head[1] == SquashMagic[1] && head[2] == SquashMagic[2] && head[3] == SquashMagic[3])
            return true;
        if (head.Length >= 2 && head[0] == 0x1f && head[1] == 0x8b)
            return true;
        if (head.Length >= 6 && head[0] == 0xfd && head[1] == 0x37 && head[2] == 0x7a && head[3] == 0x58 && head[4] == 0x5a && head[5] == 0x00)
            return true;
        return head.Length >= 4 && head[0] == 0x7f && head[1] == 0x45 && head[2] == 0x4c && head[3] == 0x46;
    }

    private static bool HasReadableVersion(byte[] head)
    {
        var run = 0;
        foreach (var value in head)
        {
            if (value is >= 32 and <= 126)
            {
                run++;
                if (run >= 8)
                    return true;
            }
            else
            {
                run = 0;
            }
        }

        return false;
    }

    public static bool ContainsMagic(Stream stream, CancellationToken cancellationToken = default)
    {
        var window = new byte[SquashMagic.Length - 1];
        var buffer = new byte[1024 * 1024];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0)
                return false;
            if (IndexOf(window, buffer, read) >= 0)
                return true;
            if (read >= window.Length)
                Buffer.BlockCopy(buffer, read - window.Length, window, 0, window.Length);
            else
            {
                var combined = new byte[window.Length];
                Buffer.BlockCopy(window, read, combined, 0, window.Length - read);
                Buffer.BlockCopy(buffer, 0, combined, window.Length - read, read);
                window = combined;
            }
        }
    }

    private static int IndexOf(byte[] prefix, byte[] buffer, int count)
    {
        var total = prefix.Length + count;
        for (var i = 0; i <= total - SquashMagic.Length; i++)
        {
            var matched = true;
            for (var j = 0; j < SquashMagic.Length; j++)
            {
                var source = i + j < prefix.Length ? prefix[i + j] : buffer[i + j - prefix.Length];
                if (source != SquashMagic[j])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
                return i;
        }

        return -1;
    }
}
