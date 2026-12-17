/*
 * Sony BDP-S3200 legacy ABI verification
 * Developer: Lockness01
 * Compile-only object (not linked). Build uses -D_TIME_BITS=32
 * -D_FILE_OFFSET_BITS=64 so headers match glibc 2.12 ARM layout.
 */

#ifdef HB_SONY_LEGACY

#include <sys/stat.h>
#include <stddef.h>
#include <time.h>

_Static_assert(sizeof(struct stat) == 104,
    "Unexpected stat structure size");

_Static_assert(offsetof(struct stat, st_mode) == 16,
    "Unexpected st_mode offset");

_Static_assert(offsetof(struct stat, st_size) == 48,
    "Unexpected st_size offset");

_Static_assert(sizeof(((struct stat *)0)->st_size) == 8,
    "64-bit file size support required");

_Static_assert(offsetof(struct stat, st_ino) == 96,
    "Unexpected st_ino offset");

_Static_assert(sizeof(time_t) == 4,
    "32-bit time ABI required");

#endif

int hb_compat_abi_check(void)
{
    return 0;
}