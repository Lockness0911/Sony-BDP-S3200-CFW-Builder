#ifndef STRESS_MT85_FB_IOCTL_H
#define STRESS_MT85_FB_IOCTL_H

#include <linux/fb.h>

#ifndef FBIO_GETMULTIPOOL
#define FBIO_GETMULTIPOOL 0x4654
#endif

#define STRESS_FB_MEM_SLICE_NUM 15

typedef enum {
    STRESS_FBMT_OSD = 0,
    STRESS_FBMT_GFX = 1
} stress_fb_mem_type;

typedef struct {
    unsigned int num;
    unsigned int ref_num;
    int iommu_support_flag;
    unsigned char *phys[STRESS_FB_MEM_SLICE_NUM];
    unsigned char *addr[STRESS_FB_MEM_SLICE_NUM];
    unsigned long size[STRESS_FB_MEM_SLICE_NUM];
    int type[STRESS_FB_MEM_SLICE_NUM];
    unsigned long handle[STRESS_FB_MEM_SLICE_NUM];
} stress_multi_pool;

#endif