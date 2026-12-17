using System.Security.Cryptography;

namespace CfwBuilder;

public static class Hashing
{
    public static string Sha256(Stream stream, CancellationToken cancellationToken = default)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1024 * 1024];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            hash.AppendData(buffer.AsSpan(0, read));
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public static string Sha256File(string path, CancellationToken cancellationToken = default)
    {
        using var stream = OpenReadOnly(path);
        return Sha256(stream, cancellationToken);
    }

    public static FileStream OpenReadOnly(string path)
    {
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }
}
