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