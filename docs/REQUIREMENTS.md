# Required files and external dependencies

## Required from you

| Item | Where it comes from | Included in the Builder |
| --- | --- | --- |
| Official firmware `UPDATE_M19R0181.zip` | Sony download page https://www.sony.com/electronics/support/downloads/00015894 | No |
| Firmware key file (`keys.ukf`) | Supplied separately by the user | No |

The official file must be exactly `UPDATE_M19R0181.zip`, 94,486,373 bytes, SHA-256 `e75da8856ac8d1b87c1469000cf5a53c44e588f0c48eb111722c7c5b910cb796`.

The external key file is explained in the [README](../README.md#external-firmware-key), including the acknowledgement of unixtract by theubusu.

The file is a text resource that contains an MSB19-23 entry. The Builder reads it to decrypt the official firmware you supplied. It does not copy the key into the output package. Place the file outside the application directory, the working directory, the output directory, and any directory named `unixtract`.

`UPDATE_M19R0116.ZIP` is the factory update and is rejected.

## Included in the executable

These are extracted on first use. Their licence files are kept with them.

| Component | Identity | Licence |
| --- | --- | --- |
| .NET 8 Windows Desktop runtime | Self-contained in `Lockness01-CFW-Builder.exe` | MIT Licence. See LICENCES/MIT-dotnet.txt |
| Python | 3.13.17 embeddable package | Python Software Foundation Licence |
| OpenSSL | 3.5.10 x64 Windows build from FireDaemon | Apache Licence 2.0 |
| Packaging scripts | Five Lockness01 scripts, including the script that accepts `--key-file` | Lockness01 Software Licence v1.0 |

Python package SHA-256 `9e35319bffedab8b36ad44d8f377cb4f1733bcec257a0b6d04d94f01486ddb38` from https://www.python.org/ftp/python/3.13.17/python-3.13.17-embed-amd64.zip

OpenSSL zip SHA-256 `4526dede16e734b270873920ff5c49b3902bdc00c63dd8fb140e76d225553c98` from the FireDaemon OpenSSL 3.5.10 LTS x64 Windows build.

## Included components

The executable also contains the player components and their corresponding source: the Lockness01 launcher, supervisor, and two diagnostics; the DOOM port and `doom1.wad`; and the public DirectFB core with its soft-float companion libraries. Stock MediaTek modules are not bundled. A build links the session paths to the modules already present in the official firmware you supply.

The MediaTek headers `mt85xx_fb.h` and `mtk_dfb_cfg.h`, and any firmware key file, are not included. The public DirectFB core is the binary in the hardware-tested M19.R.0241 package.

## Not required

A separate Python installation, an OpenSSL installation, the .NET SDK, and WSL are not required to run `Lockness01-CFW-Builder.exe`. The .NET 8 SDK is required only if you rebuild the executable from [source/](../source/).
