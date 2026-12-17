/*
 * Copyright (C) 2026 Lockness01
 *
 * Port changes for the Sony BDP-S3200, 2026.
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

.syntax unified
.arch armv6kz
.arm

.global _start
.type _start, %function

_start:
    mov r11, #0
    mov lr, #0
    mov r4, sp
    mov r5, r0

    ldr r1, [r4]
    add r2, r4, #4
    mov r3, #0

    sub sp, sp, #16
    str r3, [sp]
    str r5, [sp, #4]
    str r4, [sp, #8]

    ldr r0, =main
    bl __libc_start_main
    bl abort

.section .note.GNU-stack,"",%progbits