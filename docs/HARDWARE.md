# Hardware validation

Player: Sony BDP-S3200.
Package: `UPDATE_M19R0241.zip`, 94,457,558 bytes, SHA-256 `837494993da05a5d37b4281050c2abe576ee371170506ac51b83f90d5f67b609`.
Root filesystem SHA-256: `8233fcedc90b326fc6d8cb7942786e31b14a13a0f7c1717e6e716a67480fa679`.

The Builder generates M19.R.0241 custom firmware that has been successfully installed and hardware-tested on the Sony BDP-S3200. Hardware validation included the Homebrew Launcher, remote-control navigation, DirectFB graphics, native DOOM gameplay, USB save functionality and a 50-cycle DirectFB resource stress test.

The hardware session displayed firmware M19.R.0241, Homebrew 0.4.30, and build HB070. Those values are read from `/usr/bin/hb_runtime_identity.sh`.

Confirmed on 17 December 2026:

- Firmware installation completed.
- 50/50 DirectFB resource-stress cycles completed, with exit code 0 and no failed cycles.
- 350/350 DirectFB API operations succeeded. Each cycle recorded seven API results, all zero.
- Fusion pool warnings for Layer Region, Layer Context, and Surface were zero on every cycle.
- DOOM gameplay completed, and USB save import and export completed.
- The session returned to the Homebrew Launcher and then to the original Sony interface through SONY HOME.

The final Builder reproduces that hardware-tested package byte for byte. Its package SHA-256 is the value above.

## Not part of this hardware run

- Shutdown diagnostic modes and startup diagnostic probes. The menu offers them, and the screen can go dark during a test.
- Power-off and standby.
- DOOM audio. The session log recorded silent audio. Sound support remains compiled in.
- A cold start with no USB stick.
- Disc playback through DISC PLAYER.
- A USB file named `SONY_HOMEBREW.DISABLE`. The V241 Internet Browser entry does not read that file.

The production package does not install `join_probe`, `join_trace.so`, `run_join_diag.sh`, or the `SONY_JOIN_DIAG.ENABLE` branch.

## Earlier packages

V239 and V240 are earlier hardware-tested packages. V240 is recorded in [HARDWARE_V240.md](HARDWARE_V240.md). The programs in that package still print the compile-time label M19.R.0236. V241 programs read the identity file instead.

V240 package SHA-256: `ce5defcdda92bbc020ff90cf5134fa2f9d7ac018d17bddd8cb16007b399825d9`.

V239 package SHA-256: `91a848ba1a0a3c3cd95a9b1466e1d48235b005243113dd5812f01f0cabca5bac`.
