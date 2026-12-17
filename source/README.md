# Corresponding source

This directory is the source for Lockness01 CFW Builder 1.0.0 as finalised on 17 December 2026, including the third-party runtimes that the production executable embeds.

`src/CfwBuilder.Core` holds the build pipeline and the corresponding source for the components embedded in the executable.

`src/CfwBuilder.App` holds the Windows interface.

`local_toolchain/lockness01` holds the five Lockness01 packaging scripts. They read a key only from a file passed with `--key-file`. No key file is stored here.

`local_toolchain/runtime` holds Python 3.13.17 and OpenSSL 3.5.10. Their `LICENSE.txt` files travel with those directories. `DEPENDENCIES.txt` records the upstream packages.

Build instructions are in `../docs/BUILD.md`.

## Omitted from this copy

The automated tests, because their source names local firmware paths.

`developer.local.json`, because it names local private firmware paths.

`DirectFB/public_core/write_sources.py`, because it names a local path. The DirectFB sources it was used to collect are present.

The historical private DirectFB build script, because it names private paths and MediaTek headers. The public graphics build is `corresponding-source/graphics/build_public.sh`.

No firmware image, no `keys.ukf`, and no private graphics library is in this directory.
