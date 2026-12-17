# DOOM on the Sony BDP-S3200

This guide matches the DOOM port built into Lockness01 CFW Builder 1.0.0. The mappings below are the ones in `doomgeneric_sony.c` and the engine defaults those symbols reach. A remote button that is not listed is not mapped.

The shareware WAD is the unmodified Doom 1.9 `doom1.wad`.

## How to launch DOOM from Homebrew

1. Start the Homebrew Launcher.
2. Move to **GAMES** with Up and Down.
3. Press Enter, Select, or OK.

The launcher exits with code 10. The session supervisor then starts the DOOM program. When DOOM leaves with code 0, the supervisor returns to the launcher.

## Remote-control mappings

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

Control, Shift, and Space are implemented for an input device that sends those DirectFB symbols. The cursor, colour, transport, and exit rows are the remote buttons the port names.

Holding a mapped button keeps that action until the release event. Yellow and Shift affect movement speed only while held. Without them, movement is the walk speed.

## Supported keyboard controls

A DirectFB symbol from space (32) through tilde (126) that is not handled by a row above is delivered to DOOM as that character. The engine then uses its own default binding for that character.

These defaults are reachable that way, and they are not separate remote-button mappings:

| Character | Engine action |
| --- | --- |
| 1, 2, 3, 4, 5, 6, 7, 8 | Select that weapon. |
| n, o, l, s, r, q | Main-menu shortcuts: New Game, Options, Load Game, Save Game, Read This, Quit. |

The function keys are also engine defaults, and no remote button produces them:

| Function key | Engine action |
| --- | --- |
| F1 | Help. |
| F2 | Save menu. |
| F3 | Load menu. |
| F6 | Quicksave. |
| F9 | Quickload. |
| F10 | Quit prompt. |

## Menu navigation

Escape, Back, or Menu opens the main menu. Up and Down move the highlight. Enter, Select, or OK confirms it. Escape, Back, or Menu leaves the current screen. On a confirmation, Enter accepts and Escape cancels. The port sets those two answers; it does not require the Y and N keys.

The main menu entries are New Game, Options, Load Game, Save Game, Read This, and Quit Game.

## Saving and loading games

Open the menu and choose Save Game or Load Game. Each screen has six slots. Up and Down select a slot. Enter, Select, or OK uses that slot.

A new save does not ask you to type a name. The port fills the description itself, using `SAVE_` and the current time, or `SEQ` and a counter when the clock is not set.

Quicksave and quickload stay on F6 and F9. No remote button sends those keys.

Save Game is available during a level. The engine refuses a save when no game is in progress.

## USB save persistence

The engine writes `doomsav0.dsg` through `doomsav5.dsg`. After a successful save, the port copies that save to the USB stick when the Homebrew USB slot is ready. The stick uses `SONY_HOMEBREW/Saves/DOOM`.

The game then shows one of these messages:

- `GAME SAVED TO USB` when the copy finished.
- `SAVED (RAM ONLY)` when USB storage is unavailable or the slot is not ready. The save remains in the player session's RAM work directory.
- `SAVED IN RAM` and `USB WRITE FAILED` when the copy did not finish.
- `SAVE FAILED` and `NO SAVE FILE IN RAM` when the engine did not write a slot file.

USB save import and export were part of the hardware-tested M19.R.0241 run. A cold start with no USB stick was not.

## How to exit DOOM and return to Homebrew

Press Exit or Stop. The port quits at once and the supervisor returns to the Homebrew Launcher.

You can also open the menu, choose Quit Game, and confirm with Enter, Select, or OK. Escape, Back, or Menu cancels that prompt.

## Known limitations

DOOM audio was not part of the M19.R.0241 hardware run. The session log recorded silent audio. The source leaves sound support compiled in, and playback through the player has not been confirmed. Do not treat a silent game as a failed install on the evidence available here.

These were also outside that hardware run: power-off and standby, and a cold start with no USB stick. [HARDWARE.md](HARDWARE.md) lists the full set.
