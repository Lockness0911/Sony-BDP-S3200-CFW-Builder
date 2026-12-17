using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace CfwBuilder.SquashFs;

public enum SquashKind
{
    Directory,
    File,
    Symlink,
}

public sealed class SquashNode
{
    public string Name { get; set; } = "";
    public SquashKind Kind { get; init; }
    public ushort Permissions { get; init; }
    public uint UserId { get; init; }
    public uint GroupId { get; init; }
    public uint Modified { get; init; }
    public byte[] Data { get; init; } = Array.Empty<byte>();
    public string Target { get; init; } = "";
    public List<SquashNode> Children { get; init; } = new();
}

public sealed class SquashImage
{
    public required SquashNode Root { get; init; }
    public required uint BlockSize { get; init; }
    public required uint Modified { get; init; }
    public required long BytesUsed { get; init; }
}

public sealed class SquashWriteOptions
{
    public uint BlockSize { get; init; } = 131_072;
    public uint Modified { get; init; }
    public CompressionLevel DataCompression { get; init; } = CompressionLevel.Optimal;
}

public static class SquashArchive
{
    private const int SuperblockSize = 96;
    private const uint Magic = 0x73717368;
    private const int MetadataSize = 8192;
    private const uint InvalidFragment = 0xffffffff;
    private const int CompressedBitBlock = 1 << 24;
    private const int Directory = 1;
    private const int File = 2;
    private const int Symlink = 3;
    private const int ExtendedDirectory = 8;
    private const int ExtendedFile = 9;

    public static void Write(Stream output, SquashNode root, SquashWriteOptions? options = null)
    {
        if (root.Kind != SquashKind.Directory)
            throw new InvalidOperationException("The filesystem root must be a directory.");
        options ??= new SquashWriteOptions();
        if (options.BlockSize < 4096 || (options.BlockSize & (options.BlockSize - 1)) != 0)
            throw new InvalidOperationException("SquashFS block size must be a power of two and at least 4096.");

        var flat = new List<BuiltNode>();
        Collect(root, flat);
        for (var i = 0; i < flat.Count; i++)
            flat[i].InodeNumber = (uint)(i + 1);

        var blockSize = options.BlockSize;
        var fileBytes = new MemoryStream();
        var fragmentTails = new List<PendingTail>();
        var stored = new Dictionary<string, BuiltNode>(StringComparer.Ordinal);
        var shared = new List<(BuiltNode Copy, BuiltNode Original)>();
        foreach (var node in flat.Where(item => item.Source.Kind == SquashKind.File))
        {
            var key = Convert.ToHexString(SHA256.HashData(node.Source.Data));
            if (stored.TryGetValue(key, out var original))
            {
                shared.Add((node, original));
                continue;
            }

            stored.Add(key, node);
            WriteFileData(fileBytes, node, blockSize, fragmentTails, options.DataCompression);
        }

        var fragments = PackFragments(fileBytes, fragmentTails, blockSize, options.DataCompression);
        foreach (var (copy, original) in shared)
        {
            copy.StartBlock = original.StartBlock;
            copy.BlockSizes.AddRange(original.BlockSizes);
            copy.Fragment = original.Fragment;
            copy.FragmentOffset = original.FragmentOffset;
        }

        var layouts = flat.Select(LayoutOf).ToList();
        var inodeOffset = 0;
        for (var i = 0; i < flat.Count; i++)
        {
            flat[i].UncompressedOffset = inodeOffset;
            inodeOffset += layouts[i];
        }

        var directoryBytes = new MemoryStream();
        foreach (var node in flat.Where(item => item.Source.Kind == SquashKind.Directory))
        {
            node.DirectoryOffset = (int)directoryBytes.Length;
            WriteDirectory(directoryBytes, node, flat);
        }

        var inodeBlob = new MemoryStream();
        foreach (var node in flat)
            WriteInode(inodeBlob, node, flat, directoryBytes.Length == 0);

        if (inodeBlob.Length != inodeOffset)
            throw new InvalidOperationException("Inode size changed while the filesystem was packed.");

        var inodeBlocks = SplitMetadata(inodeBlob.ToArray());
        var directoryBlocks = SplitMetadata(directoryBytes.ToArray());
        using var image = new MemoryStream();
        image.Write(new byte[96], 0, 96);
        fileBytes.Position = 0;
        fileBytes.CopyTo(image);
        var inodeTable = image.Position;
        var inodeBlockOffsets = WriteMetadataBlocks(image, inodeBlocks);
        var directoryTable = image.Position;
        WriteMetadataBlocks(image, directoryBlocks);
        var fragmentTable = WriteIndexedMetadata(image, fragments);
        var idTable = WriteIndexedMetadata(image, IdBytes(flat));
        var bytesUsed = image.Position;

        var rootRelative = inodeBlockOffsets[flat[0].UncompressedOffset / MetadataSize] - inodeTable;
        var rootReference = (rootRelative << 16) | (uint)(flat[0].UncompressedOffset % MetadataSize);
        image.Position = 0;
        WriteSuperblock(image, flat.Count, options, blockSize, rootReference, bytesUsed, inodeTable, directoryTable, fragmentTable, fragments.Length / 16, idTable, CountIds(flat));
        image.Position = 0;
        image.CopyTo(output);
    }

