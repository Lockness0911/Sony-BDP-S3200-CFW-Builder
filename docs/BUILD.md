# Build instructions

The production executable is the Windows file named in `CHECKSUMS.txt` and attached to the [GitHub Release](https://github.com/Lockness0911/Sony-BDP-S3200-CFW-Builder/releases).

The source tree under `source/` can rebuild that application. The result is a new executable and will not replace the checksummed file unless you choose to do that later.

## Requirements for a rebuild

- Windows x64
- .NET SDK 8.0.400 or a later 8.0 feature release. `source/global.json` selects that band.
- The files already in `source/local_toolchain/runtime` and `source/local_toolchain/lockness01`

No firmware image and no key file are required to compile. They are required only when you run a build that produces a package.

## Compile

From `source/`:

```
dotnet build CfwBuilder.sln -c Release
```

## Publish a self-contained executable

From `source/`:

```
dotnet publish src/CfwBuilder.App/CfwBuilder.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false
```

The Release project file sets that output directory, the executable name `Lockness01-CFW-Builder`, single-file publishing, native-library inclusion, single-file compression, and trimming off. The command above supplies the runtime identifier and self-contained mode. The project writes `publish/Release/Lockness01-CFW-Builder.exe`. A Release publish does not add a debug path.

The project embeds Python, OpenSSL, and the packaging scripts. The publish folder does not need a `runtime` directory beside the executable.

## What the source contains

- `src/CfwBuilder.Core` — pipeline, catalogue, filesystem writer, and embedded corresponding source
- `src/CfwBuilder.App` — Windows window and command-line entry
- `local_toolchain/lockness01` — the five Lockness01 packaging scripts
- `local_toolchain/runtime` — Python 3.13.17 and OpenSSL 3.5.10, with their licence files

DirectFB modifications are under `src/CfwBuilder.Core/Resources/Distribution/DirectFB`. The DirectFB 1.2.7, linux-fusion 8.2.0, and SaWMan 1.4.0 trees, the public build script, and the library map are under `corresponding-source/graphics`. The DOOM port corresponding source is under `src/CfwBuilder.Core/Resources/Distribution/DOOM`. Original Lockness01 program sources are under `src/CfwBuilder.Core/Resources/Distribution/Original`.

The automated tests are not in this tree because they name local firmware paths. A helper script and a local JSON file that named those paths were also left out.

The MediaTek headers `mt85xx_fb.h`, `mtk_dfb_cfg.h`, and `x_typedef.h` are not in the tree. [EXCLUSIONS.txt](../source/corresponding-source/graphics/EXCLUSIONS.txt) lists the omitted MediaTek system and graphics-driver files. The corrected public core does not require them. [BUILD.txt](../source/corresponding-source/graphics/BUILD.txt) is the public graphics build. It uses an external arm-linux-gnueabi soft-float compiler and a glibc 2.12.2 sysroot that you supply.
