using System.IO.Compression;
using System.Security.Cryptography;
using CfwBuilder.SquashFs;

namespace CfwBuilder.Filesystem;

public sealed class PlayerRootfsResult
{
    public bool Verified { get; init; }
    public long BytesUsed { get; init; }
    public long ImageLength { get; init; }
    public long Remaining { get; init; }
    public int StockEntries { get; init; }
    public int Symlinks { get; init; }
    public int PublicPaths { get; init; }
    public string Summary { get; init; } = "";
    public IReadOnlyList<string> Differences { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Rebuilds a player rootfs from a stock SquashFS image. Sony files stay. Public manifest files are added.
/// </summary>
public static class PlayerRootfs
{
    public static PlayerRootfsResult Rebuild(
        Stream stock,
        Stream output,
        string? stagedDirectory,
        bool includePublicManifest,
        FilesystemOptimisation? optimisation = null,
        CancellationToken cancellationToken = default)
    {
        var source = SquashArchive.Read(stock);
        var stockEntries = Snapshot(source.Root);
        var symlinks = stockEntries.Values.Count(entry => entry.Kind == SquashKind.Symlink);
        IReadOnlyList<string> placed = Array.Empty<string>();
        var replaced = new HashSet<string>(optimisation?.ReplacedPaths() ?? Array.Empty<string>(), StringComparer.Ordinal);
        if (includePublicManifest)
        {
            var installed = FilesystemAssembler.InstallPublicManifest(source.Root, stagedDirectory, cancellationToken);
            if (installed.Mismatch is not null)
                throw new InvalidOperationException(installed.Mismatch + " does not match the embedded component.");
            placed = installed.Placed;
        }

        optimisation?.Apply(source.Root, stagedDirectory);
        if (includePublicManifest)
            FilesystemOptimisation.LinkStockModules(source.Root);
        var changed = stockEntries.Where(entry => !replaced.Contains(entry.Key) && !Same(entry.Value, Find(source.Root, entry.Key))).ToList();
        if (changed.Count > 0)
        {
            return new PlayerRootfsResult
            {
                Verified = false,
                StockEntries = stockEntries.Count,
                Symlinks = symlinks,
                PublicPaths = placed.Count,
                Summary = "A stock player file changed: " + changed[0].Key,
            };
        }

        SquashArchive.Write(output, source.Root, new SquashWriteOptions
        {
            BlockSize = source.BlockSize,
            Modified = source.Modified,
            DataCompression = optimisation?.DataCompression ?? CompressionLevel.Optimal,
        });
        output.Flush();
        output.Position = 0;
        var restored = SquashArchive.Read(output);
        var differences = new List<string>();
        FilesystemAssembler.Compare(source.Root, restored.Root, "", differences);
        var length = output.Length;
        var remaining = ComponentPlacement.CapacityBytes - restored.BytesUsed;
        return new PlayerRootfsResult
        {
            Verified = differences.Count == 0,
            BytesUsed = restored.BytesUsed,
            ImageLength = length,
            Remaining = remaining,
            StockEntries = stockEntries.Count,
            Symlinks = symlinks,
            PublicPaths = placed.Count,
            Summary = differences.Count == 0
                ? "Rebuilt player rootfs uses " + restored.BytesUsed + " bytes. " + remaining + " bytes remain in the " + ComponentPlacement.CapacityBytes + " byte partition."
                : differences[0],
            Differences = differences,
        };
    }

    private static bool Same(NodeRecord expected, SquashNode? actual)
    {
        if (actual is null || expected.Kind != actual.Kind || expected.Permissions != actual.Permissions || expected.UserId != actual.UserId || expected.GroupId != actual.GroupId)
            return false;
        if (expected.Kind == SquashKind.File)
            return string.Equals(expected.Hash, Convert.ToHexString(SHA256.HashData(actual.Data)), StringComparison.Ordinal);
        if (expected.Kind == SquashKind.Symlink)
            return expected.Target == actual.Target;
        return true;
    }

    private static Dictionary<string, NodeRecord> Snapshot(SquashNode root)
    {
        var entries = new Dictionary<string, NodeRecord>(StringComparer.Ordinal);
        Walk(root, "", entries);
        return entries;
    }

    private static void Walk(SquashNode node, string path, Dictionary<string, NodeRecord> entries)
    {
        if (path.Length > 0)
        {
            entries.Add(path, new NodeRecord
            {
                Kind = node.Kind,
                Permissions = node.Permissions,
                UserId = node.UserId,
                GroupId = node.GroupId,
                Target = node.Target,
                Hash = node.Kind == SquashKind.File ? Convert.ToHexString(SHA256.HashData(node.Data)) : "",
            });
        }

        if (node.Kind != SquashKind.Directory)
            return;
        foreach (var child in node.Children)
            Walk(child, path.Length == 0 ? child.Name : path + "/" + child.Name, entries);
    }

    private static SquashNode? Find(SquashNode root, string path)
    {
        var node = root;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (node.Kind != SquashKind.Directory)
                return null;
            var child = node.Children.FirstOrDefault(item => item.Name == part);
            if (child is null)
                return null;
            node = child;
        }

        return node;
    }

    private sealed class NodeRecord
    {
        public SquashKind Kind { get; init; }
        public ushort Permissions { get; init; }
        public uint UserId { get; init; }
        public uint GroupId { get; init; }
        public string Target { get; init; } = "";
        public string Hash { get; init; } = "";
    }
}
