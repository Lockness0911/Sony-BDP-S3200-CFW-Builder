/*
 * Copyright (C) 2026 Lockness01
 *
 * Port changes for the Sony BDP-S3200, 2026.
 * Engine copyright notices remain in the engine sources.
 *
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU General Public License
 * as published by the Free Software Foundation; either version 2
 * of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 */

#ifndef SONY_DOOM_PORT_H
#define SONY_DOOM_PORT_H

/* Must match engine M_GetSaveGameDir: WORK/.savegame/doomsavN.dsg */
#define SONY_SAVEGAME_SUBDIR ".savegame"

void Sony_MenuKeysInit(void);
void Sony_DoomAfterSaveGame(void);

#endif