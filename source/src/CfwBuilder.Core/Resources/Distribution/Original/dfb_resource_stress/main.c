/*
 * dfb_resource_stress — extended DirectFB init/teardown cycles (V225)
 * Developer: Lockness01
 *
 * V225: fix CSV serialization (no fmt_metric reuse in one fprintf call);
 * capture stderr for Fusion pool warning counts; human-readable snapshots.
 */

#include <directfb.h>
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/ioctl.h>
#include <unistd.h>

#include "mt85_fb_ioctl.h"
#include "hb_release_identity.h"

#define STRESS_MAX_CYCLES 50
#define STRESS_PIPE_CAP   (64 * 1024)
#define METRIC_NA         (-1)

typedef struct {
    int cycle;
    long vmrss_kb;
    long vmhwm_kb;
    long vmhwm_peak_kb;
    long fds;
    long threads;
    long memfree_kb;
    long memavail_kb;
    long shmem_kb;
    long rssanon_kb;
    long rssshmem_kb;
    long mtk_pool_num;
    long mtk_pool_ref;
    long mtk_pool_total_kb;
    long mtk_ioctl_ok;
    long fusion_counters;
    long pool_warn_lr;
    long pool_warn_lc;
    long pool_warn_sp;
    long init_ms;
    long teardown_ms;
    int api_init;
    int api_create;
    int api_fullscreen;
    int api_surface;
    int api_flip;
    int api_surf_release;
    int api_dfb_release;
} CycleRow;

static CycleRow g_rows[STRESS_MAX_CYCLES];
static int g_total_cycles;
static const char *g_mode_name;
static long g_vmhwm_peak;

static const char *fmt_metric(long v);

static double
uptime_sec(void)
{
    FILE *fp;
    double s = 0.0;

    fp = fopen("/proc/uptime", "r");
    if (!fp)
        return 0.0;
    if (fscanf(fp, "%lf", &s) != 1)
        s = 0.0;
    fclose(fp);
    return s;
}

static long
elapsed_ms(double t0)
{
    double dt = uptime_sec() - t0;

    if (dt < 0.0)
        dt = 0.0;
    return (long)(dt * 1000.0);
}

static int
count_open_fds(void)
{
    DIR *dir;
    struct dirent *ent;
    int count = 0;

    dir = opendir("/proc/self/fd");
    if (!dir)
        return METRIC_NA;

    while ((ent = readdir(dir)) != NULL) {
        if (ent->d_name[0] == '.')
            continue;
        count++;
    }

    closedir(dir);
    return count;
}

static long
read_status_long(const char *key)
{
    FILE *fp;
    char line[128];
    long val = METRIC_NA;
    size_t klen = strlen(key);

    fp = fopen("/proc/self/status", "r");
    if (!fp)
        return METRIC_NA;

    while (fgets(line, sizeof(line), fp)) {
        if (!strncmp(line, key, klen) && line[klen] == ':') {
            val = strtol(line + klen + 1, NULL, 10);
            break;
        }
    }
    fclose(fp);
    return val;
}

static long
read_meminfo_kb(const char *key)
{
    FILE *fp;
    char line[128];
    long val = METRIC_NA;
    size_t klen = strlen(key);

    fp = fopen("/proc/meminfo", "r");
    if (!fp)
        return METRIC_NA;

    while (fgets(line, sizeof(line), fp)) {
        if (!strncmp(line, key, klen) && line[klen] == ':') {
            val = strtol(line + klen + 1, NULL, 10);
            break;
        }
    }
    fclose(fp);
    return val;
}

