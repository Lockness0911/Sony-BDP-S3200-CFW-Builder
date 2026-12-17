using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CfwBuilder.SquashFs;

namespace CfwBuilder.Filesystem;

/// <summary>
/// Experimental stock-filesystem profile. It is separate from the public manifest.
/// </summary>
public sealed class FilesystemOptimisation
{
    public const string NetflixPath = "usr/local/bin/netflix_qt/netflix";
    public const string VuduPath = "usr/local/bin/vudu_client";
    public const string DefaultPagePath = "usr/browser/defaultpage/defaultpage.html";
    public const string BrowserPath = "usr/local/bin/browser.sh";
    public const string BrowserNosafePath = "usr/local/bin/browser_nosafe.sh";
    public const string ResumePath = "usr/bin/sony_platform_resume.sh";
    public const string StockMtkPath = "lib/directfb-1.2-0/systems/libdirectfb_mtk.so";
    public const string StockMt85Path = "lib/directfb-1.2-0/gfxdrivers/libdirectfb_mt85.so";
    public const string StockKeyboardPath = "lib/directfb-1.2-0/inputdrivers/libdirectfb_keyboard.so";
    public const string LinkedMtkPath = "usr/local/cfw_graphics/modules/systems/libdirectfb_mtk.so";
    public const string LinkedMt85Path = "usr/local/cfw_graphics/modules/gfxdrivers/libdirectfb_mt85.so";
    public const string LinkedKeyboardPath = "usr/local/cfw_graphics/modules/inputdrivers/libdirectfb_keyboard.so";
    public const string StockKeyboardHash = "89e7e1f6e2a50ca4d862e54b593b7f6f340ef0dc2f675a007d3e51ebee440a64";
    public const int StockKeyboardBytes = 10_208;

    public const long StockPublicBytesUsed = 68_892_400;
    public const long StockPublicRemaining = 2_914_576;
    public const string ValidatedDirectFbHash = "18ba43d1d8be8b8bcf49c712b811451cb696e73d9ff56922d8b3e2c2438df41b";
    public const long ValidatedDirectFbBytes = 545_008;
    public const string ExperimentalDirectFbHash = "0b03f1106aba596f6f54fc759f00b9c107cff62bcc76cc806d33a3fdbf8d55e2";
    public const long ExperimentalDirectFbBytes = 531_448;
    public const string StockMtkHash = "04c4d6d619dfa8992e221cb85b1aadaced63aed60df933a0923c433bc878c450";
    public const string StockMt85Hash = "c353384e262bda9be33dc51c83b9518b2142c4548b98746d417ab6a955afe8ef";
    public const string ValidatedMtkHash = "73a481541be19ef07e4c99d7cfbd264b5e5d5b0739dc3c7115acc993dfccb4fd";
    public const string ValidatedMt85Hash = "b460cef5c475f4116ccca36fc69c1dc8e9ceb670b1611dd5363b9f0fcd70bbd5";
    public const int PlayerVersionSlot = 17_370_244;
    public const string StockPlayerSlot = "0181";
    public const string PackagePlayerSlot = "0236";
    public const string HardwarePlayerSlot = "0239";
    public const string ValidatedV240PlayerSlot = "0240";
    public const string ProductionPlayerSlot = "0241";
    public const string DiagnosticPlayerSlot = "0238";
    public const string JoinDiagnosticMarker = "SONY_JOIN_DIAG.ENABLE";
    public const string JoinProbeHash = "c1aa93a689994d9eb5f561ed8da3a8e25bc8a67db5cfe5839e5af651d218e8ca";
    public const string JoinTraceHash = "c20cce95abfec3cf15196dad1f24132aa8ef3cd5af5997c46054b43b6a209d4f";
    public const string JoinRunnerHash = "e4b57fd9af2e3c8480fde84c602a6607454b5c1fc5b355d5a59e7b7b196afe2d";

    public static FilesystemOptimisation HardwareValidation() => new()
    {
        Name = "FilesystemOptimisation.HardwareValidation",
        ReplaceNetflix = true,
        ReplaceVudu = true,
        InstallStartup = true,
        LinkStockGraphics = true,
        AdvancePlayerSlot = true,
        PlayerRevision = ProductionPlayerSlot,
        DataCompression = CompressionLevel.SmallestSize,
    };

