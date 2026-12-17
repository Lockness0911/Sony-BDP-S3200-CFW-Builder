using System.IO.Compression;

namespace CfwBuilder;

public sealed class MemberCheck
{
    public required string Name { get; init; }
    public long Size { get; init; }
    public string Sha256 { get; init; } = "";
    public bool SizeMatched { get; init; }
    public bool HashMatched { get; init; }
}

public sealed class FirmwareCheck
{
    public bool Accepted { get; init; }
    public string Summary { get; init; } = "";
    public long ZipSize { get; init; }
    public string ZipSha256 { get; init; } = "";
    public bool ZipContainerHashMatched { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    public IReadOnlyList<MemberCheck> Members { get; init; } = Array.Empty<MemberCheck>();
}

public static class FirmwareVerifier
{
    public static FirmwareCheck Verify(
        string path,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return Reject("Choose the official UPDATE_M19R0181.zip. The selected file is missing.");

        FileInfo info;
        try
        {
            info = new FileInfo(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Reject("The firmware file could not be read. " + ex.Message);
        }

        var notes = new List<string>();
        if (!string.Equals(info.Name, OfficialFirmware.FileName, StringComparison.OrdinalIgnoreCase))
        {
            notes.Add(
                "The file name is " + info.Name +
                ". The check uses the four members, so a renamed copy of the official update can still pass.");
        }

        string zipHash;
        try
        {
            progress?.Report("Hashing the zip container.");
            zipHash = Hashing.Sha256File(path, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (IOException ex) when (IsSharingViolation(ex))
        {
            return Reject("The firmware file could not be read. Close any program that is locking it.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Reject("The firmware file could not be read. " + ex.Message);
        }

        if (string.Equals(zipHash, OfficialFirmware.FactoryZipSha256, StringComparison.OrdinalIgnoreCase))
        {
            return Reject(
                "This is the factory M19.R.0116 archive. The Builder recognises only the official M19.R.0181 update.",
                info.Length,
                zipHash);
        }

        var containerMatched = string.Equals(zipHash, OfficialFirmware.ZipSha256, StringComparison.OrdinalIgnoreCase);
        if (!containerMatched)
        {
            notes.Add(
                "The zip container hash differs from the copy this project tested. " +
                "The four members decide the check, so an unchanged member set can still pass.");
        }

        try
        {
            using var stream = Hashing.OpenReadOnly(path);
            var magic = new byte[4];
            var magicRead = stream.Read(magic, 0, magic.Length);
            if (magicRead < 4 || magic[0] != (byte)'P' || magic[1] != (byte)'K')
            {
                return Reject("This file is not a zip archive.", info.Length, zipHash, notes);
            }

            stream.Position = 0;
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            var files = archive.Entries
                .Where(entry => entry.FullName.Length > 0 && !entry.FullName.EndsWith('/') && !entry.FullName.EndsWith('\\'))
                .Select(entry => (Entry: entry, Name: Normalize(entry.FullName)))
                .ToList();

            var expected = OfficialFirmware.Members.Select(member => member.EntryName).ToHashSet(StringComparer.Ordinal);
            var actual = files.Select(file => file.Name).ToList();
            var actualSet = actual.ToHashSet(StringComparer.Ordinal);

            if (actual.Count != actualSet.Count)
                return Reject("The archive contains a repeated member.", info.Length, zipHash, notes);

            var missing = expected.Where(name => !actualSet.Contains(name)).ToList();
            var extra = actualSet.Where(name => !expected.Contains(name)).ToList();
            if (missing.Count > 0 || extra.Count > 0)
            {
                var detail = new List<string>();
                if (missing.Count > 0)
                    detail.Add("missing " + string.Join(", ", missing));
                if (extra.Count > 0)
                    detail.Add("unexpected " + string.Join(", ", extra));
                return Reject(
                    "The archive does not contain exactly the four official M19.R.0181 members (" + string.Join("; ", detail) + ").",
                    info.Length,
                    zipHash,
                    notes);
            }

            var checks = new List<MemberCheck>();
            foreach (var member in OfficialFirmware.Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entry = files.Single(file => file.Name == member.EntryName).Entry;
                progress?.Report("Checking " + member.EntryName + ".");
                if (entry.Length != member.Size)
                {
                    return Reject(
                        member.EntryName + " is " + entry.Length + " bytes. The official member is " + member.Size + " bytes.",
                        info.Length,
                        zipHash,
                        notes,
                        checks);
                }

                string hash;
                using (var memberStream = entry.Open())
                    hash = Hashing.Sha256(memberStream, cancellationToken);

                var matched = string.Equals(hash, member.Sha256, StringComparison.OrdinalIgnoreCase);
                checks.Add(new MemberCheck
                {
                    Name = member.EntryName,
                    Size = entry.Length,
                    Sha256 = hash,
                    SizeMatched = true,
                    HashMatched = matched,
                });

                if (!matched)
                {
                    return Reject(
                        member.EntryName + " does not match M19.R.0181.",
                        info.Length,
                        zipHash,
                        notes,
                        checks);
                }
            }

            if (containerMatched)
                notes.Add("The zip container hash matches the copy this project tested.");

            return new FirmwareCheck
            {
                Accepted = true,
                Summary = "Official M19.R.0181 members matched. The zip was only read.",
                ZipSize = info.Length,
                ZipSha256 = zipHash,
                ZipContainerHashMatched = containerMatched,
                Notes = notes,
                Members = checks,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            return Reject("The archive is truncated or damaged.", info.Length, zipHash, notes);
        }
        catch (IOException ex) when (IsSharingViolation(ex))
        {
            return Reject("The firmware file could not be read. Close any program that is locking it.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Reject("The archive is truncated or damaged.", info.Length, zipHash, notes);
        }
    }

    private static string Normalize(string name)
    {
        return name.Replace('\\', '/').TrimStart('/');
    }

    private static FirmwareCheck Reject(
        string summary,
        long zipSize = 0,
        string zipSha256 = "",
        IReadOnlyList<string>? notes = null,
        IReadOnlyList<MemberCheck>? members = null)
    {
        return new FirmwareCheck
        {
            Accepted = false,
            Summary = summary,
            ZipSize = zipSize,
            ZipSha256 = zipSha256,
            Notes = notes ?? Array.Empty<string>(),
            Members = members ?? Array.Empty<MemberCheck>(),
        };
    }

    private static bool IsSharingViolation(IOException ex)
    {
        return ex.HResult == unchecked((int)0x80070020);
    }
}