static void
probe_mtk_pools(CycleRow *row)
{
    stress_multi_pool pool;
    int fd;
    unsigned int i;
    unsigned long total = 0;

    row->mtk_pool_num = METRIC_NA;
    row->mtk_pool_ref = METRIC_NA;
    row->mtk_pool_total_kb = METRIC_NA;
    row->mtk_ioctl_ok = 0;

    memset(&pool, 0, sizeof(pool));
    fd = open("/dev/fb0", O_RDONLY);
    if (fd < 0) {
        printf("STRESS: mtk FBIO_GETMULTIPOOL unavailable (open /dev/fb0: %d)\n",
               errno);
        fflush(stdout);
        return;
    }

    if (ioctl(fd, FBIO_GETMULTIPOOL, &pool) < 0) {
        printf("STRESS: mtk FBIO_GETMULTIPOOL ioctl failed errno=%d\n", errno);
        fflush(stdout);
        close(fd);
        return;
    }

    close(fd);
    row->mtk_ioctl_ok = 1;
    row->mtk_pool_num = (long)pool.num;
    row->mtk_pool_ref = (long)pool.ref_num;

    for (i = 0; i < pool.num && i < STRESS_FB_MEM_SLICE_NUM; i++)
        total += pool.size[i];

    row->mtk_pool_total_kb = (long)(total / 1024UL);
}

static void
probe_fusion_counters(CycleRow *row)
{
    /* No documented read-only Fusion pool object count API on release IDirectFB 1.2.7 */
    (void)access("/proc/fusion", F_OK);
    row->fusion_counters = METRIC_NA;
}

static void
fprintf_csv_metric(FILE *fp, long v)
{
    if (v == METRIC_NA)
        fputs("N/A", fp);
    else
        fprintf(fp, "%ld", v);
}

static void
print_metric_stdout(long v)
{
    if (v == METRIC_NA)
        fputs("N/A", stdout);
    else
        printf("%ld", v);
}

static void
log_resource_snapshot(const char *phase, int cycle, const CycleRow *row)
{
    printf("STRESS: resource snapshot (%s) cycle=%d\n", phase, cycle);
    fputs("STRESS:   VmRSS KiB: ", stdout);
    print_metric_stdout(row->vmrss_kb);
    fputs("  VmHWM KiB: ", stdout);
    print_metric_stdout(row->vmhwm_kb);
    fputs("  VmHWM_peak KiB: ", stdout);
    print_metric_stdout(row->vmhwm_peak_kb);
    putchar('\n');

    fputs("STRESS:   FDs: ", stdout);
    print_metric_stdout(row->fds);
    fputs("  threads: ", stdout);
    print_metric_stdout(row->threads);
    fputs("  MemFree KiB: ", stdout);
    print_metric_stdout(row->memfree_kb);
    fputs("  MemAvail KiB: ", stdout);
    print_metric_stdout(row->memavail_kb);
    putchar('\n');

    fputs("STRESS:   Shmem KiB: ", stdout);
    print_metric_stdout(row->shmem_kb);
    fputs("  RssAnon KiB: ", stdout);
    print_metric_stdout(row->rssanon_kb);
    fputs("  RssShmem KiB: ", stdout);
    print_metric_stdout(row->rssshmem_kb);
    putchar('\n');

    fputs("STRESS:   mtk_pool num/ref/total_kb: ", stdout);
    print_metric_stdout(row->mtk_pool_num);
    putchar('/');
    print_metric_stdout(row->mtk_pool_ref);
    putchar('/');
    print_metric_stdout(row->mtk_pool_total_kb);
    printf("  mtk_ioctl_ok=%ld  fusion_counters=N/A\n", row->mtk_ioctl_ok);

    printf("STRESS:   pool_warnings lr=%ld lc=%ld sp=%ld  "
           "init_ms=%ld teardown_ms=%ld\n",
           row->pool_warn_lr, row->pool_warn_lc, row->pool_warn_sp,
           row->init_ms, row->teardown_ms);
    fflush(stdout);
}