    public string Name { get; init; } = "FilesystemOptimisation";
    public bool ReferencePackage { get; init; }
    public bool ReplaceNetflix { get; init; }
    public bool ReplaceVudu { get; init; }
    public bool InstallStartup { get; init; }
    public bool LinkStockGraphics { get; init; }
    public bool AdvancePlayerSlot { get; init; }
    public string PlayerRevision { get; init; } = "";
    public CompressionLevel DataCompression { get; init; } = CompressionLevel.Optimal;

    public static ReadOnlySpan<byte> NetflixStub => "#!/bin/sh\n# Player menu entry for the discontinued Netflix client.\n# Sony has discontinued Netflix on the BDP-S3200.\n# Developer: Lockness01\necho \"Netflix has been discontinued on this player.\" >&2\nexit 1\n"u8;

    public static ReadOnlySpan<byte> VuduStub => "#!/bin/sh\n# Player menu entry for the discontinued Vudu client.\n# Sony has discontinued Vudu on the BDP-S3200.\n# Developer: Lockness01\necho \"Vudu has been discontinued on this player.\" >&2\nexit 1\n"u8;

    public static ReadOnlySpan<byte> BrowserEntry => "#!/bin/sh\n# Browser menu entry. Starts the homebrew session, then returns to the player.\n# Developer: Lockness01\nPATH=/bin:/sbin:/usr/bin:/usr/sbin\nexport PATH\n/usr/bin/sony_homebrew_start.sh \"$@\"\nRC=$?\ncase \"$RC\" in\n    11)\n        exec /usr/bin/sony_platform_resume.sh disc\n        ;;\n    *)\n        exec /usr/bin/sony_platform_resume.sh home\n        ;;\nesac\n"u8;

    public static ReadOnlySpan<byte> ResumeScript => "#!/bin/sh\n# Returns the browser menu to the stock player shell.\n# Developer: Lockness01\nPATH=/bin:/sbin:/usr/bin:/usr/sbin\nexport PATH\nMODE=\"${1:-browser}\"\nexport OPERA_FB_DEVICE=\"/dev/fb0\"\nexport OPERA_FB_FORMAT=\"ARGB32\"\nexport OPERA_HOME=\"/tmp/browser/opera_home\"\nexport OPERA_DIR=\"/usr/browser/opera_dir\"\nexport OPERA_FB_DOUBLEBUFFER=\"YES\"\nexport OPERA_SHOW_MOUSEPOINTER=\"NO\"\nexport OPERA_SHOW_NAVIGATIONWINDOW=\"YES\"\nexport OPERA_SHOW_MANAGERWINDOW=\"NO\"\nexport OPERA_SHOW_STATUSWINDOW=\"YES\"\nexport LD_LIBRARY_PATH=\"/usr/local/lib\"\nexport UVA_DRM_LIB_DIR=\"/usr/lib\"\nsync\nexec /tmp/browserstub 0\n"u8;


    public IReadOnlyList<string> ReplacedPaths()
    {
        var paths = new List<string>();
        if (ReplaceNetflix)
            paths.Add(NetflixPath);
        if (ReplaceVudu)
            paths.Add(VuduPath);
        if (InstallStartup)
            paths.Add(BrowserPath);
        if (AdvancePlayerSlot)
            paths.Add("usr/local/bin/bdpprog");
        return paths;
    }

    public void Apply(SquashNode root, string? stagedDirectory = null)
    {
        if (InstallStartup)
            InstallReleaseIdentity(root);
        if (ReplaceNetflix)
            Replace(root, NetflixPath, WithNewline(NetflixStub));
        if (ReplaceVudu)
            Replace(root, VuduPath, WithNewline(VuduStub));
        if (InstallStartup)
        {
            Replace(root, BrowserPath, WithNewline(BrowserEntry));
            AddFile(root, ResumePath, WithNewline(ResumeScript), 0x1ed, 0, 0);
        }

        if (LinkStockGraphics)
            LinkStockModules(root);

        if (AdvancePlayerSlot)
            AdvanceSlot(root, PlayerRevision);
    }

