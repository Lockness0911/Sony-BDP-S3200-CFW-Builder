#include "browser_session.h"
#include "storage.h"
#include "compat.h"

#include <stdio.h>
#include <string.h>
#include <errno.h>
#include <stdlib.h>
#include <unistd.h>

static int HB_BrowserLoad(
    HBBrowserSession *session,
    const char *path)
{
    char resolved[4096];
    const char *root;
    size_t root_length;
    int result;

    (void)HB_USBRefresh();

    if (!HB_USBAvailable())
        return -ENODEV;

    root = HB_USBMountPath();

    if (!root)
        return -ENODEV;

    root_length = strlen(root);

    if (!realpath(path, resolved))
        return -errno;

    if (strncmp(resolved, root, root_length) != 0)
        return -EACCES;

    if (resolved[root_length] != '\0' &&
        resolved[root_length] != '/')
        return -EACCES;

    if (strlen(resolved) >= sizeof(session->path))
        return -ENAMETOOLONG;

    result = HB_ReadDirectory(
        resolved, &session->list);

    if (result != 0)
        return result;

    strcpy(session->path, resolved);
    session->active = 1;

    return 0;
}

int HB_BrowserOpen(HBBrowserSession *session)
{
    const char *root;
    int attempt;
    int result;

    if (!session)
        return -EINVAL;

    memset(session, 0, sizeof(*session));

    for (attempt = 0; attempt < 2; attempt++) {
        if (attempt == 0)
            HB_USBInvalidate();

        (void)HB_USBRefresh();
        root = HB_USBMountPath();

        if (!root) {
            if (attempt == 0) {
                usleep(200000);
                continue;
            }
            return -ENODEV;
        }

        result = HB_BrowserLoad(session, root);

        if (result == 0)
            return 0;

        if (attempt == 0 && result == -ENODEV) {
            HB_USBInvalidate();
            usleep(200000);
            continue;
        }

        return result;
    }

    return -ENODEV;
}

int HB_BrowserEnter(HBBrowserSession *session)
{
    HBFileEntry *entry;
    char path[HB_FM_PATH_MAX];
    struct stat st;
    int length;

    if (!session || !session->active)
        return -EINVAL;

    if (session->list.count == 0)
        return 0;

    if (session->list.selected < 0 ||
        session->list.selected >=
        (int)session->list.count)
        return -EINVAL;

    entry = &session->list.entries[
        session->list.selected];

    if (entry->type != HB_FM_DIRECTORY)
        return 0;

    length = snprintf(
        path, sizeof(path),
        "%s/%s",
        session->path,
        entry->name
    );

    if (length < 0 ||
        length >= (int)sizeof(path))
        return -ENAMETOOLONG;

    if (HB_Lstat(path, &st) != 0)
        return -errno;

    if (!S_ISDIR(st.st_mode))
        return -EINVAL;

    return HB_BrowserLoad(session, path);
}

int HB_BrowserBack(HBBrowserSession *session)
{
    char parent[HB_FM_PATH_MAX];
    const char *root;
    char *slash;

    if (!session || !session->active)
        return -EINVAL;

    root = HB_USBMountPath();

    if (!root)
        return -ENODEV;

    if (strcmp(session->path, root) == 0) {
        HB_BrowserClose(session);
        return 0;
    }

    strcpy(parent, session->path);

    slash = strrchr(parent, '/');

    if (!slash)
        return -EINVAL;

    *slash = '\0';

    return HB_BrowserLoad(session, parent);
}

void HB_BrowserClose(HBBrowserSession *session)
{
    if (!session)
        return;

    memset(session, 0, sizeof(*session));
}