static void
fill_row_metrics(CycleRow *row)
{
    row->vmrss_kb = read_status_long("VmRSS");
    row->vmhwm_kb = read_status_long("VmHWM");
    row->fds = count_open_fds();
    row->threads = read_status_long("Threads");
    row->memfree_kb = read_meminfo_kb("MemFree");
    row->memavail_kb = read_meminfo_kb("MemAvailable");
    row->shmem_kb = read_meminfo_kb("Shmem");
    row->rssanon_kb = read_status_long("RssAnon");
    row->rssshmem_kb = read_status_long("RssShmem");

    if (row->vmhwm_kb > g_vmhwm_peak)
        g_vmhwm_peak = row->vmhwm_kb;
    if (row->vmhwm_kb > row->vmhwm_peak_kb)
        row->vmhwm_peak_kb = row->vmhwm_kb;

    probe_mtk_pools(row);
    probe_fusion_counters(row);
}

static void
count_warnings_buf(const char *buf, size_t len, CycleRow *row)
{
    const char *p = buf;
    const char *end = buf + len;

    row->pool_warn_lr = 0;
    row->pool_warn_lc = 0;
    row->pool_warn_sp = 0;

    while (p < end) {
        const char *hit = strstr(p, "still objects in '");
        const char *pool;

        if (!hit || hit >= end)
            break;
        pool = hit + strlen("still objects in '");
        if (!strncmp(pool, "Layer Region Pool", 17))
            row->pool_warn_lr++;
        else if (!strncmp(pool, "Layer Context Pool", 18))
            row->pool_warn_lc++;
        else if (!strncmp(pool, "Surface Pool", 12))
            row->pool_warn_sp++;
        p = hit + 1;
    }
}

static int
teardown_with_capture(IDirectFB *dfb, IDirectFBSurface *surface, CycleRow *row)
{
    char *cap = NULL;
    size_t cap_len = 0;
    size_t cap_cap = 0;
    int save_out;
    int save_err;
    int pipefd[2];
    double t0;
    char chunk[512];
    ssize_t n;

    if (surface) {
        row->api_surf_release = (int)surface->Release(surface);
        printf("STRESS: API surface Release -> %d\n", row->api_surf_release);
        fflush(stdout);
    }

    if (!dfb) {
        row->api_dfb_release = METRIC_NA;
        return 0;
    }

    save_out = dup(STDOUT_FILENO);
    save_err = dup(STDERR_FILENO);
    if (save_out < 0 || save_err < 0 || pipe(pipefd) < 0) {
        if (save_out >= 0)
            close(save_out);
        if (save_err >= 0)
            close(save_err);
        row->api_dfb_release = (int)dfb->Release(dfb);
        printf("STRESS: API IDirectFB Release -> %d (capture unavailable)\n",
               row->api_dfb_release);
        fflush(stdout);
        return 0;
    }

    dup2(pipefd[1], STDOUT_FILENO);
    dup2(pipefd[1], STDERR_FILENO);
    close(pipefd[1]);

    t0 = uptime_sec();
    row->api_dfb_release = (int)dfb->Release(dfb);
    fflush(stdout);
    fflush(stderr);

    dup2(save_out, STDOUT_FILENO);
    dup2(save_err, STDERR_FILENO);
    close(save_out);
    close(save_err);

    while ((n = read(pipefd[0], chunk, sizeof(chunk))) > 0) {
        if (cap_len + (size_t)n + 1 > cap_cap) {
            size_t ncap = cap_cap ? cap_cap * 2 : 4096;

            if (ncap > STRESS_PIPE_CAP)
                ncap = STRESS_PIPE_CAP;
            {
                char *nbuf = realloc(cap, ncap);

                if (!nbuf)
                    break;
                cap = nbuf;
                cap_cap = ncap;
            }
        }
        memcpy(cap + cap_len, chunk, (size_t)n);
        cap_len += (size_t)n;
    }
    close(pipefd[0]);

    if (cap && cap_len > 0) {
        cap[cap_len] = '\0';
        fputs(cap, stdout);
        count_warnings_buf(cap, cap_len, row);
        free(cap);
    }

    row->teardown_ms = elapsed_ms(t0);
    printf("STRESS: API IDirectFB Release -> %d (teardown_ms=%ld)\n",
           row->api_dfb_release, row->teardown_ms);
    printf("STRESS: pool_warnings lr=%ld lc=%ld sp=%ld\n",
           row->pool_warn_lr, row->pool_warn_lc, row->pool_warn_sp);
    fflush(stdout);
    return 0;
}

