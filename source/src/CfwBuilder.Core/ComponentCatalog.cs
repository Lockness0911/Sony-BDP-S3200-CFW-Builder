namespace CfwBuilder;

public enum Redistribution
{
    Permitted,
    DraftLicence,
    ReproducedNotApproved,
    HeldForSource,
    NotIncluded,
}

public enum LicenceApproval
{
    Approved,
    Draft,
    SourceIncomplete,
    NoGrant,
}

public enum InternalReadiness
{
    Ready,
    NotReady,
}

public enum PublicReleaseApproval
{
    Approved,
    NotApproved,
    Excluded,
}

public sealed record CatalogComponent(
    string FileName,
    string DisplayName,
    long Size,
    string Sha256,
    Redistribution Redistribution,
    LicenceApproval Licence,
    InternalReadiness Internal,
    PublicReleaseApproval PublicRelease,
    string Reason,
    bool PlayerPayload = true)
{
    public string StatusLabel => !PlayerPayload && Redistribution == Redistribution.Permitted
        ? "Bundled"
        : Redistribution switch
    {
        Redistribution.Permitted => "Embedded",
        Redistribution.DraftLicence => "Draft licence",
        Redistribution.ReproducedNotApproved => "Not public",
        Redistribution.HeldForSource => "Source gap",
        Redistribution.NotIncluded => "Not included",
        _ => "Not included",
    };
}

/// <summary>
/// Public component identities for CFW V10, M19.R.0241. A component is embedded only when its own redistribution terms are settled.
/// V235 identities are intentionally absent.
/// </summary>
public static class ComponentCatalog
{
    private const string LgplSource =
        "LGPL. Corresponding source is Sony's archive at https://oss.sony.net/Products/Linux/Video/BDP-S1200.html, offered in DirectFB/SOURCE_OFFER.txt. No project modification is recorded, and a rebuild hash difference is not a compliance failure. The validated binary is included.";

