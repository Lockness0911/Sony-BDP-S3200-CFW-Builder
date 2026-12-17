#ifndef SONY_HOMEBREW_COMPAT_H
#define SONY_HOMEBREW_COMPAT_H

#include <sys/stat.h>
#include <stddef.h>

#ifdef HB_SONY_LEGACY

/*
 * Legacy Sony ARM glibc filesystem compatibility.
 * Target: glibc 2.12.2, ARM EABI, 32-bit time.
 * Layout validated at build time (compat_abi_check.c) using
 * -D_TIME_BITS=32 -D_FILE_OFFSET_BITS=64 for Sony glibc 2.12.
 */

extern int __lxstat64(
    int version,
    const char *path,
    struct stat *buffer
);

static inline int HB_Lstat(
    const char *path,
    struct stat *buffer)
{
    return __lxstat64(3, path, buffer);
}

#else

static inline int HB_Lstat(
    const char *path,
    struct stat *buffer)
{
    return lstat(path, buffer);
}

#endif
#endif