static int
run_graphics_cycle(int cycle_idx, int cycle_total, CycleRow *row)
{
    DFBSurfaceDescription desc = {0};
    IDirectFB *dfb = NULL;
    IDirectFBSurface *surface = NULL;
    int width = 0;
    int height = 0;
    DFBResult r;
    double t0;

    memset(row, 0, sizeof(*row));
    row->cycle = cycle_idx;
    row->api_init = row->api_create = row->api_fullscreen = -1;
    row->api_surface = row->api_flip = -1;
    row->api_surf_release = row->api_dfb_release = -1;
    row->fusion_counters = METRIC_NA;

    printf("STRESS: init_cycle %d / %d\n", cycle_idx, cycle_total);
    fflush(stdout);

    fill_row_metrics(row);
    log_resource_snapshot("pre_init", cycle_idx, row);

    t0 = uptime_sec();
    r = DirectFBInit(NULL, NULL);
    row->api_init = (int)r;
    printf("STRESS: API DirectFBInit -> %d\n", row->api_init);
    if (r != DFB_OK)
        return 0;

    r = DirectFBCreate(&dfb);
    row->api_create = (int)r;
    row->init_ms = elapsed_ms(t0);
    printf("STRESS: API DirectFBCreate -> %d (init_ms=%ld)\n",
           row->api_create, row->init_ms);
    if (r != DFB_OK)
        return 0;

    r = dfb->SetCooperativeLevel(dfb, DFSCL_FULLSCREEN);
    row->api_fullscreen = (int)r;
    printf("STRESS: API SetCooperativeLevel(FULLSCREEN) -> %d\n",
           row->api_fullscreen);
    if (r != DFB_OK)
        goto fail_release;

    desc.flags = DSDESC_CAPS;
    desc.caps = DSCAPS_PRIMARY;
    r = dfb->CreateSurface(dfb, &desc, &surface);
    row->api_surface = (int)r;
    printf("STRESS: API CreateSurface(PRIMARY) -> %d\n", row->api_surface);
    if (r != DFB_OK)
        goto fail_release;

    surface->GetSize(surface, &width, &height);
    r = surface->Flip(surface, NULL, DSFLIP_NONE);
    row->api_flip = (int)r;
    printf("STRESS: API Flip -> %d\n", row->api_flip);

    fill_row_metrics(row);
    log_resource_snapshot("post_flip", cycle_idx, row);

    teardown_with_capture(dfb, surface, row);
    dfb = NULL;
    surface = NULL;

    fill_row_metrics(row);
    log_resource_snapshot("post_teardown", cycle_idx, row);
    printf("STRESS: cycle %d complete\n", cycle_idx);
    fflush(stdout);
    return 1;

fail_release:
    teardown_with_capture(dfb, surface, row);
    return 0;
}

static const char *
fmt_metric(long v)
{
    static char bufs[4][32];
    static int idx;

    idx = (idx + 1) % 4;
    if (v == METRIC_NA) {
        snprintf(bufs[idx], sizeof(bufs[idx]), "N/A");
        return bufs[idx];
    }
    snprintf(bufs[idx], sizeof(bufs[idx]), "%ld", v);
    return bufs[idx];
}