    public static SquashImage Read(Stream input)
    {
        using var copy = new MemoryStream();
        input.CopyTo(copy);
        var data = copy.ToArray();
        if (data.Length < 96)
            throw new InvalidDataException("The SquashFS image is truncated.");
        if (ReadU32(data, 0) != Magic)
            throw new InvalidDataException("This file is not a SquashFS image.");

        var modified = ReadU32(data, 8);
        var blockSize = ReadU32(data, 12);
        var fragmentCount = ReadU32(data, 16);
        var compression = ReadU16(data, 20);
        var blockLog = ReadU16(data, 22);
        var major = ReadU16(data, 28);
        if (compression != 1 || major != 4)
            throw new InvalidDataException("Builder 1.0.0 reads gzip SquashFS 4.0 images.");
        if (blockSize != 1u << blockLog)
            throw new InvalidDataException("The SquashFS block size does not match its block log.");

        var rootReference = ReadU64(data, 32);
        var bytesUsed = (long)ReadU64(data, 40);
        var idTable = (long)ReadU64(data, 48);
        var inodeTable = (long)ReadU64(data, 64);
        var directoryTable = (long)ReadU64(data, 72);
        var fragmentTable = (long)ReadU64(data, 80);
        var ids = ReadIdTable(data, idTable, ReadU16(data, 26));
        var fragmentIndex = fragmentCount == 0 ? Array.Empty<long>() : ReadIndex(data, fragmentTable, FragmentIndexCount(fragmentCount));
        var fragments = fragmentCount == 0 ? Array.Empty<Fragment>() : ReadFragments(data, fragmentIndex, fragmentCount);
        var root = ReadInode(data, inodeTable, directoryTable, fragments, ids, blockSize, inodeTable + (long)(rootReference >> 16), (int)(rootReference & 0xffff));
        root.Name = "";
        return new SquashImage { Root = root, BlockSize = blockSize, Modified = modified, BytesUsed = bytesUsed };
    }

    private static void Collect(SquashNode node, List<BuiltNode> flat)
    {
        flat.Add(new BuiltNode { Source = node });
        if (node.Kind != SquashKind.Directory)
            return;
        foreach (var child in node.Children.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (string.IsNullOrEmpty(child.Name) || child.Name.Contains('/') || child.Name.Contains('\0'))
                throw new InvalidOperationException("A filesystem name is empty or contains a slash.");
            if (Encoding.UTF8.GetByteCount(child.Name) > 256)
                throw new InvalidOperationException("A filesystem name is longer than 256 bytes.");
            Collect(child, flat);
        }
    }

    private static void WriteFileData(Stream data, BuiltNode node, uint blockSize, List<PendingTail> tails, CompressionLevel level)
    {
        var bytes = node.Source.Data;
        var full = bytes.Length / (int)blockSize;
        node.StartBlock = full == 0 ? 0 : data.Position;
        for (var i = 0; i < full; i++)
        {
            var raw = bytes.AsSpan(i * (int)blockSize, (int)blockSize).ToArray();
            node.BlockSizes.Add(WriteDataBlock(data, raw, level));
        }

        var tail = bytes.Length % (int)blockSize;
        if (tail == 0)
        {
            node.Fragment = InvalidFragment;
            return;
        }

        tails.Add(new PendingTail { Node = node, Tail = bytes[^tail..] });
    }

