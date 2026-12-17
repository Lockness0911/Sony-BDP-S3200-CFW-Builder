#include "filemanager.h"
#include "compat.h"

#include <stdio.h>
#include <string.h>

void HB_FileListInit(HBFileList *list)
{
    if (!list)
        return;

    memset(list, 0, sizeof(*list));
}

void HB_FormatFileSize(
    uint64_t size,
    char *output,
    size_t output_size)
{
    if (!output || output_size == 0)
        return;

    if (size >= 1073741824ULL) {
        snprintf(output, output_size,
            "%llu GiB",
            (unsigned long long)
            (size / 1073741824ULL));

    } else if (size >= 1048576ULL) {
        snprintf(output, output_size,
            "%llu MiB",
            (unsigned long long)
            (size / 1048576ULL));

    } else if (size >= 1024ULL) {
        snprintf(output, output_size,
            "%llu KiB",
            (unsigned long long)
            (size / 1024ULL));

    } else {
        snprintf(output, output_size,
            "%llu B",
            (unsigned long long)size);
    }
}

#include <dirent.h>
#include <sys/stat.h>
#include <stdlib.h>
#include <errno.h>

static int HB_CompareEntries(
    const void *a,
    const void *b)
{
    const HBFileEntry *ea = a;
    const HBFileEntry *eb = b;

    if (ea->type == HB_FM_DIRECTORY &&
        eb->type != HB_FM_DIRECTORY)
        return -1;

    if (eb->type == HB_FM_DIRECTORY &&
        ea->type != HB_FM_DIRECTORY)
        return 1;

    return strcmp(ea->name, eb->name);
}

int HB_ReadDirectory(
    const char *path,
    HBFileList *list)
{
    DIR *dir;
    struct dirent *entry;
    struct stat st;
    char fullpath[HB_FM_PATH_MAX];

    if (!path || !list)
        return -EINVAL;

    HB_FileListInit(list);

    dir = opendir(path);

    if (!dir)
        return -errno;

    for (;;) {
        HBFileEntry *item;
        int length;

        errno = 0;
        entry = readdir(dir);

        if (!entry) {
            int error = errno;

            if (error) {
                closedir(dir);
                return -error;
            }

            break;
        }

        if (!strcmp(entry->d_name, ".") ||
            !strcmp(entry->d_name, ".."))
            continue;

        if (list->count >= HB_FM_MAX_ENTRIES) {
            list->truncated = 1;
            break;
        }

        if (strlen(entry->d_name) >= HB_FM_NAME_MAX)
            continue;

        length = snprintf(
            fullpath,
            sizeof(fullpath),
            "%s/%s",
            path,
            entry->d_name
        );

        if (length < 0 ||
            length >= (int)sizeof(fullpath))
            continue;

        if (HB_Lstat(fullpath, &st) != 0)
            continue;

        if (S_ISLNK(st.st_mode))
            continue;

        item = &list->entries[list->count];

        snprintf(
            item->name,
            sizeof(item->name),
            "%s",
            entry->d_name
        );

        if (S_ISDIR(st.st_mode)) {
            item->type = HB_FM_DIRECTORY;
            item->size = 0;

        } else if (S_ISREG(st.st_mode)) {
            item->type = HB_FM_FILE;
            item->size = (uint64_t)st.st_size;

        } else {
            continue;
        }

        list->count++;
    }

    closedir(dir);

    qsort(
        list->entries,
        list->count,
        sizeof(HBFileEntry),
        HB_CompareEntries
    );

    return 0;
}