static void
write_csv(const char *path)
{
    FILE *fp;
    int i;

    fp = fopen(path, "w");
    if (!fp)
        return;

    fprintf(fp,
            "cycle,vmrss_kb,vmhwm_kb,vmhwm_peak_kb,fds,threads,"
            "memfree_kb,memavail_kb,shmem_kb,rssanon_kb,rssshmem_kb,"
            "mtk_pool_num,mtk_pool_ref,mtk_pool_total_kb,mtk_ioctl_ok,"
            "fusion_counters,pool_warn_lr,pool_warn_lc,pool_warn_sp,"
            "init_ms,teardown_ms,api_init,api_create,api_fullscreen,"
            "api_surface,api_flip,api_surf_release,api_dfb_release\n");

    for (i = 0; i < g_total_cycles; i++) {
        CycleRow *r = &g_rows[i];

        fprintf(fp, "%d,", r->cycle);
        fprintf_csv_metric(fp, r->vmrss_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->vmhwm_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->vmhwm_peak_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->fds);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->threads);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->memfree_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->memavail_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->shmem_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->rssanon_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->rssshmem_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->mtk_pool_num);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->mtk_pool_ref);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->mtk_pool_total_kb);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->mtk_ioctl_ok);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->fusion_counters);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->pool_warn_lr);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->pool_warn_lc);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->pool_warn_sp);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->init_ms);
        fputc(',', fp);
        fprintf_csv_metric(fp, r->teardown_ms);
        fprintf(fp, ",%d,%d,%d,%d,%d,%d,%d\n",
                r->api_init, r->api_create, r->api_fullscreen,
                r->api_surface, r->api_flip, r->api_surf_release,
                r->api_dfb_release);
    }

    fclose(fp);
    printf("STRESS: wrote %s\n", path);
    fflush(stdout);
}

static void
write_summary(const char *path)
{
    FILE *fp;
    long rss_first = METRIC_NA;
    long rss_last = METRIC_NA;
    long rss_max = METRIC_NA;
    long rss_warm_first = METRIC_NA;
    long rss_warm_last = METRIC_NA;
    long warn_lr = 0;
    long warn_lc = 0;
    long warn_sp = 0;
    int i;
    int cycles_measured = 0;
    const char *pattern = "unknown";
    const int warmup_skip = 1;

    for (i = 0; i < g_total_cycles; i++) {
        long v = g_rows[i].vmrss_kb;

        warn_lr += g_rows[i].pool_warn_lr;
        warn_lc += g_rows[i].pool_warn_lc;
        warn_sp += g_rows[i].pool_warn_sp;

        if (v == METRIC_NA)
            continue;
        cycles_measured++;
        if (rss_first == METRIC_NA)
            rss_first = v;
        rss_last = v;
        if (rss_max == METRIC_NA || v > rss_max)
            rss_max = v;

        if (i >= warmup_skip) {
            if (rss_warm_first == METRIC_NA)
                rss_warm_first = v;
            rss_warm_last = v;
        }
    }

    if (rss_warm_first != METRIC_NA && rss_warm_last != METRIC_NA) {
        long delta = rss_warm_last - rss_warm_first;

        if (delta <= 12 && delta >= -12)
            pattern = "plateau (allocator caching / steady state)";
        else if (g_total_cycles <= 3 && rss_warm_last > rss_warm_first)
            pattern = "initial_resource_retention";
        else if (rss_warm_last > rss_warm_first + 32)
            pattern = "sustained_growth (investigate)";
        else if (rss_warm_last > rss_warm_first)
            pattern = "mild_retention_then_plateau";
        else
            pattern = "no_growth";
    } else if (rss_first == METRIC_NA) {
        pattern = "unavailable (VmRSS not readable)";
    }

    fp = fopen(path, "w");
    if (!fp)
        return;

    fprintf(fp, "# DFB resource stress summary\n\n");
    fprintf(fp, "**Developer:** Lockness01\n");
    fprintf(fp, "**Firmware target:** %s\n",
            HB_LoadReleaseIdentity() == 0 ? HB_ReleaseFirmware() : "unavailable");
    fprintf(fp, "**Mode:** `%s`\n", g_mode_name ? g_mode_name : "unknown");
    fprintf(fp, "**Cycles:** %d\n\n", g_total_cycles);
    fprintf(fp, "## RSS (post-teardown, per cycle)\n\n");
    fprintf(fp, "- First cycle VmRSS (KiB): %s\n", fmt_metric(rss_first));
    fprintf(fp, "- Last cycle VmRSS (KiB): %s\n", fmt_metric(rss_last));
    fprintf(fp, "- Peak cycle VmRSS (KiB): %s\n", fmt_metric(rss_max));
    fprintf(fp, "- Post-warmup first VmRSS (cycle %d, KiB): %s\n",
            warmup_skip + 1, fmt_metric(rss_warm_first));
    fprintf(fp, "- Post-warmup last VmRSS (KiB): %s\n",
            fmt_metric(rss_warm_last));
    if (rss_warm_first != METRIC_NA && rss_warm_last != METRIC_NA)
        fprintf(fp, "- Post-warmup growth (KiB): %ld\n",
                rss_warm_last - rss_warm_first);
    fprintf(fp, "- Cycles with VmRSS available: %d / %d\n",
            cycles_measured, g_total_cycles);
    fprintf(fp, "- **Pattern:** %s\n\n", pattern);
    fprintf(fp, "## Fusion pool warnings (IDirectFB Release capture)\n\n");
    fprintf(fp, "- Layer Region Pool: %ld\n", warn_lr);
    fprintf(fp, "- Layer Context Pool: %ld\n", warn_lc);
    fprintf(fp, "- Surface Pool: %ld\n", warn_sp);
    fprintf(fp, "- Total: %ld\n\n", warn_lr + warn_lc + warn_sp);
    fprintf(fp, "## Metrics availability\n\n");
    fprintf(fp, "- **Fusion object counters:** N/A (no read-only API on release IDirectFB 1.2.7)\n");
    fprintf(fp, "- **MediaTek pool ioctl:** per-row `mtk_ioctl_ok` in CSV (`FBIO_GETMULTIPOOL` on `/dev/fb0`)\n");
    fprintf(fp, "- **Pool warnings:** stdout+stderr captured during IDirectFB Release\n");
    fprintf(fp, "- **Cross-check:** `STRESS: resource snapshot` lines in `stress_mode.log`\n\n");
    fprintf(fp, "## Files\n\n");
    fprintf(fp, "- `cycle_metrics.csv` - per-cycle measurements\n");
    fprintf(fp, "- `stress_mode.log` - full session text\n");
    fprintf(fp, "- `COMBINED_REPORT.md` - generated by host scripts\n");
    fclose(fp);
    printf("STRESS: wrote %s\n", path);
    fflush(stdout);
}