    public static readonly IReadOnlyList<CatalogComponent> All = new CatalogComponent[]
    {
        new(
            "sony_homebrew",
            "Homebrew launcher",
            29_796,
            "98150911bdf3b1be5a569183c403c87e621b0cc50d50564e4d9287acdd1e7e7a",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "Lockness01 approved public distribution on 16 December 2026 under LSL v1.0. This does not publish the Builder."),
        new(
            "sony_homebrew_session.sh",
            "Application supervisor",
            3_936,
            "711d606404c7144feb285f5c079fd5bc58a51d5d36695fdd647d234ea180601f",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "Lockness01 approved public distribution on 16 December 2026 under LSL v1.0. This does not publish the Builder."),
        new(
            "doom_sony",
            "DOOM port",
            384_960,
            "4cbe2e009b5f64a89037a25e4caa0b467aecfc59789f40be2658e7b78533cc0e",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "GPL-2.0-or-later. Lockness01 approved distribution of this binary on 16 December 2026. The corresponding source and the GPL notices are in the Builder."),
        new(
            "doom1.wad",
            "Doom 1.9 shareware IWAD",
            4_196_020,
            "1d7d43be501e67d927e415e0b8f3e29c3bf33075e859721816f652a526cac771",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "Unmodified shareware, with id Software's terms and the 1999 statement that the shareware WAD is freely distributable. LSL does not apply."),
        new(
            "dfb_resource_stress",
            "Resource-stress diagnostic",
            17_520,
            "ce8fc882996094ebca1852b97388db4573866d33b4e329a14878fce9ee28ed2e",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "Lockness01 approved public distribution on 16 December 2026 under LSL v1.0. This does not publish the Builder."),
        new(
            "dfb_shutdown_diag",
            "Shutdown diagnostic",
            13_388,
            "c5b051c38fb211912c26f8d7e115991e4e15332f890b1e3773ff444f2141608f",
            Redistribution.Permitted,
            LicenceApproval.Approved,
            InternalReadiness.Ready,
            PublicReleaseApproval.Approved,
            "Lockness01 approved public distribution on 16 December 2026 under LSL v1.0. This does not publish the Builder."),
        new(
            "libdirectfb-1.2.so.0.7.0",
            "DirectFB core",
            545_008,
            "18ba43d1d8be8b8bcf49c712b811451cb696e73d9ff56922d8b3e2c2438df41b",
            Redistribution.HeldForSource,
            LicenceApproval.SourceIncomplete,
            InternalReadiness.NotReady,
            PublicReleaseApproval.NotApproved,
            "The validated binary stays in the private graphics stack. The public core is libdirectfb-public.so, built without the MediaTek debug headers. A different hash is not a compliance failure."),
        new("libdirectfb-public.so", "DirectFB public core", 531_448, "0b03f1106aba596f6f54fc759f00b9c107cff62bcc76cc806d33a3fdbf8d55e2", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "LGPL-2.1-or-later. The public DirectFB core in the hardware-tested M19.R.0241 package. Its system function table starts with GetSystemInfo, matching the stock MediaTek module. The MediaTek debug headers are not used, and the resource-lifetime fix in layer_region.c is kept. Dynamic exports match the validated core. The stock MediaTek modules and the stock keyboard driver stay in the firmware and are linked from the session paths."),
        new(
            "libdirectfb_mtk.so",
            "MediaTek DirectFB system module",
            0,
            "73a481541be19ef07e4c99d7cfbd264b5e5d5b0739dc3c7115acc993dfccb4fd",
            Redistribution.NotIncluded,
            LicenceApproval.NoGrant,
            InternalReadiness.NotReady,
            PublicReleaseApproval.Excluded,
            "The stock module stays in the user's firmware. ELF flags 0x5000002 leave both float-ABI bits clear, which is the base procedure-call standard. It is ARM v6KZ, registers directfb_mt85sys at system ABI 9, and every DirectFB symbol it imports is exported by the public core. The session path links to the stock file. The session copy is not in the Builder."),
        new(
            "libdirectfb_mt85.so",
            "MediaTek DirectFB graphics module",
            0,
            "b460cef5c475f4116ccca36fc69c1dc8e9ceb670b1611dd5363b9f0fcd70bbd5",
            Redistribution.NotIncluded,
            LicenceApproval.NoGrant,
            InternalReadiness.NotReady,
            PublicReleaseApproval.Excluded,
            "The stock module stays in the user's firmware. ELF flags 0x5000002 leave both float-ABI bits clear, which is the base procedure-call standard. It is ARM v6KZ, registers directfb_mt85gfx at graphics ABI 34, and its RPATH loads the stock system module. The session path links to the stock file. The session copy is not in the Builder."),
        new(
            "bdpprog",
            "Sony player program",
            0,
            "f03de41dea038c36fec63ad67ac9f2f6773c5759220f63db9b9864d5b9b69889",
            Redistribution.NotIncluded,
            LicenceApproval.NoGrant,
            InternalReadiness.NotReady,
            PublicReleaseApproval.Excluded,
            "Taken from the user's official firmware and edited locally. The Builder does not distribute this file."),
        new("libdirect-1.2.so.0.7.0", "DirectFB libdirect", 107_372, "d002af0989e2ee68904e3786eed9e13ad81b56414c8ac7a6c8b2d90d77c6ac41", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libfusion-1.2.so.0.7.0", "DirectFB libfusion", 91_460, "e5aec6ca23f0e6e0c2a50fd286754254f4da94f9762b1cf159268d59c063f212", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libsawman-1.4.so.0.0.0", "SaWMan 1.4.0", 57_552, "5c9e6b160179d84edb2b620e8a86f9e51354d287e2a52d18e001384170d611ef", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libdirectfbwm_sawman.so", "SaWMan window module", 41_512, "4b6ad86cb880e15dcb91f8b988b348bba66bc42c003a0175f1dcc8eaf256a46f", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libdirectfbwm_default.so", "DirectFB default window module", 46_616, "528894ad9205738390d2f176d75116052f87112ef0020854283d207f53aadb5d", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "directfbrc sets wm=sawman. The stock module is ELF flags 0x5000002 and stays in the user's firmware. It is not loaded by the soft-float session, and it is not in the Builder payload."),
        new("libdirectfb_keyboard.so", "Stock DirectFB keyboard driver", 10_208, "89e7e1f6e2a50ca4d862e54b593b7f6f340ef0dc2f675a007d3e51ebee440a64", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The official M19.R.0181 driver stays in the firmware at lib/directfb-1.2-0/inputdrivers/libdirectfb_keyboard.so. The session path is a symlink to that file. The rebuilt 17,652-byte driver is not in the Builder."),
        new("libdirectfb_lirc.so", "Validated LIRC driver", 24_452, "259051747740aade852561e126f8738f2d63f02bdd95dcf645640e5c07d0480e", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libdirectfb_ps2mouse.so", "Validated mouse driver", 17_808, "b0a0f2352f22db52bf843ad91e835bf85eaf7cbcf18ce08a88145950dde0595b", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, LgplSource),
        new("libidirectfbimageprovider_dfiff.so", "Validated DFIFF provider", 13_348, "70bb7bcf360e92d34fc056784d680b2cb6fbbab2a1d8f766a8d0b8d071008b88", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The launcher does not create an image provider. The stock module is ELF flags 0x5000002 and stays in the user's firmware. It is not in the Builder payload."),
        new("libidirectfbimageprovider_gif.so", "Validated GIF provider", 17_956, "cf4e69aea51981f7a850a2807b65ebf50c9ec3d7dade575c752f74f6f06eab1e", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The launcher does not create an image provider. The stock module is ELF flags 0x5000002 and stays in the user's firmware. It is not in the Builder payload."),
        new("libidirectfbimageprovider_jpeg.so", "Validated JPEG provider", 23_172, "898c19396fc233d7d3452e3642485295c32368748643b61a8cd6e50f93ad3ff2", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The launcher does not create an image provider. The stock provider is 10,548 bytes, ELF flags 0x5000002, and stays in the user's firmware. It cannot be loaded by the soft-float session. Neither copy is in the Builder payload."),
        new("libidirectfbimageprovider_png.so", "Validated PNG provider", 23_364, "7e3e8f786be18d9980647e978bb99d904e030d334972c664254d8d985143c2e1", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The launcher does not create an image provider. The stock provider is 12,128 bytes, ELF flags 0x5000002, and stays in the user's firmware. It cannot be loaded by the soft-float session. Neither copy is in the Builder payload."),
        new("libidirectfbimageprovider_jpeg_public.so", "Experimental JPEG provider", 18_876, "deae348eafcdd41da4b0d96fe93623dcce74a95ee1a253730f693c07672b4643", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "Kept under experimental/directfb/providers. The launcher does not create an image provider, so this replacement is not in the Builder payload."),
        new("libidirectfbimageprovider_png_public.so", "Experimental PNG provider", 19_028, "69567e9f6e76bba4235d5277dd5d0e61a123903b2f27810dee162dc06fd818eb", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "Kept under experimental/directfb/providers. The launcher does not create an image provider, so this replacement is not in the Builder payload."),
        new("libidirectfbvideoprovider_gif.so", "Validated GIF video provider", 28_656, "2ad2531008a4d3347f6f07f7e06b9e5662a9c80fef87ea3ed93e45257db1dfb4", Redistribution.NotIncluded, LicenceApproval.Approved, InternalReadiness.NotReady, PublicReleaseApproval.NotApproved, "The launcher does not create a video provider. The stock module is ELF flags 0x5000002 and stays in the user's firmware. It is not in the Builder payload."),
        new("mtk_repack.py", "MediaTek payload script", 7_904, "b79fe0d7e7312abe4c52806a35c2d009e2efab871786dd9727414344a1cb563a", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Covered by LSL v1.0. Original Lockness01 packaging script. It is bundled for the Builder and is not placed on the player.", false),
        new("sony_repack.py", "Sony container script", 2_033, "7b363d68b66b590815518c2eab2f3420c7452889910eafc0df6b2ac730d638d7", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Covered by LSL v1.0. Original Lockness01 packaging script. It is bundled for the Builder and is not placed on the player.", false),
        new("sony_crypto.py", "Sony crypto script", 2_129, "7f3328b92ecf252a80265d7ebe3ecb3fb749fda9ef9864211e5e69f2f3f8c051", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Covered by LSL v1.0. Original Lockness01 packaging script. It reads only the firmware key resource supplied with --key-file. keys.ukf is not included. Decryption uses the bundled OpenSSL AES-128-OFB path.", false),
        new("sony_container.py", "Sony container reader", 2_598, "f00a37ed6449537f0a5a13cce2a8c3499f1471ac010be1a10ba3acb5b4d35d2c", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Covered by LSL v1.0. Original Lockness01 packaging script. It is bundled for the Builder and is not placed on the player.", false),
        new("sony_checksum.py", "Sony checksum script", 1_943, "8642b13b4dd5efe18dc19e2ce46ecfa9e58a0c500fdee7e8b8dd81673f23387d", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Covered by LSL v1.0. Original Lockness01 packaging script. It is bundled for the Builder and is not placed on the player.", false),
        new("python.exe", "Python 3.13.17", 105_696, "7c2fc2b303a4ee3cc14cc17b47bc6e8bca98c78792edd123b846a560da44b203", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "PSF licence, kept at runtime/python/LICENSE.txt. Bundled with the Builder and not placed on the player.", false),
        new("openssl.exe", "OpenSSL 3.5.10", 830_648, "a7a1a12832e746cd533e83e7391e73b56372bf04058622ad61606dd6b0100c9b", Redistribution.Permitted, LicenceApproval.Approved, InternalReadiness.Ready, PublicReleaseApproval.Approved, "Apache Licence 2.0, kept at runtime/openssl/LICENSE.txt. Bundled with the Builder and not placed on the player.", false),
    };

    public static readonly IReadOnlyList<string> ForbiddenFileNames = new[]
    {
        "MSB19-FW.BIN",
        "MSB19-FW.ID",
        "MSB19-FW_MB.BIN",
        "MSB19-FW_MB.ID",
        "keys.ukf",
    };

    public static readonly IReadOnlyList<string> IgnoredFileNames = new[]
    {
        "README.txt",
        "SHA256SUMS.txt",
    };

    public static void Validate()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in All)
        {
            if (string.IsNullOrWhiteSpace(component.FileName))
                throw new InvalidOperationException("A catalog entry has no file name.");
            if (!names.Add(component.FileName))
                throw new InvalidOperationException("Duplicate catalog file name: " + component.FileName);
            if (component.Sha256.Length != 0 && component.Sha256.Length != 64)
                throw new InvalidOperationException("Catalog hash must be empty or 64 hex characters: " + component.FileName);
            if (component.Sha256.Length == 64 && component.Sha256.Any(c => !Uri.IsHexDigit(c)))
                throw new InvalidOperationException("Catalog hash is not hex: " + component.FileName);
            if (component.Redistribution == Redistribution.Permitted && component.Sha256.Length != 64)
                throw new InvalidOperationException("A permitted component needs a hash: " + component.FileName);
            if (component.Redistribution == Redistribution.Permitted && component.Size <= 0)
                throw new InvalidOperationException("A permitted component needs a size: " + component.FileName);
            if (component.PublicRelease == PublicReleaseApproval.Approved)
            {
                if (component.Licence != LicenceApproval.Approved || component.Internal != InternalReadiness.Ready || component.Redistribution != Redistribution.Permitted)
                    throw new InvalidOperationException("Public release approval requires an approved licence and internal readiness: " + component.FileName);
            }
            else if (component.Redistribution == Redistribution.Permitted)
            {
                throw new InvalidOperationException("A permitted component needs public release approval: " + component.FileName);
            }

            if (component.Licence == LicenceApproval.NoGrant && component.PublicRelease != PublicReleaseApproval.Excluded)
                throw new InvalidOperationException("A component with no grant stays excluded: " + component.FileName);
            if (component.Internal == InternalReadiness.Ready && component.PublicRelease == PublicReleaseApproval.Approved && component.Licence == LicenceApproval.Draft)
                throw new InvalidOperationException("A draft licence cannot approve a public release: " + component.FileName);
        }
    }
}
