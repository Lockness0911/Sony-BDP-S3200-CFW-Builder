#ifndef SONY_HOMEBREW_FILEMANAGER_H
#define SONY_HOMEBREW_FILEMANAGER_H

#include <stdint.h>
#include <stddef.h>

#define HB_FM_MAX_ENTRIES 256
#define HB_FM_NAME_MAX 256
#define HB_FM_PATH_MAX 1024

typedef enum {
    HB_FM_FILE = 0,
    HB_FM_DIRECTORY,
    HB_FM_OTHER
} HBFileType;

typedef struct {
    char name[HB_FM_NAME_MAX];
    uint64_t size;
    HBFileType type;
} HBFileEntry;

typedef struct {
    HBFileEntry entries[HB_FM_MAX_ENTRIES];
    size_t count;
    int selected;
    int scroll;
    int truncated;
} HBFileList;

void HB_FileListInit(HBFileList *list);

void HB_FormatFileSize(
    uint64_t size,
    char *output,
    size_t output_size
);

int HB_ReadDirectory(
    const char *path,
    HBFileList *list
);

#endif