static int
run_warning_count_self_test(void)
{
    char buf[16384];
    size_t len = 0;
    int c;
    CycleRow row;

    for (c = 0; c < 50; c++) {
        int n = snprintf(
            buf + len, sizeof(buf) - len,
            "(!!!)  *** WARNING [still objects in 'Layer Region Pool'] ***\n"
            "(!!!)  *** WARNING [still objects in 'Layer Context Pool'] ***\n"
            "(!!!)  *** WARNING [still objects in 'Surface Pool'] ***\n");

        if (n < 0 || len + (size_t)n >= sizeof(buf))
            break;
        len += (size_t)n;
    }

    count_warnings_buf(buf, len, &row);
    printf("STRESS: warning_count_self_test lr=%ld lc=%ld sp=%ld (expect 50 each)\n",
           row.pool_warn_lr, row.pool_warn_lc, row.pool_warn_sp);
    fflush(stdout);

    if (row.pool_warn_lr != 50 || row.pool_warn_lc != 50 || row.pool_warn_sp != 50)
        return 1;
    return 0;
}

static void
fill_csv_self_test_rows(void)
{
    const long bases[21] = {
        1001, 1002, 1003, 11, 12, 2001, 2002, 2003, 3001, 3002,
        4, 5, 6000, 1, -1, 1, 2, 3, 101, 202, 0
    };

    g_total_cycles = 1;
    g_mode_name = "csv_self_test";
    memset(&g_rows[0], 0, sizeof(g_rows[0]));
    g_rows[0].cycle = 1;
    g_rows[0].vmrss_kb = bases[0];
    g_rows[0].vmhwm_kb = bases[1];
    g_rows[0].vmhwm_peak_kb = bases[2];
    g_rows[0].fds = bases[3];
    g_rows[0].threads = bases[4];
    g_rows[0].memfree_kb = bases[5];
    g_rows[0].memavail_kb = bases[6];
    g_rows[0].shmem_kb = bases[7];
    g_rows[0].rssanon_kb = bases[8];
    g_rows[0].rssshmem_kb = bases[9];
    g_rows[0].mtk_pool_num = bases[10];
    g_rows[0].mtk_pool_ref = bases[11];
    g_rows[0].mtk_pool_total_kb = bases[12];
    g_rows[0].mtk_ioctl_ok = bases[13];
    g_rows[0].fusion_counters = METRIC_NA;
    g_rows[0].pool_warn_lr = bases[15];
    g_rows[0].pool_warn_lc = bases[16];
    g_rows[0].pool_warn_sp = bases[17];
    g_rows[0].init_ms = bases[18];
    g_rows[0].teardown_ms = bases[19];
    g_rows[0].api_init = 0;
    g_rows[0].api_create = 0;
    g_rows[0].api_fullscreen = 0;
    g_rows[0].api_surface = 0;
    g_rows[0].api_flip = 0;
    g_rows[0].api_surf_release = 0;
    g_rows[0].api_dfb_release = 0;
}