    private static byte[] PackFragments(Stream data, List<PendingTail> tails, uint blockSize, CompressionLevel level)
    {
        using var entries = new MemoryStream();
        var buffer = new MemoryStream();
        uint slot = 0;
        void Flush()
        {
            if (buffer.Length == 0)
                return;
            var start = data.Position;
            var size = WriteDataBlock(data, buffer.ToArray(), level);
            WriteU64(entries, (ulong)(start + SuperblockSize));
            WriteU32(entries, size);
            WriteU32(entries, 0);
            buffer.SetLength(0);
            slot++;
        }

        foreach (var tail in tails)
        {
            if (buffer.Length > 0 && buffer.Length + tail.Tail.Length > blockSize)
                Flush();
            tail.Node.Fragment = slot;
            tail.Node.FragmentOffset = (uint)buffer.Length;
            buffer.Write(tail.Tail);
        }

        Flush();
        return entries.ToArray();
    }

    private static uint WriteDataBlock(Stream data, byte[] raw, CompressionLevel level)
    {
        var compressed = Zlib(raw, level);
        if (compressed.Length >= raw.Length)
        {
            data.Write(raw);
            return (uint)raw.Length | CompressedBitBlock;
        }

        data.Write(compressed);
        return (uint)compressed.Length;
    }

    private static int LayoutOf(BuiltNode node)
    {
        return node.Source.Kind switch
        {
            SquashKind.Directory => 32,
            SquashKind.File => 32 + (node.BlockSizes.Count * 4),
            SquashKind.Symlink => 24 + Encoding.UTF8.GetByteCount(node.Source.Target),
            _ => throw new InvalidOperationException("Unsupported filesystem entry."),
        };
    }

    private static void WriteDirectory(Stream directory, BuiltNode node, List<BuiltNode> flat)
    {
        var children = flat
            .Where(item => node.Source.Children.Contains(item.Source))
            .OrderBy(item => item.Source.Name, StringComparer.Ordinal)
            .ToList();
        BuiltNode? groupLeader = null;
        var group = new List<BuiltNode>();
        void FlushGroup()
        {
            if (group.Count == 0 || groupLeader is null)
                return;
            WriteU32(directory, (uint)(group.Count - 1));
            WriteU32(directory, (uint)MetadataRelative(groupLeader.UncompressedOffset));
            WriteU32(directory, groupLeader.InodeNumber);
            foreach (var child in group)
            {
                WriteU16(directory, (ushort)(child.UncompressedOffset % MetadataSize));
                WriteU16(directory, (ushort)(short)(child.InodeNumber - groupLeader.InodeNumber));
                WriteU16(directory, (ushort)KindType(child.Source.Kind));
                var name = Encoding.UTF8.GetBytes(child.Source.Name);
                WriteU16(directory, (ushort)(name.Length - 1));
                directory.Write(name);
            }

            group.Clear();
        }

        foreach (var child in children)
        {
            var sameBlock = groupLeader is not null &&
                child.UncompressedOffset / MetadataSize == groupLeader.UncompressedOffset / MetadataSize &&
                Math.Abs((long)child.InodeNumber - groupLeader.InodeNumber) < 32768;
            if (!sameBlock)
            {
                FlushGroup();
                groupLeader = child;
            }

            group.Add(child);
        }

        FlushGroup();
        node.DirectoryLength = (int)directory.Length - node.DirectoryOffset;
        if (node.DirectoryLength + 3 > ushort.MaxValue)
            throw new InvalidOperationException("A directory is too large for this SquashFS writer.");
    }

