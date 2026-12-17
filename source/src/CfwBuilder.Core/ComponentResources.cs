using System.Security.Cryptography;

namespace CfwBuilder;

public sealed record ComponentResourceInfo(
    string FileName,
    string Version,
    string LicenceId,
    string SourceAvailability,
    bool BytesEmbedded);

/// <summary>
/// Embedded component bytes and the licence metadata that travels with them.
/// Only a Permitted catalog entry is loaded, and only after its hash matches.
/// </summary>
public static class ComponentResources
{
    private static readonly IReadOnlyDictionary<string, ComponentResourceInfo> Details =
        new Dictionary<string, ComponentResourceInfo>(StringComparer.OrdinalIgnoreCase)
        {
            ["sony_homebrew"] = new("sony_homebrew", "reads release identity", "LSL-1.0", "Original/launcher", true),
            ["sony_homebrew_session.sh"] = new("sony_homebrew_session.sh", "reads release identity", "LSL-1.0", "Original/supervisor", true),
            ["doom_sony"] = new("doom_sony", "reads release identity", "GPL-2.0-or-later", "DOOM/engine and DOOM/port", true),
            ["doom1.wad"] = new("doom1.wad", "Doom 1.9 shareware", "Id-shareware-1.9", "Licences/DOOM-1.9-SHAREWARE.txt", true),
            ["dfb_resource_stress"] = new("dfb_resource_stress", "reads release identity", "LSL-1.0", "Original/dfb_resource_stress", true),
            ["dfb_shutdown_diag"] = new("dfb_shutdown_diag", "reads release identity", "LSL-1.0", "Original/dfb_shutdown_diag", true),
            ["libdirectfb-1.2.so.0.7.0"] = new("libdirectfb-1.2.so.0.7.0", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB five core files", false),
            ["libdirectfb-public.so"] = new("libdirectfb-public.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB/public_core", true),
            ["libdirect-1.2.so.0.7.0"] = new("libdirect-1.2.so.0.7.0", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libfusion-1.2.so.0.7.0"] = new("libfusion-1.2.so.0.7.0", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libsawman-1.4.so.0.0.0"] = new("libsawman-1.4.so.0.0.0", "SaWMan 1.4.0", "LGPL-2.0-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libdirectfbwm_sawman.so"] = new("libdirectfbwm_sawman.so", "SaWMan 1.4.0", "LGPL-2.0-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libdirectfbwm_default.so"] = new("libdirectfbwm_default.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["libdirectfb_lirc.so"] = new("libdirectfb_lirc.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libdirectfb_ps2mouse.so"] = new("libdirectfb_ps2mouse.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "DirectFB/SOURCE_OFFER.txt", true),
            ["libidirectfbimageprovider_dfiff.so"] = new("libidirectfbimageprovider_dfiff.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["libidirectfbimageprovider_gif.so"] = new("libidirectfbimageprovider_gif.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["libidirectfbimageprovider_jpeg.so"] = new("libidirectfbimageprovider_jpeg.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["libidirectfbimageprovider_png.so"] = new("libidirectfbimageprovider_png.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["libidirectfbimageprovider_jpeg_public.so"] = new("libidirectfbimageprovider_jpeg_public.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "experimental/directfb/providers", false),
            ["libidirectfbimageprovider_png_public.so"] = new("libidirectfbimageprovider_png_public.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "experimental/directfb/providers", false),
            ["libidirectfbvideoprovider_gif.so"] = new("libidirectfbvideoprovider_gif.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware, different ABI", false),
            ["mtk_repack.py"] = new("mtk_repack.py", "Lockness01", "LSL-1.0", "local_toolchain/lockness01", false),
            ["sony_repack.py"] = new("sony_repack.py", "Lockness01", "LSL-1.0", "local_toolchain/lockness01", false),
            ["sony_crypto.py"] = new("sony_crypto.py", "Lockness01", "LSL-1.0", "local_toolchain/lockness01", false),
            ["sony_container.py"] = new("sony_container.py", "Lockness01", "LSL-1.0", "local_toolchain/lockness01", false),
            ["sony_checksum.py"] = new("sony_checksum.py", "Lockness01", "LSL-1.0", "local_toolchain/lockness01", false),
            ["python.exe"] = new("python.exe", "3.13.17", "PSF-2.0", "runtime/python/LICENSE.txt", false),
            ["openssl.exe"] = new("openssl.exe", "3.5.10", "Apache-2.0", "runtime/openssl/LICENSE.txt", false),
            ["libdirectfb_keyboard.so"] = new("libdirectfb_keyboard.so", "DirectFB 1.2.7", "LGPL-2.1-or-later", "Stock firmware symlink", false),
            ["libdirectfb_mtk.so"] = new("libdirectfb_mtk.so", "", "not-redistributable", "Not included", false),
            ["libdirectfb_mt85.so"] = new("libdirectfb_mt85.so", "", "not-redistributable", "Not included", false),
            ["bdpprog"] = new("bdpprog", "", "not-redistributable", "Not included", false),
        };

    public static IReadOnlyList<ComponentResourceInfo> Describe()
    {
        ComponentCatalog.Validate();
        var described = new List<ComponentResourceInfo>();
        foreach (var component in ComponentCatalog.All)
        {
            if (!Details.TryGetValue(component.FileName, out var info))
                throw new InvalidOperationException("No resource description for " + component.FileName);
            var embedded = component.Redistribution == Redistribution.Permitted && component.PlayerPayload;
            if (info.BytesEmbedded != embedded)
                throw new InvalidOperationException("Embedded flag does not match the catalog for " + component.FileName);
            described.Add(info);
        }

        return described;
    }

    public static IReadOnlyList<(CatalogComponent Component, byte[] Bytes)> LoadPermitted()
    {
        var assembly = typeof(ComponentResources).Assembly;
        var resources = assembly.GetManifestResourceNames();
        var permitted = ComponentCatalog.All.Where(item => item.Redistribution == Redistribution.Permitted && item.PlayerPayload).ToList();
        foreach (var name in resources)
        {
            var relative = name.Replace('\\', '/');
            if (!relative.StartsWith("components/", StringComparison.OrdinalIgnoreCase))
                continue;
            var fileName = relative["components/".Length..];
            if (fileName.Contains('/', StringComparison.Ordinal))
                fileName = fileName[(fileName.LastIndexOf('/') + 1)..];
            if (ComponentCatalog.IgnoredFileNames.Contains(fileName, StringComparer.OrdinalIgnoreCase))
                continue;
            if (!permitted.Any(item => string.Equals(item.FileName, fileName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(fileName + " is embedded but is not permitted to ship.");
        }

        var loaded = new List<(CatalogComponent, byte[])>();
        foreach (var component in permitted)
        {
            var resource = resources.FirstOrDefault(name =>
                name.Replace('\\', '/').EndsWith("components/" + component.FileName, StringComparison.OrdinalIgnoreCase));
            if (resource is null)
                throw new InvalidOperationException(component.FileName + " is permitted but has no embedded bytes.");
            using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Missing embedded resource " + resource);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            var bytes = copy.ToArray();
            if (bytes.LongLength != component.Size)
                throw new InvalidOperationException(component.FileName + " embedded size does not match the catalog.");
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(hash, component.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(component.FileName + " embedded bytes do not match the approved component hash.");
            loaded.Add((component, bytes));
        }

        return loaded;
    }
}