    private static void AdvanceSlot(SquashNode root, string revision)
    {
        var (parent, node) = Parent(root, "usr/local/bin/bdpprog");
        var data = node.Data.ToArray();
        var slot = PlayerVersionSlot;
        if (data.Length < slot + 5)
            throw new InvalidDataException("The player program is shorter than the version slot.");
        var before = data.AsSpan(slot - 4, 4);
        var version = data.AsSpan(slot, 4);
        if (!before.SequenceEqual("M06\0"u8) || !version.SequenceEqual(Encoding.ASCII.GetBytes(StockPlayerSlot)) || data[slot + 4] != 0)
            throw new InvalidDataException("The player program version slot is not the single 0181 field.");
        if (Count(data, "0181"u8) != 1 || Count(data, "0236"u8) != 2)
            throw new InvalidDataException("The player program revision counts are not the stock counts.");
        foreach (var hit in new[] { 25_103_406, 25_106_106 })
        {
            if (!data.AsSpan(hit, 4).SequenceEqual("0236"u8) || data.AsSpan(hit - 2, 2).SequenceEqual("\0M"u8))
                throw new InvalidDataException("A pre-existing 0236 sequence is not the incidental digit run.");
        }

        Encoding.ASCII.GetBytes(revision).CopyTo(data, slot);
        if (!data.AsSpan(slot - 4, 9).SequenceEqual(Encoding.ASCII.GetBytes("M06\0" + revision + "\0")))
            throw new InvalidDataException("The player program version slot was not written.");
        if (revision == PackagePlayerSlot)
        {
            if (Count(data, "0181"u8) != 0 || Count(data, "0236"u8) != 3)
                throw new InvalidDataException("The player program revision counts do not match after the slot edit.");
        }
        else if (revision == HardwarePlayerSlot)
        {
            if (!data.AsSpan(25_103_826, 4).SequenceEqual("0239"u8) || data.AsSpan(25_103_824, 2).SequenceEqual("\0M"u8))
                throw new InvalidDataException("A pre-existing 0239 sequence is not the incidental digit run.");
            if (Count(data, "0181"u8) != 0 || Count(data, "0236"u8) != 2 || Count(data, "0237"u8) != 0 || Count(data, "0238"u8) != 2 || Count(data, "0239"u8) != 2)
                throw new InvalidDataException("The player program revision counts do not match after the slot edit.");
        }
        else if (revision == ValidatedV240PlayerSlot)
        {
            if (!data.AsSpan(25_103_551, 4).SequenceEqual("0240"u8) || data.AsSpan(25_103_549, 2).SequenceEqual("\0M"u8))
                throw new InvalidDataException("A pre-existing 0240 sequence is not the incidental digit run.");
            if (Count(data, "0181"u8) != 0 || Count(data, "0236"u8) != 2 || Count(data, "0237"u8) != 0 || Count(data, "0238"u8) != 2 || Count(data, "0239"u8) != 1 || Count(data, "0240"u8) != 2)
                throw new InvalidDataException("The player program revision counts do not match after the slot edit.");
        }
        else if (revision == ProductionPlayerSlot)
        {
            if (Count(data, "0181"u8) != 0 || Count(data, "0236"u8) != 2 || Count(data, "0237"u8) != 0 || Count(data, "0238"u8) != 2 || Count(data, "0239"u8) != 1 || Count(data, "0240"u8) != 1 || Count(data, "0241"u8) != 1)
                throw new InvalidDataException("The player program revision counts do not match after the slot edit.");
        }
        else if (revision == DiagnosticPlayerSlot)
        {
            foreach (var hit in new[] { 25_105_104, 25_107_804 })
            {
                if (!data.AsSpan(hit, 4).SequenceEqual("0238"u8) || data.AsSpan(hit - 2, 2).SequenceEqual("\0M"u8))
                    throw new InvalidDataException("A pre-existing 0238 sequence is not the incidental digit run.");
            }

            if (Count(data, "0181"u8) != 0 || Count(data, "0236"u8) != 2 || Count(data, "0237"u8) != 0 || Count(data, "0238"u8) != 3)
                throw new InvalidDataException("The player program revision counts do not match after the slot edit.");
        }
        else
        {
            throw new InvalidDataException("The player revision is not supported.");
        }

        if (IndexOf(data, "M19.R.0181"u8) >= 0 || IndexOf(data, "M19.R.0236"u8) >= 0 || IndexOf(data, "M19.R.0237"u8) >= 0 || IndexOf(data, "M19.R.0238"u8) >= 0 || IndexOf(data, "M19.R.0239"u8) >= 0 || IndexOf(data, "M19.R.0240"u8) >= 0 || IndexOf(data, "M19.R.0241"u8) >= 0)
            throw new InvalidDataException("The player program gained a full version string.");
        parent.Children.Remove(node);
        parent.Children.Add(new SquashNode
        {
            Name = node.Name,
            Kind = SquashKind.File,
            Permissions = node.Permissions,
            UserId = node.UserId,
            GroupId = node.GroupId,
            Modified = node.Modified,
            Data = data,
        });
    }