    private static void WriteInode(Stream inode, BuiltNode node, List<BuiltNode> flat, bool emptyDirectories)
    {
        var type = KindType(node.Source.Kind);
        WriteU16(inode, (ushort)type);
        WriteU16(inode, (ushort)(TypeMode(node.Source.Kind) | node.Source.Permissions));
        WriteU16(inode, (ushort)IdIndex(flat, node.Source.UserId));
        WriteU16(inode, (ushort)IdIndex(flat, node.Source.GroupId));
        WriteU32(inode, node.Source.Modified);
        WriteU32(inode, node.InodeNumber);
        switch (node.Source.Kind)
        {
            case SquashKind.Directory:
                var subdirectories = node.Source.Children.Count(child => child.Kind == SquashKind.Directory);
                var parent = ParentNumber(node, flat);
                WriteU32(inode, emptyDirectories ? 0 : (uint)MetadataRelative(node.DirectoryOffset));
                WriteU32(inode, (uint)(2 + subdirectories));
                WriteU16(inode, (ushort)(node.DirectoryLength + 3));
                WriteU16(inode, emptyDirectories ? (ushort)0 : (ushort)(node.DirectoryOffset % MetadataSize));
                WriteU32(inode, parent);
                break;
            case SquashKind.File:
                WriteU32(inode, node.BlockSizes.Count == 0 ? 0 : (uint)(node.StartBlock + SuperblockSize));
                WriteU32(inode, node.Fragment);
                WriteU32(inode, node.FragmentOffset);
                WriteU32(inode, (uint)node.Source.Data.Length);
                foreach (var size in node.BlockSizes)
                    WriteU32(inode, size);
                break;
            case SquashKind.Symlink:
                var target = Encoding.UTF8.GetBytes(node.Source.Target);
                WriteU32(inode, 1);
                WriteU32(inode, (uint)target.Length);
                inode.Write(target);
                break;
        }
    }

    private static int MetadataRelative(int uncompressedOffset)
    {
        return (uncompressedOffset / MetadataSize) * (2 + MetadataSize);
    }

    private static uint ParentNumber(BuiltNode node, List<BuiltNode> flat)
    {
        foreach (var candidate in flat)
        {
            if (candidate.Source.Kind == SquashKind.Directory && candidate.Source.Children.Contains(node.Source))
                return candidate.InodeNumber;
        }

        return node.InodeNumber;
    }

    private static int IdIndex(List<BuiltNode> flat, uint id)
    {
        var ids = Ids(flat);
        var index = ids.IndexOf(id);
        if (index < 0)
            throw new InvalidOperationException("A user or group id was not recorded.");
        return index;
    }

    private static List<uint> Ids(List<BuiltNode> flat)
    {
        var ids = new List<uint>();
        foreach (var node in flat)
        {
            if (!ids.Contains(node.Source.UserId))
                ids.Add(node.Source.UserId);
            if (!ids.Contains(node.Source.GroupId))
                ids.Add(node.Source.GroupId);
        }

        return ids;
    }

    private static int CountIds(List<BuiltNode> flat) => Ids(flat).Count;

    private static byte[] IdBytes(List<BuiltNode> flat)
    {
        using var stream = new MemoryStream();
        foreach (var id in Ids(flat))
            WriteU32(stream, id);
        return stream.ToArray();
    }

    private static List<byte[]> SplitMetadata(byte[] blob)
    {
        var blocks = new List<byte[]>();
        if (blob.Length == 0)
            return blocks;
        for (var offset = 0; offset < blob.Length; offset += MetadataSize)
        {
            var length = Math.Min(MetadataSize, blob.Length - offset);
            var block = new byte[length];
            Buffer.BlockCopy(blob, offset, block, 0, length);
            blocks.Add(block);
        }

        return blocks;
    }

    private static List<long> WriteMetadataBlocks(Stream image, List<byte[]> blocks)
    {
        var offsets = new List<long>();
        foreach (var block in blocks)
        {
            offsets.Add(image.Position);
            WriteU16(image, (ushort)(block.Length | 0x8000));
            image.Write(block);
        }

        return offsets;
    }

    private static long WriteIndexedMetadata(Stream image, byte[] payload)
    {
        if (payload.Length == 0)
            return -1;
        var blocks = SplitMetadata(payload);
        var positions = WriteMetadataBlocks(image, blocks);
        var index = image.Position;
        foreach (var position in positions)
            WriteU64(image, (ulong)position);
        return index;
    }

