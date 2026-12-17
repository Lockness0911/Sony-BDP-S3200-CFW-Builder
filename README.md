# Lockness01 CFW Builder

Lockness01 CFW Builder is a Windows program that prepares custom firmware for the Sony BDP-S3200. It is an unofficial project by Lockness01. The Sony name identifies the supported player only. Lockness01 is not affiliated with Sony.

This release is Windows Builder 1.0.0. It writes CFW V10 firmware M19.R.0241, with Homebrew 0.4.30, build HB070, and runtime V10_HB070. You install the finished package yourself.

> **Important:** This is unofficial custom firmware intended exclusively for the Sony BDP-S3200. Installing custom firmware carries risks, including rendering the device unusable. Verify your player model before proceeding and do not interrupt power during a firmware update.

## Features

- Checks Sony's official `UPDATE_M19R0181.zip` and rejects the factory `UPDATE_M19R0116.ZIP`.
- Writes a verified `UPDATE_M19R0241.zip`.
- Homebrew Launcher, opened from the player's Internet Browser entry.
- Native DOOM, with the unmodified Doom 1.9 shareware `doom1.wad`.
- USB save storage for DOOM when a writable USB stick is present.
- DirectFB stability improvements in the public core, including the resource-lifetime correction. Session paths link to the stock MediaTek modules and the stock keyboard driver already in the firmware you supply.
- One release identity file, `/usr/bin/hb_runtime_identity.sh`, read by Homebrew, Settings, DOOM, the supervisor, resource stress, and shutdown diagnostics. If that file is missing or incomplete, those programs show `unavailable` and continue.
- One self-contained Windows executable. Python, OpenSSL, and the .NET runtime are included.
- Export of the embedded source and licence texts.

## Download

