# Lockness01 CFW Builder 1.0.0

Lockness01 CFW Builder prepares custom firmware for the Sony BDP-S3200. This is the first public release of the Windows Builder.

It is an unofficial project by Lockness01. The Sony name identifies the supported player only. Lockness01 is not affiliated with Sony.

> **Important:** This is unofficial custom firmware intended exclusively for the Sony BDP-S3200. Installing custom firmware carries risks, including rendering the device unusable. Verify your player model before proceeding and do not interrupt power during a firmware update.

## This release

- Windows Builder 1.0.0
- CFW V10
- Firmware M19.R.0241
- Homebrew 0.4.30
- Build HB070
- Runtime V10_HB070

## Features

- Homebrew Launcher, opened from the player's Internet Browser entry.
- Native DOOM, with the unmodified Doom 1.9 shareware `doom1.wad`, and USB save import and export.
- DirectFB stability improvements, including the resource-lifetime correction. Session paths use the stock MediaTek modules and the stock keyboard driver in the firmware you supply.
- One release identity file inside the firmware, read by Homebrew, Settings, DOOM, the supervisor, and the diagnostics.
- Embedded source and licence export from the Builder.
- One self-contained Windows executable. Python, OpenSSL, and the .NET runtime are included.

## Getting started

1. Download `Lockness01-CFW-Builder.exe` and compare it with `CHECKSUMS.txt`.
2. Supply Sony's official `UPDATE_M19R0181.zip` from https://www.sony.com/electronics/support/downloads/00015894. The file is 94,486,373 bytes, SHA-256 `e75da8856ac8d1b87c1469000cf5a53c44e588f0c48eb111722c7c5b910cb796`.
3. Supply your own `keys.ukf` file. A compatible firmware key file (keys.ukf) is required and must be supplied separately by the user. The Builder does not include or download this file.
4. Choose a working folder and an output folder, then press Build firmware.
5. Install `UPDATE_M19R0241.zip` yourself. The Builder creates the firmware update package; installation is performed manually by the user.

The installation guide, build instructions, and DOOM remote-control guide are in the repository documentation.

## Launching Homebrew

After installation, open **Internet Browser** on the original Sony interface. That entry starts Homebrew. No USB stick and no activation file are required.

Use Up and Down to move. Use Enter, Select, or OK to open an item. Use Return or Back to leave a submenu.

- **GAMES** starts native DOOM.
- **FILE MANAGER** browses a writable USB stick.
- **SETTINGS** shows the firmware and Homebrew identity.
- **UTILITIES** opens the remote test and diagnostics.
- **DISC PLAYER** leaves Homebrew for Blu-ray playback.
- **SONY HOME** returns to the original Sony interface.

A writable USB stick mounted by the player keeps DOOM saves in `SONY_HOMEBREW/Saves/DOOM` and logs in `SONY_HOMEBREW/Logs`. The Internet Browser entry does not look for `SONY_HOMEBREW.DISABLE`. That path was not part of the hardware run.

## Downloads

- `Lockness01-CFW-Builder.exe` — the Windows Builder. 92,446,446 bytes. SHA-256 `78fe52f697878c91459d4424e4e2f182cace4333ec4c6c2414bff09853e573b5`.
- `CHECKSUMS.txt` — the checksums for this release.
- `corresponding-source-gpl-lgpl-v1.0.0.zip` — the DOOM, DirectFB, linux-fusion, and SaWMan corresponding source, including the DOOM release-identity reader, the public modifications, the build notes, and the GPL-2.0 and LGPL-2.1 texts. 5,120,177 bytes. SHA-256 `5bbe887d9b2b1b5d367edb3093889406ed19a76532abb4f6a5fee9a70e4cc9a0`.

## Hardware validation

The Builder generates M19.R.0241 custom firmware that has been successfully installed and hardware-tested on the Sony BDP-S3200. Hardware validation included the Homebrew Launcher, remote-control navigation, DirectFB graphics, native DOOM gameplay, USB save functionality and a 50-cycle DirectFB resource stress test.

Confirmed results:

- 50/50 DirectFB stress cycles completed.
- 350/350 DirectFB API operations succeeded.
- Zero Fusion pool warnings.
- DOOM gameplay and USB save import and export succeeded.
- The session returned to Homebrew and to the original Sony interface.
- The final Builder reproduces the hardware-tested firmware byte for byte. Package SHA-256 `837494993da05a5d37b4281050c2abe576ee371170506ac51b83f90d5f67b609`.

These were not part of that hardware run: shutdown diagnostic modes, power-off and standby, DOOM audio, a cold start with no USB stick, disc playback, and `SONY_HOMEBREW.DISABLE`.

## Acknowledgements

- Lockness01 — the Builder, launcher, supervisor, diagnostics, and packaging scripts.
- theubusu — [unixtract](https://github.com/theubusu/unixtract).
- DirectFB and linux-fusion — Convergence GmbH.
- DOOM — id Software.
- Python Software Foundation, the OpenSSL project, FireDaemon, and Microsoft .NET — the bundled runtimes.

See the repository README for the full credits, licence texts, and player documentation.
