#ifndef HB_RELEASE_IDENTITY_H
#define HB_RELEASE_IDENTITY_H

/* The Builder installs /usr/bin/hb_runtime_identity.sh in the read-only root filesystem.
 * These programs only read that file. They do not create, change, or delete it.
 * A missing or incomplete file is reported as unavailable and does not stop the program. */

int HB_LoadReleaseIdentity(void);
const char *HB_ReleaseFirmware(void);
const char *HB_ReleaseVersion(void);
const char *HB_ReleaseBuild(void);
const char *HB_ReleaseCfwLabel(void);

#endif