static int
parse_cycles(int argc, char **argv, int *cycles, const char **name)
{
    if (argc < 2 || !argv[1])
        return 0;

    if (!strcmp(argv[1], "init_cycle_10")) {
        *cycles = 10;
        *name = "init_cycle_10";
        return 1;
    }
    if (!strcmp(argv[1], "init_cycle_25")) {
        *cycles = 25;
        *name = "init_cycle_25";
        return 1;
    }
    if (!strcmp(argv[1], "init_cycle_50")) {
        *cycles = 50;
        *name = "init_cycle_50";
        return 1;
    }
    if (!strcmp(argv[1], "csv_self_test")) {
        *cycles = 0;
        *name = "csv_self_test";
        return 2;
    }
    if (!strcmp(argv[1], "warning_count_self_test")) {
        *cycles = 0;
        *name = "warning_count_self_test";
        return 3;
    }
    return 0;
}

int
main(int argc, char **argv)
{
    int cycles = 0;
    int i;
    int failed = 0;

    {
        int mode_kind = parse_cycles(argc, argv, &cycles, &g_mode_name);

        if (!mode_kind) {
            printf("Usage: %s init_cycle_{10|25|50}|csv_self_test|warning_count_self_test\n",
                   argv[0] ? argv[0] : "dfb_resource_stress");
            return 2;
        }
        if (mode_kind == 2) {
            fill_csv_self_test_rows();
            write_csv("cycle_metrics.csv");
            printf("STRESS: csv_self_test complete\n");
            fflush(stdout);
            return 0;
        }
        if (mode_kind == 3) {
            return run_warning_count_self_test() ? 1 : 0;
        }
    }

    if (cycles > STRESS_MAX_CYCLES)
        cycles = STRESS_MAX_CYCLES;

    g_total_cycles = cycles;
    g_vmhwm_peak = 0;

    printf("dfb_resource_stress MODE=%s cycles=%d PID=%d\n",
           g_mode_name, cycles, (int)getpid());
    fflush(stdout);

    for (i = 0; i < cycles; i++) {
        if (!run_graphics_cycle(i + 1, cycles, &g_rows[i]))
            failed++;
    }

    write_csv("cycle_metrics.csv");
    write_summary("STRESS_SUMMARY.md");

    printf("STRESS: MODE=%s exit_code=%d failed_cycles=%d\n",
           g_mode_name, failed ? 1 : 0, failed);
    fflush(stdout);

    return failed ? 1 : 0;
}