    private static void WriteSuperblock(
        Stream image,
        int inodeCount,
        SquashWriteOptions options,
        uint blockSize,
        long rootReference,
        long bytesUsed,
        long inodeTable,
        long directoryTable,
        long fragmentTable,
        int fragmentCount,
        long idTable,
        int idCount)
    {
        ushort flags = 1 | (1 << 1) | (1 << 9) | (1 << 11);
        WriteU32(image, Magic);
        WriteU32(image, (uint)inodeCount);
        WriteU32(image, options.Modified);
        WriteU32(image, blockSize);
        WriteU32(image, (uint)fragmentCount);
        WriteU16(image, 1);
        WriteU16(image, (ushort)TrailingZeros(blockSize));
        WriteU16(image, flags);
        WriteU16(image, (ushort)idCount);
        WriteU16(image, 4);
        WriteU16(image, 0);
        WriteU64(image, (ulong)rootReference);
        WriteU64(image, (ulong)bytesUsed);
        WriteU64(image, (ulong)idTable);
        WriteU64(image, ulong.MaxValue);
        WriteU64(image, (ulong)inodeTable);
        WriteU64(image, (ulong)directoryTable);
        WriteU64(image, (ulong)fragmentTable);
        WriteU64(image, ulong.MaxValue);
    }

    private static SquashNode ReadInode(
        byte[] data,
        long inodeTable,
        long directoryTable,
        Fragment[] fragments,
        uint[] ids,
        uint blockSize,
        long blockPosition,
        int offset)
    {
        var cursor = new MetadataCursor(data, blockPosition, offset);
        var type = cursor.U16();
        var mode = cursor.U16();
        var uid = ids[cursor.U16()];
        var gid = ids[cursor.U16()];
        var modified = cursor.U32();
        var inodeNumber = cursor.U32();
        var permissions = (ushort)(mode & 0x0fff);
        if (type is Directory or ExtendedDirectory)
        {
            uint start;
            uint fileSize;
            ushort dirOffset;
            if (type == Directory)
            {
                start = cursor.U32();
                cursor.U32();
                fileSize = cursor.U16();
                dirOffset = cursor.U16();
                cursor.U32();
            }
            else
            {
                cursor.U32();
                fileSize = cursor.U32();
                start = cursor.U32();
                cursor.U32();
                cursor.U16();
                dirOffset = cursor.U16();
                cursor.U32();
            }

            var node = NewNode("", SquashKind.Directory, permissions, uid, gid, modified);
            if (fileSize < 3)
                throw new InvalidDataException("A SquashFS directory is truncated.");
            if (fileSize == 3)
                return node;
            var listing = new MetadataCursor(data, directoryTable + start, dirOffset);
            var remaining = (int)fileSize - 3;
            while (remaining > 0)
            {
                var count = listing.U32() + 1;
                var inodeBlock = listing.U32();
                var baseInode = listing.U32();
                remaining -= 12;
                for (var i = 0; i < count; i++)
                {
                    var childOffset = listing.U16();
                    var delta = (short)listing.U16();
                    listing.U16();
                    var nameLength = listing.U16() + 1;
                    var name = listing.Text(nameLength);
                    remaining -= 8 + nameLength;
                    var child = ReadInode(data, inodeTable, directoryTable, fragments, ids, blockSize, inodeTable + inodeBlock, childOffset);
                    _ = baseInode;
                    _ = delta;
                    node.Children.Add(new SquashNode
                    {
                        Name = name,
                        Kind = child.Kind,
                        Permissions = child.Permissions,
                        UserId = child.UserId,
                        GroupId = child.GroupId,
                        Modified = child.Modified,
                        Data = child.Data,
                        Target = child.Target,
                        Children = child.Children,
                    });
                }
            }

            return node;
        }

        if (type is File or ExtendedFile)
        {
            long start;
            long fileSize;
            uint fragment;
            uint fragmentOffset;
            if (type == File)
            {
                start = cursor.U32();
                fragment = cursor.U32();
                fragmentOffset = cursor.U32();
                fileSize = cursor.U32();
            }
            else
            {
                start = (long)cursor.U64();
                fileSize = (long)cursor.U64();
                cursor.U64();
                cursor.U32();
                fragment = cursor.U32();
                fragmentOffset = cursor.U32();
                cursor.U32();
            }

            var blocks = fragment == InvalidFragment
                ? (fileSize == 0 ? 0 : (int)((fileSize + blockSize - 1) / blockSize))
                : (int)(fileSize / blockSize);
            var stored = new uint[blocks];
            for (var i = 0; i < blocks; i++)
                stored[i] = cursor.U32();
            var content = new MemoryStream();
            foreach (var block in stored)
            {
                var size = (int)(block & 0x00ffffff);
                if (size == 0)
                {
                    var hole = (int)Math.Min(blockSize, (ulong)fileSize - (ulong)content.Length);
                    if (hole > 0)
                        content.Write(new byte[hole]);
                    continue;
                }

                var compressed = (block & CompressedBitBlock) == 0;
                var raw = new byte[size];
                Buffer.BlockCopy(data, (int)start, raw, 0, size);
                start += size;
                var plain = compressed ? Inflate(raw) : raw;
                content.Write(plain);
            }

            if (fragment != InvalidFragment)
            {
                var tail = fileSize % blockSize;
                var entry = fragments[fragment];
                var raw = new byte[entry.StoredSize];
                Buffer.BlockCopy(data, (int)entry.Start, raw, 0, raw.Length);
                var plain = entry.Compressed ? Inflate(raw) : raw;
                content.Write(plain, (int)fragmentOffset, (int)tail);
            }

            return NewNode("", SquashKind.File, permissions, uid, gid, modified, content.ToArray());
        }

        if (type == Symlink)
        {
            cursor.U32();
            var length = (int)cursor.U32();
            return new SquashNode
            {
                Kind = SquashKind.Symlink,
                Permissions = permissions,
                UserId = uid,
                GroupId = gid,
                Modified = modified,
                Target = cursor.Text(length),
            };
        }

        throw new InvalidDataException("The SquashFS image contains an entry type this reader does not handle.");
    }