**[Download Lockness01 CFW Builder](https://github.com/Lockness0911/Sony-BDP-S3200-CFW-Builder/releases)**

The Windows x64 file is `Lockness01-CFW-Builder.exe`. Compare it with [CHECKSUMS.txt](CHECKSUMS.txt) before you run it. The same checksum file is attached to the release.

## System requirements

- 64-bit Windows 10 or Windows 11.
- No separate .NET, Python, or OpenSSL installation is required to run the executable.

Rebuilding the executable from [source/](source/) requires the .NET SDK 8.0.400 or a later 8.0 release. [docs/BUILD.md](docs/BUILD.md) has that procedure. File sizes and placement rules are in [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md).

## Required firmware and external key files

You supply two files. Neither is in this repository or in the executable.

1. Sony's official update `UPDATE_M19R0181.zip`, from [Sony's download page](https://www.sony.com/electronics/support/downloads/00015894). The file is 94,486,373 bytes, SHA-256 `e75da8856ac8d1b87c1469000cf5a53c44e588f0c48eb111722c7c5b910cb796`.
2. A compatible firmware key file, `keys.ukf`, described below.

## External firmware key

A compatible firmware key file (keys.ukf) is required and must be supplied separately by the user. The Builder does not include or download this file.

`keys.ukf` is an external file. It is the key file used by [unixtract](https://github.com/theubusu/unixtract), the firmware extractor published by theubusu. Lockness01 acknowledges theubusu as the author of that project. unixtract is separate software under the GNU General Public Licence version 3, and this Builder does not include it.

Supply your own copy and select it with Browse on Firmware key. Keep that copy outside the application folder, the working folder, the output folder, and any directory named `unixtract`. The Builder reads it while decrypting the official firmware and does not copy it into the output package.

## Getting started

1. Download `Lockness01-CFW-Builder.exe` and check it against [CHECKSUMS.txt](CHECKSUMS.txt).
2. Start the program.
3. Select `UPDATE_M19R0181.zip`, a working folder, an output folder, and your `keys.ukf` file.
4. Press Build firmware.
5. When the status line says the M19.R.0241 package was written and verified, open the output folder. The package is `UPDATE_M19R0241.zip`.

The Builder creates the firmware update package; installation is performed manually by the user. [docs/INSTALLATION.md](docs/INSTALLATION.md) covers the window, the command line, and installing the package on the player. [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) explains the messages shown when a build stops.

## Launching Homebrew

After the package is installed, use the Sony remote.

1. From the original Sony interface, open **Internet Browser**. That menu entry starts Homebrew. No USB stick and no activation file are required.
2. On the Homebrew menu, press Up or Down to move and Enter, Select, or OK to open the highlighted item. Return or Back leaves a submenu.
3. **DISC PLAYER** leaves Homebrew for Blu-ray playback.
4. **GAMES** starts native DOOM. The in-game buttons are in [DOOM — Remote Control Guide](#doom--remote-control-guide).
5. **FILE MANAGER** browses a writable USB stick. If no writable stick is present, the screen says so and Enter, Select, or OK tries again.
6. **SETTINGS** shows the player model, firmware, Homebrew version, CFW label, display size, and whether USB storage is connected.
7. **UTILITIES** opens Remote Controller Test and Diagnostics. Diagnostics contains Shutdown Checks, Startup Checks, and Resource Stress for 10, 25, or 50 cycles. The screen can go dark during a diagnostic. Shutdown Checks and Startup Checks were not part of the hardware run. The 50-cycle stress test was.
8. **SONY HOME** leaves Homebrew and returns to the original Sony interface.

DOOM saves and session logs stay available after the player session ends when a USB stick is mounted by the player at `/mnt/sd*` and Homebrew can write to it. The stick then receives:

- `SONY_HOMEBREW/Saves/DOOM` for the six DOOM save slots.
- `SONY_HOMEBREW/Logs` for the session and diagnostic logs.

Without that writable stick, DOOM can still save inside the current session, and the session log stays in memory until the session ends.

The V241 Internet Browser entry does not look for a USB file named `SONY_HOMEBREW.DISABLE`. Choosing Internet Browser starts Homebrew. **SONY HOME** is the tested way back to the original Sony interface. That disable-file path was not part of the hardware run.

## Hardware validation

M19.R.0241 has been installed and used on a Sony BDP-S3200. The hardware run included the Homebrew Launcher, remote navigation, DirectFB graphics, DOOM gameplay, USB save import and export, a 50-cycle DirectFB stress test, and the return to the Sony interface. The final Builder reproduces that package byte for byte.

The full results, the counts from that run, and the checks that were not performed are in [docs/HARDWARE.md](docs/HARDWARE.md).

## DOOM — Remote Control Guide

From the Homebrew Launcher, choose **GAMES**. The full player guide is [docs/DOOM.md](docs/DOOM.md).

These are the DirectFB symbols the DOOM port handles. The cursor, colour, transport, and exit buttons are the remote controls. Control, Shift, and Space use the same actions when an input device sends those symbols. Buttons that are not listed here are not mapped.

| Remote button | In-game action |
| --- | --- |
| Up | Walk forward. In a menu, move up. On the automap, pan north. |
| Down | Walk backward. In a menu, move down. On the automap, pan south. |
| Left | Turn left. In a menu, move left. On the automap, pan west. |
| Right | Turn right. In a menu, move right. On the automap, pan east. |
| Enter, Select, OK | Confirm the highlighted menu item. |
| Escape, Back, Menu | Open the menu, leave the current menu, or abort a confirmation. |
| Red | Fire. |
| Green | Use the door or switch in front of you. |
| Yellow | Run while held. |
| Rewind | Strafe left. |
| Fast forward | Strafe right. |
| Previous | Previous weapon. |
| Next | Next weapon. |
| Play, Pause | Pause. |
| Info | Show or hide the automap. |
| Exit, Stop | Quit DOOM and return to the Homebrew Launcher. |
| Control | Fire. |
| Shift | Run while held. |
| Space | Use the door or switch in front of you. |

Number keys and the function keys used by the original DOOM menu shortcuts are not assigned to remote buttons. Save and load are menu entries, described in [docs/DOOM.md](docs/DOOM.md).

## Source code

[source/](source/) is the source for this executable. [docs/BUILD.md](docs/BUILD.md) explains how to compile it.

The release attaches `corresponding-source-gpl-lgpl-v1.0.0.zip`. That archive contains the DOOM GPL corresponding source, including the release-identity reader used by the port, the DirectFB, linux-fusion, and SaWMan sources for the distributed graphics libraries, the public DirectFB modifications, and the GPL-2.0 and LGPL-2.1 licence texts.

The graphics trees are DirectFB 1.2.7, linux-fusion 8.2.0, and SaWMan 1.4.0, taken from the archives Sony publishes for this player family. [PROVENANCE.txt](source/corresponding-source/graphics/PROVENANCE.txt) records the archive checksums and the upstream licences. [LIBRARIES.txt](source/corresponding-source/graphics/LIBRARIES.txt) maps each distributed library to that source. The public build is [BUILD.txt](source/corresponding-source/graphics/BUILD.txt) and `build_public.sh`.

The MediaTek headers `mt85xx_fb.h`, `mtk_dfb_cfg.h`, and `x_typedef.h`, and the MediaTek system and graphics-driver sources, are omitted. The public core does not include those headers. The Builder does not distribute a rebuilt keyboard module. The session path links to the stock driver in the firmware you supply. [EXCLUSIONS.txt](source/corresponding-source/graphics/EXCLUSIONS.txt) lists every omitted file.

## Licences and third-party acknowledgements

[LICENCE](LICENCE) and [LICENCES/LSL-1.0.txt](LICENCES/LSL-1.0.txt) are the Lockness01 Software Licence v1.0. It covers the Windows CFW Builder, Homebrew 0.4.30, HB070, subsequent versions of the original Lockness01 software released under this licence, and the five packaging scripts named in the licence. It does not apply to GPL, LGPL, shareware, Sony firmware, MediaTek material, or key material.

Third-party licence texts are in [LICENCES/](LICENCES/). [LICENCES/THIRD-PARTY-NOTICES.md](LICENCES/THIRD-PARTY-NOTICES.md) names which text applies to which part.

## Developer credits

- Lockness01 — Lockness01 CFW Builder, the launcher, the supervisor, the diagnostics, and the five packaging scripts.
- theubusu — [unixtract](https://github.com/theubusu/unixtract), the separate firmware extractor whose external key file this Builder can read.
- DirectFB and linux-fusion — Convergence GmbH, under the licence texts included here.
- SaWMan — the authors named in its included licence.
- DOOM — id Software, with the shareware terms for `doom1.wad`.
- Python Software Foundation, the OpenSSL project, the FireDaemon OpenSSL Windows build, and the Microsoft .NET runtime — the third-party components named in [LICENCES/THIRD-PARTY-NOTICES.md](LICENCES/THIRD-PARTY-NOTICES.md).
