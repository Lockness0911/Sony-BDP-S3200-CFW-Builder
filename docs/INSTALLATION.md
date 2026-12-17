# Installation and usage

> **Important:** This is unofficial custom firmware intended exclusively for the Sony BDP-S3200. Installing custom firmware carries risks, including rendering the device unusable. Verify your player model before proceeding and do not interrupt power during a firmware update.

## Install

1. Use 64-bit Windows 10 or Windows 11.
2. Download `Lockness01-CFW-Builder.exe` from the [releases page](https://github.com/Lockness0911/Sony-BDP-S3200-CFW-Builder/releases). It does not need files beside it. [CHECKSUMS.txt](../CHECKSUMS.txt) identifies that file.
3. Confirm the copy with the checksum in that file.

The first build extracts the bundled Python, OpenSSL, packaging scripts, and their licence files under:

`%LOCALAPPDATA%\Lockness01\CfwBuilder\1.0.0\bundled`

That cache is created by the executable. You do not install those tools yourself.

## Files to choose before building

Official firmware. In the window, use Browse on Official firmware and select Sony's `UPDATE_M19R0181.zip`. The download page is:

https://www.sony.com/electronics/support/downloads/00015894

The expected file is 94,486,373 bytes. SHA-256 `e75da8856ac8d1b87c1469000cf5a53c44e588f0c48eb111722c7c5b910cb796`. The factory file `UPDATE_M19R0116.ZIP` is rejected.

Firmware key. Use the external `keys.ukf` file described in the [README](../README.md#external-firmware-key). Select it with Browse on Firmware key. Keep it outside the application folder, the working folder, the output folder, and any directory named `unixtract`.

Working folder and output folder. The window fills these with folders under `%LOCALAPPDATA%\Lockness01\CfwBuilder\1.0.0`. You can choose other folders. The Builder refuses a folder inside the application directory or a project tree it recognises.

## Build

1. Start `Lockness01-CFW-Builder.exe`.
2. Check the four paths.
3. Press Build firmware.
4. Wait until the status line says the M19.R.0241 production package was written and verified.
5. Open the output folder. The package is `UPDATE_M19R0241.zip` inside the run directory.

The Builder creates the firmware update package; installation is performed manually by the user. Copy `UPDATE_M19R0241.zip` to the root of a USB stick, insert it in the player, and start the player's firmware update. Do not interrupt power during that update. Player controls for DOOM are in [DOOM.md](DOOM.md). The hardware record is [HARDWARE.md](HARDWARE.md).

## Launching Homebrew

After the update, use the Sony remote.

1. From the original Sony interface, open **Internet Browser**. That entry starts Homebrew. No USB stick and no activation file are required.
2. Press Up or Down to move. Press Enter, Select, or OK to open the highlighted item. Press Return or Back to leave a submenu.
3. **DISC PLAYER** leaves Homebrew for Blu-ray playback.
4. **GAMES** starts native DOOM.
5. **FILE MANAGER** browses a writable USB stick. If none is present, Enter, Select, or OK tries again.
6. **SETTINGS** shows the model, firmware, Homebrew version, CFW label, display size, and USB state.
7. **UTILITIES** opens Remote Controller Test and Diagnostics. Diagnostics contains Shutdown Checks, Startup Checks, and Resource Stress for 10, 25, or 50 cycles. The screen can go dark during a diagnostic. Shutdown Checks and Startup Checks were not part of the hardware run. The 50-cycle stress test was.
8. **SONY HOME** returns to the original Sony interface.

A USB stick keeps DOOM saves and diagnostic logs after the session ends when the player mounts it at `/mnt/sd*` and Homebrew can write to it. Saves go to `SONY_HOMEBREW/Saves/DOOM`. Logs go to `SONY_HOMEBREW/Logs`.

The V241 Internet Browser entry does not look for `SONY_HOMEBREW.DISABLE`. Internet Browser starts Homebrew, and **SONY HOME** is the tested return to the Sony interface. That disable-file path was not part of the hardware run.

Open log shows the detailed record. View licences shows each licence under its name. Export source and licences writes the embedded notices and corresponding source into a folder you choose. That export is not a player update.

## Command line

The same checks are available without the window:

```
Lockness01-CFW-Builder.exe --zip <UPDATE_M19R0181.zip> --work <folder> --out <folder> --key <firmware-key-file>
```

Exit 0 means a verified package was written. Exit 2 means a stage failed. Exit 1 means the arguments were incomplete. Exit 3 means the build was cancelled.

```
Lockness01-CFW-Builder.exe --export-source <folder>
```

writes the source and licence export only.