    private static uint[] ReadIdTable(byte[] data, long index, int count)
    {
        var blocks = (count * 4 + MetadataSize - 1) / MetadataSize;
        var positions = ReadIndex(data, index, blocks);
        var bytes = ReadMetadataBytes(data, positions, count * 4);
        var ids = new uint[count];
        for (var i = 0; i < count; i++)
            ids[i] = ReadU32(bytes, i * 4);
        return ids;
    }

    private static Fragment[] ReadFragments(byte[] data, long[] index, uint count)
    {
        var bytes = ReadMetadataBytes(data, index, (int)count * 16);
        var fragments = new Fragment[count];
        for (var i = 0; i < count; i++)
        {
            var size = ReadU32(bytes, (i * 16) + 8);
            fragments[i] = new Fragment
            {
                Start = (long)ReadU64(bytes, i * 16),
                StoredSize = (int)(size & 0x00ffffff),
                Compressed = (size & CompressedBitBlock) == 0,
            };
        }

        return fragments;
    }

    private static byte[] ReadMetadataBytes(byte[] data, long[] blocks, int count)
    {
        using var output = new MemoryStream();
        foreach (var block in blocks)
        {
            var cursor = new MetadataCursor(data, block, 0);
            var chunk = cursor.TakeBlock();
            output.Write(chunk);
        }

        var bytes = output.ToArray();
        if (bytes.Length < count)
            throw new InvalidDataException("A SquashFS table is truncated.");
        return bytes.Take(count).ToArray();
    }

    private static long[] ReadIndex(byte[] data, long position, int count)
    {
        var index = new long[count];
        for (var i = 0; i < count; i++)
            index[i] = (long)ReadU64(data, (int)position + (i * 8));
        return index;
    }

    private static int FragmentIndexCount(uint count)
    {
        return (int)(((long)count * 16 + MetadataSize - 1) / MetadataSize);
    }

    private static SquashNode NewNode(string name, SquashKind kind, ushort permissions, uint uid, uint gid, uint modified, byte[]? data = null)
    {
        return new SquashNode
        {
            Name = name,
            Kind = kind,
            Permissions = permissions,
            UserId = uid,
            GroupId = gid,
            Modified = modified,
            Data = data ?? Array.Empty<byte>(),
        };
    }

