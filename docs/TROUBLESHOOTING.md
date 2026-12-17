# Troubleshooting

The window keeps the progress line short. Open log, or the `build.log` file in the run directory, has the full record.

## Choose the authorised firmware key resource

No key file was selected. Choose your `keys.ukf` file with Browse. The [README](../README.md#external-firmware-key) explains that external file.

## The firmware key file was not accepted

The file is missing, empty, unreadable, larger than 2 MB, or does not contain an MSB19-23 entry. Choose the authorised key resource. A directory path is not accepted.

If the message says the key file is inside the application, output, or working folder, move the file to another folder and select it again.

## Unexpected Sony header

The selected file was read, and the official member did not decrypt to a Sony header. The key resource does not match this firmware. No package is written.

## The official update was rejected

The file is not `UPDATE_M19R0181.zip`, or its size or SHA-256 does not match the official update. Download that update from https://www.sony.com/electronics/support/downloads/00015894. The factory `UPDATE_M19R0116.ZIP` is rejected.

## The working folder or output folder was refused

The Builder shows “Choose working and output folders outside the private development directory” or “cannot be written into the private development directory” when a selected folder is inside the application directory or a project tree it recognises. Choose the folders under `%LOCALAPPDATA%\Lockness01\CfwBuilder\1.0.0`, or another folder outside that tree.

## The build stopped before a package existed

Exit code 2, or the status line "No firmware package was produced", means a check failed. Read the log from the failing stage. A partial zip is removed when packaging fails.

## The window and the log disagree in length

That is expected. The window shows one line per stage. Hashes, paths inside the package, and the stage detail stay in the log.

## The bundled tools are missing

If the log says the runtime was not found, delete `%LOCALAPPDATA%\Lockness01\CfwBuilder\1.0.0\bundled` and start the build again. The executable extracts a new copy. Do not replace that cache with a copy of `keys.ukf`.

## A generated package and a player

The Builder stops after it writes and checks `UPDATE_M19R0241.zip`. The Builder creates the firmware update package; installation is performed manually by the user.

This is unofficial custom firmware intended exclusively for the Sony BDP-S3200. Installing custom firmware carries risks, including rendering the device unusable. Verify your player model before proceeding and do not interrupt power during a firmware update.

DOOM remote controls, saves, and the untested audio state are in [DOOM.md](DOOM.md).
