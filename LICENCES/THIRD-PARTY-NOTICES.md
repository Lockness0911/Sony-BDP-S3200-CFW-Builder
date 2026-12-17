# Third-party notices

The complete licence texts are the other files in this folder. They are unmodified copies. This note only identifies which text covers which part.

| Part | Licence file | Covers |
| --- | --- | --- |
| Lockness01 Software Licence v1.0 | LSL-1.0.txt | The Windows CFW Builder and its original source. The launcher, the supervisor, and the two diagnostics. The packaging scripts mtk_repack.py, sony_repack.py, sony_crypto.py, sony_container.py, and sony_checksum.py. |
| GNU General Public Licence, version 2 | GPL-2.0.txt | `doom_sony` and the DOOM port sources. `linux/fusion.h` is conveyed under GPL-2.0-or-later. |
| GNU Lesser General Public Licence, version 2.1 | LGPL-2.1.txt | The DirectFB core files. The public core binary is the core in the hardware-tested M19.R.0241 package. |
| Doom 1.9 shareware terms | DOOM-1.9-SHAREWARE.txt | `doom1.wad`, included unmodified. |
| Python Software Foundation Licence | Python-PSF.txt | The embedded Python 3.13.17 runtime. |
| Apache Licence 2.0 | OpenSSL-Apache-2.0.txt | The embedded OpenSSL 3.5.10 Windows build. FireDaemon states that this Windows build may be redistributed under that licence. |
| MIT Licence | MIT-dotnet.txt | The .NET 8 runtime contained in the self-contained executable. |

LSL v1.0 does not apply to GPL, LGPL, shareware, Sony, MediaTek material, or key material.

Sony player software and MediaTek modules are not included. A build uses the official Sony firmware you supply, and it links session module paths to the stock MediaTek modules and the stock keyboard driver inside that firmware. The stock keyboard driver is 10,208 bytes, SHA-256 `89e7e1f6e2a50ca4d862e54b593b7f6f340ef0dc2f675a007d3e51ebee440a64`.

The MediaTek headers `mt85xx_fb.h`, `mtk_dfb_cfg.h`, and `x_typedef.h` have no public grant and are not included. The MediaTek system and graphics-driver sources that require those headers are not included. The corrected public core does not require them.

DirectFB 1.2.7 and SaWMan 1.4.0 are included under `source/corresponding-source/graphics`, under the LGPL-2.1 texts in their COPYING files. linux-fusion 8.2.0 is included there under the GPL notices in its source files. The public modifications are described in `source/src/CfwBuilder.Core/Resources/Distribution/DirectFB`.