    private static int Count(byte[] data, ReadOnlySpan<byte> needle)
    {
        var count = 0;
        var start = 0;
        while (true)
        {
            var found = data.AsSpan(start).IndexOf(needle);
            if (found < 0)
                return count;
            count++;
            start += found + 1;
        }
    }

    private static int IndexOf(byte[] data, ReadOnlySpan<byte> needle) => data.AsSpan().IndexOf(needle);

    private static byte[] WithNewline(ReadOnlySpan<byte> script)
    {
        var bytes = script.ToArray();
        if (bytes.Length > 0 && bytes[^1] == (byte)'\n')
            return bytes;
        var copy = new byte[bytes.Length + 1];
        bytes.CopyTo(copy, 0);
        copy[^1] = (byte)'\n';
        return copy;
    }

    private static void Replace(SquashNode root, string path, byte[] data)
    {
        var (parent, node) = Parent(root, path);
        parent.Children.Remove(node);
        parent.Children.Add(new SquashNode
        {
            Name = node.Name,
            Kind = SquashKind.File,
            Permissions = node.Permissions,
            UserId = node.UserId,
            GroupId = node.GroupId,
            Modified = node.Modified,
            Data = data,
        });
    }

    private static void AddFile(SquashNode root, string path, byte[] data, ushort permissions, uint user, uint group)
    {
        var parent = EnsureDirectory(root, path);
        var name = path.Split('/', StringSplitOptions.RemoveEmptyEntries)[^1];
        var existing = parent.Children.FirstOrDefault(child => child.Name == name);
        if (existing is not null)
        {
            if (existing.Kind == SquashKind.File && existing.Data.AsSpan().SequenceEqual(data))
                return;
            throw new InvalidDataException(path + " is already in the image with different contents.");
        }

        parent.Children.Add(new SquashNode
        {
            Name = name,
            Kind = SquashKind.File,
            Permissions = permissions,
            UserId = user,
            GroupId = group,
            Data = data,
        });
    }

    public static void InstallReleaseIdentity(SquashNode root)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(BuilderIdentity.RuntimeIdentityScript());
        Replace(root, BuilderIdentity.IdentityInstallPath, bytes);
    }

    public static void LinkStockModules(SquashNode root)
    {
        LinkIfAbsent(root, LinkedMtkPath, "/" + StockMtkPath);
        LinkIfAbsent(root, LinkedMt85Path, "/" + StockMt85Path);
        LinkIfAbsent(root, LinkedKeyboardPath, "/" + StockKeyboardPath);
    }

    private static void LinkIfAbsent(SquashNode root, string path, string target)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        foreach (var part in parts)
        {
            var next = current.Children.FirstOrDefault(child => child.Name == part);
            if (next is null)
            {
                AddLink(root, path, target);
                return;
            }

            current = next;
        }
    }

    private static void AddLink(SquashNode root, string path, string target)
    {
        var parent = EnsureDirectory(root, path);
        var name = path.Split('/', StringSplitOptions.RemoveEmptyEntries)[^1];
        parent.Children.Add(new SquashNode
        {
            Name = name,
            Kind = SquashKind.Symlink,
            Permissions = 0x1ff,
            UserId = 0,
            GroupId = 0,
            Target = target,
        });
    }

    private static SquashNode EnsureDirectory(SquashNode root, string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var directory = current.Children.FirstOrDefault(child => child.Name == parts[i] && child.Kind == SquashKind.Directory);
            if (directory is null)
            {
                directory = new SquashNode
                {
                    Name = parts[i],
                    Kind = SquashKind.Directory,
                    Permissions = 0x1ed,
                    UserId = 0,
                    GroupId = 0,
                };
                current.Children.Add(directory);
            }

            current = directory;
        }

        return current;
    }

    private static (SquashNode Parent, SquashNode Node) Parent(SquashNode root, string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            current = current.Children.FirstOrDefault(child => child.Name == parts[i] && child.Kind == SquashKind.Directory)
                ?? throw new InvalidOperationException(path + " is not in the stock filesystem.");
        }

        var node = current.Children.FirstOrDefault(child => child.Name == parts[^1] && child.Kind == SquashKind.File)
            ?? throw new InvalidOperationException(path + " is not a stock file.");
        return (current, node);
    }
}