    private static int KindType(SquashKind kind) => kind switch
    {
        SquashKind.Directory => Directory,
        SquashKind.File => File,
        SquashKind.Symlink => Symlink,
        _ => throw new InvalidOperationException("Unsupported filesystem entry."),
    };

    private static int TypeMode(SquashKind kind) => kind switch
    {
        SquashKind.Directory => 0x4000,
        SquashKind.File => 0x8000,
        SquashKind.Symlink => 0xa000,
        _ => 0,
    };

    private static int TrailingZeros(uint value)
    {
        var count = 0;
        while ((value & 1) == 0)
        {
            value >>= 1;
            count++;
        }

        return count;
    }

    private static byte[] Zlib(byte[] raw, CompressionLevel level)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, level, leaveOpen: true))
            zlib.Write(raw);
        return output.ToArray();
    }

    private static byte[] Inflate(byte[] stored)
    {
        using var input = new MemoryStream(stored);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    private static uint ReadU32(byte[] data, int offset) => BitConverter.ToUInt32(data, offset);

    private static ushort ReadU16(byte[] data, int offset) => BitConverter.ToUInt16(data, offset);

    private static ulong ReadU64(byte[] data, int offset) => BitConverter.ToUInt64(data, offset);

    private static void WriteU16(Stream stream, ushort value) => stream.Write(BitConverter.GetBytes(value));

    private static void WriteU32(Stream stream, uint value) => stream.Write(BitConverter.GetBytes(value));

    private static void WriteU64(Stream stream, ulong value) => stream.Write(BitConverter.GetBytes(value));

    private sealed class BuiltNode
    {
        public SquashNode Source { get; init; } = new();
        public uint InodeNumber { get; set; }
        public int UncompressedOffset { get; set; }
        public long StartBlock { get; set; }
        public uint Fragment { get; set; } = InvalidFragment;
        public uint FragmentOffset { get; set; }
        public List<uint> BlockSizes { get; } = new();
        public int DirectoryOffset { get; set; }
        public int DirectoryLength { get; set; }
    }

    private sealed class PendingTail
    {
        public BuiltNode Node { get; init; } = new();
        public byte[] Tail { get; init; } = Array.Empty<byte>();
    }

    private struct Fragment
    {
        public long Start;
        public int StoredSize;
        public bool Compressed;
    }

    private sealed class MetadataCursor
    {
        private readonly byte[] _data;
        private long _position;
        private byte[] _block = Array.Empty<byte>();
        private int _offset;

        public MetadataCursor(byte[] data, long position, int offset)
        {
            _data = data;
            _position = position;
            Load();
            _offset = offset;
        }

        public ushort U16() => (ushort)(Take() | (Take() << 8));

        public uint U32()
        {
            uint value = 0;
            for (var i = 0; i < 4; i++)
                value |= (uint)Take() << (8 * i);
            return value;
        }

        public ulong U64()
        {
            ulong value = 0;
            for (var i = 0; i < 8; i++)
                value |= (ulong)Take() << (8 * i);
            return value;
        }

        public string Text(int length)
        {
            var bytes = new byte[length];
            for (var i = 0; i < length; i++)
                bytes[i] = (byte)Take();
            return Encoding.UTF8.GetString(bytes);
        }

        public byte[] TakeBlock() => _block;

        private int Take()
        {
            if (_offset >= _block.Length)
            {
                Load();
                _offset = 0;
            }

            return _block[_offset++];
        }

        private void Load()
        {
            if (_position < 0 || _position + 2 > _data.Length)
                throw new InvalidDataException("SquashFS metadata block at " + _position + " is outside the " + _data.Length + " byte image.");
            var header = ReadU16(_data, (int)_position);
            var stored = header & 0x7fff;
            var compressed = (header & 0x8000) == 0;
            var raw = new byte[stored];
            Buffer.BlockCopy(_data, (int)_position + 2, raw, 0, stored);
            _position += 2 + stored;
            _block = compressed ? Inflate(raw) : raw;
        }
    }
}
