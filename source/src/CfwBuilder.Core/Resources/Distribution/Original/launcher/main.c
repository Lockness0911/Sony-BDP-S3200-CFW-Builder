#include <stdio.h>
#include <unistd.h>
#include <signal.h>
#include <errno.h>

#include "apps.h"
#include "graphics.h"
#include "input.h"
#include "filebrowser.h"
#include "browser_session.h"
#include "storage.h"
#include "lifecycle.h"
#include "system_screens.h"
#include "hb_release_identity.h"

static volatile sig_atomic_t stop_requested = 0;
static HBBrowserSession browser;

static void request_stop(int sig)
{
    (void)sig;
    stop_requested = 1;
}

static void HB_InputDiagStep(const char *step, DFBResult code)
{
    printf("Homebrew input: %s: %d\n", step, (int)code);
    fflush(stdout);
}

static void HB_LogSubmenu(
    const char *event,
    int screen)
{
    printf("Homebrew submenu: %s (screen=%d)\n", event, screen);
    fflush(stdout);
}

static void HB_ReleaseInputDiag(
    const char *resource,
    DirectResult code,
    int *cleanup_errors)
{
    printf("Homebrew input cleanup: %s release: %d\n",
           resource, (int)code);
    fflush(stdout);

    if (code != DR_OK && cleanup_errors)
        (*cleanup_errors)++;
}

int main(int argc, char **argv)
{
    HBGraphics graphics = {0};
    IDirectFBEventBuffer *events = NULL;
    DFBInputEvent event;
    DFBResult result;
    HBInput input;

    int selected = 0;
    int redraw = 1;
    int running = 1;
    int session_rc = HB_EXIT_ERROR;
    int requested_action = HB_EXIT_HOME;
    int active_screen = 0;
    int util_hub_sel = 0;
    int diag_sel = 0;
    int stress_sel = 0;
    int browser_error = 0;
    int settings_usb_state = -1;
    unsigned int last_key = 0;
    unsigned int key_count = 0;
    int usb_check_counter = 0;
    int usb_gone_streak = 0;
    int browser_result;

    int graphics_failed = 0;
    int render_failed = 0;
    int input_failed = 0;
    int session_ready = 0;
    int cleanup_errors = 0;

    if (HB_LoadReleaseIdentity() != 0)
        fprintf(stderr, "Homebrew: release identity unavailable\n");

    printf("%s\n", HB_NAME);
    printf("Version: %s\n", HB_ReleaseVersion());
    printf("Firmware target: %s\n", HB_ReleaseFirmware());
    printf("Application build: %s\n", HB_ReleaseBuild());
    printf("Developer: %s\n", HB_DEVELOPER);
    fflush(stdout);

    if (signal(SIGTERM, request_stop) == SIG_ERR ||
        signal(SIGINT, request_stop) == SIG_ERR) {
        fprintf(stderr,
                "Homebrew: signal handler setup failed\n");
        fflush(stderr);
        session_rc = HB_EXIT_ERROR;
        goto cleanup;
    }

    result = HB_GraphicsInit(&graphics, &argc, &argv);

    if (result != DFB_OK) {
        DirectFBError("Graphics initialization", result);
        graphics_failed = 1;
        goto cleanup;
    }

    printf("Homebrew graphics: initialization complete\n");
    printf("Display: %dx%d\n",
           graphics.width, graphics.height);
    fflush(stdout);

    printf("Homebrew render: before first menu frame\n");
    fflush(stdout);

    result = HB_DrawMenu(&graphics, selected);

    if (result != DFB_OK) {
        DirectFBError("First menu frame", result);
        render_failed = 1;
        goto cleanup;
    }

    printf("Homebrew render: first menu frame complete\n");
    fflush(stdout);

    redraw = 0;

    printf("Homebrew input: before CreateInputEventBuffer\n");
    fflush(stdout);

    result = graphics.dfb->CreateInputEventBuffer(
        graphics.dfb,
        DICAPS_KEYS,
        DFB_FALSE,
        &events
    );

    HB_InputDiagStep("CreateInputEventBuffer", result);

    if (result != DFB_OK) {
        DirectFBError("Input initialization", result);
        input_failed = 1;
        goto cleanup;
    }

    printf("Homebrew input: initialization complete\n");
    fflush(stdout);

    session_ready = 1;
    session_rc = HB_EXIT_HOME;

    (void)HB_USBRefresh();
    (void)HB_USBDataRootReady();

    while (running && !stop_requested) {

        HB_NotifyHealth();

        if (active_screen == 1) {
            int usb_now;

            (void)HB_USBRefresh();
            usb_now = HB_USBAvailable();

            if (usb_now != settings_usb_state) {
                settings_usb_state = usb_now;
                redraw = 1;
            }
        }

        if ((browser.active || active_screen == 3) &&
            ++usb_check_counter >= 10) {

            usb_check_counter = 0;

            (void)HB_USBRefresh();

            if (browser.active) {
                if (!HB_USBAvailable()) {
                    usb_gone_streak++;
                    if (usb_gone_streak >= 3) {
                        HB_BrowserClose(&browser);
                        HB_USBInvalidate();
                        printf("USB: storage disconnected — mount cache invalidated\n");
                        fflush(stdout);
                        browser_error = -ENODEV;
                        active_screen = 3;
                        usb_gone_streak = 0;
                        redraw = 1;
                    }
                } else {
                    usb_gone_streak = 0;
                }
            }
        }

        if (redraw) {
            if (browser.active) {
                result = HB_DrawFileBrowser(
                    &graphics,
                    &browser.list,
                    browser.path);
            } else if (active_screen == 3) {
                result = HB_DrawBrowserError(
                    &graphics, browser_error);
            } else if (active_screen == 1) {
                result = HB_DrawSettings(&graphics);
            } else if (active_screen == 2) {
                result = HB_DrawUtilitiesHub(
                    &graphics, util_hub_sel);
            } else if (active_screen == 4) {
                result = HB_DrawDiagnosticsMenu(
                    &graphics, diag_sel);
            } else if (active_screen == 6) {
                result = HB_DrawStressMenu(
                    &graphics, stress_sel);
            } else if (active_screen == 5) {
                result = HB_DrawUtilitiesRemote(
                    &graphics, last_key, key_count);
            } else {
                result = HB_DrawMenu(
                    &graphics, selected);
            }

            if (result != DFB_OK) {
                DirectFBError("Menu rendering", result);
                render_failed = 1;
                goto cleanup;
            }

            redraw = 0;
        }

        while (!stop_requested && running &&
               events->GetEvent(
                   events,
                   DFB_EVENT(&event)) == DFB_OK) {

            if (event.type != DIET_KEYPRESS)
                continue;

            input = HB_MapInput(event.key_symbol);

            if (active_screen != 0) {

                if (active_screen == 5) {
                    last_key =
                        (unsigned int)event.key_symbol;
                    key_count++;
                }

                if (input == HB_INPUT_BACK) {
                    if (active_screen == 5) {
                        HB_LogSubmenu("exit remote test", active_screen);
                        active_screen = 2;
                    } else if (active_screen == 6) {
                        HB_LogSubmenu("exit stress menu", active_screen);
                        active_screen = 4;
                    } else if (active_screen == 4) {
                        HB_LogSubmenu("exit diagnostics", active_screen);
                        active_screen = 2;
                    } else {
                        HB_LogSubmenu("exit", active_screen);
                        active_screen = 0;
                    }
                    redraw = 1;
                } else if (active_screen == 3) {
                    if (input == HB_INPUT_SELECT) {
                        printf("USB: retry requested — rescanning storage\n");
                        fflush(stdout);
                        (void)HB_USBRefresh();
                        usb_gone_streak = 0;
                        browser_result =
                            HB_BrowserOpen(&browser);

                        if (browser_result == 0) {
                            const char *mp = HB_USBMountPath();

                            if (mp && HB_USBAvailable()) {
                                printf(
                                    "USB: reconnect successful — "
                                    "writable mount %s\n",
                                    mp);
                            } else {
                                printf(
                                    "USB: directory opened but "
                                    "storage probe inconclusive\n");
                            }
                            fflush(stdout);
                            active_screen = 0;
                            browser_error = 0;
                            usb_check_counter = 0;
                        } else {
                            printf(
                                "USB: retry failed — refresh error %d\n",
                                browser_result);
                            fflush(stdout);
                            browser_error = browser_result;
                        }

                        redraw = 1;
                    }
                } else if (active_screen == 2) {
                    if (input == HB_INPUT_UP) {
                        util_hub_sel =
                            (util_hub_sel + 1) % 2;
                        redraw = 1;
                    } else if (input == HB_INPUT_DOWN) {
                        util_hub_sel =
                            (util_hub_sel + 1) % 2;
                        redraw = 1;
                    } else if (input == HB_INPUT_SELECT) {
                        if (util_hub_sel == 0) {
                            last_key = 0;
                            key_count = 0;
                            active_screen = 5;
                            HB_LogSubmenu(
                                "enter remote test", active_screen);
                        } else {
                            diag_sel = 0;
                            active_screen = 4;
                            HB_LogSubmenu(
                                "enter diagnostics", active_screen);
                        }
                        redraw = 1;
                    }
                } else if (active_screen == 4) {
                    if (input == HB_INPUT_UP) {
                        diag_sel =
                            (diag_sel + HB_DIAG_ITEM_COUNT - 1)
                            % HB_DIAG_ITEM_COUNT;
                        redraw = 1;
                    } else if (input == HB_INPUT_DOWN) {
                        diag_sel =
                            (diag_sel + 1) % HB_DIAG_ITEM_COUNT;
                        redraw = 1;
                    } else if (input == HB_INPUT_SELECT) {
                        if (diag_sel == 0) {
                            printf("Diagnostics: DFB shutdown matrix (5 modes)\n");
                            fflush(stdout);
                            requested_action = HB_EXIT_DFB_MATRIX;
                            running = 0;
                        } else if (diag_sel == 1) {
                            printf("Diagnostics: DFB init and resource probes\n");
                            fflush(stdout);
                            requested_action = HB_EXIT_DFB_PROBES;
                            running = 0;
                        } else {
                            stress_sel = 0;
                            active_screen = 6;
                            HB_LogSubmenu("enter stress tests", active_screen);
                            redraw = 1;
                        }
                    }
                } else if (active_screen == 6) {
                    if (input == HB_INPUT_UP) {
                        stress_sel =
                            (stress_sel + HB_STRESS_ITEM_COUNT - 1)
                            % HB_STRESS_ITEM_COUNT;
                        redraw = 1;
                    } else if (input == HB_INPUT_DOWN) {
                        stress_sel =
                            (stress_sel + 1) % HB_STRESS_ITEM_COUNT;
                        redraw = 1;
                    } else if (input == HB_INPUT_SELECT) {
                        if (stress_sel == 0) {
                            requested_action = HB_EXIT_DFB_STRESS_10;
                            running = 0;
                        } else if (stress_sel == 1) {
                            requested_action = HB_EXIT_DFB_STRESS_25;
                            running = 0;
                        } else {
                            requested_action = HB_EXIT_DFB_STRESS_50;
                            running = 0;
                        }
                        printf("Diagnostics: resource stress selection %d\n",
                               stress_sel);
                        fflush(stdout);
                    }
                } else if (active_screen == 5) {
                    redraw = 1;
                } else if (input == HB_INPUT_SELECT) {
                    redraw = 1;
                }
                continue;
            }

            if (browser.active) {

                browser_result = 0;

                switch (input) {
                    case HB_INPUT_UP:
                        HB_FileBrowserMove(
                            &browser.list, -1);
                        redraw = 1;
                        break;

                    case HB_INPUT_DOWN:
                        HB_FileBrowserMove(
                            &browser.list, 1);
                        redraw = 1;
                        break;

                    case HB_INPUT_SELECT:
                        browser_result =
                            HB_BrowserEnter(&browser);
                        redraw = 1;
                        break;

                    case HB_INPUT_BACK:
                        browser_result =
                            HB_BrowserBack(&browser);
                        redraw = 1;
                        break;

                    default:
                        break;
                }

                if (browser_result != 0) {
                    printf("Browser error: %d\n",
                           browser_result);
                    fflush(stdout);
                    HB_BrowserClose(&browser);
                    browser_error = browser_result;
                    active_screen = 3;
                    redraw = 1;
                }

                continue;
            }

            switch (input) {
                case HB_INPUT_UP:
                    selected =
                        (selected + HB_APP_COUNT - 1)
                        % HB_APP_COUNT;
                    redraw = 1;
                    break;

                case HB_INPUT_DOWN:
                    selected =
                        (selected + 1)
                        % HB_APP_COUNT;
                    redraw = 1;
                    break;

                case HB_INPUT_SELECT:
                    printf("Selected: %s\n",
                           hb_apps[selected].name);
                    fflush(stdout);

                    if (hb_apps[selected].id ==
                        HB_APP_EXIT) {

                        requested_action = HB_EXIT_HOME;
                        running = 0;

                    } else if (hb_apps[selected].id ==
                               HB_APP_SETTINGS) {

                        active_screen = 1;
                        settings_usb_state = HB_USBAvailable();
                        HB_LogSubmenu("enter settings", active_screen);
                        redraw = 1;

                    } else if (hb_apps[selected].id ==
                               HB_APP_UTILITIES) {

                        active_screen = 2;
                        util_hub_sel = 0;
                        last_key = 0;
                        key_count = 0;
                        HB_LogSubmenu("enter utilities", active_screen);
                        redraw = 1;

                    } else if (hb_apps[selected].id ==
                               HB_APP_GAMES) {

                        requested_action = HB_EXIT_DOOM;
                        running = 0;

                    } else if (hb_apps[selected].id ==
                               HB_APP_DISC) {

                        requested_action = HB_EXIT_DISC;
                        running = 0;

                    } else if (hb_apps[selected].id ==
                               HB_APP_FILES) {

                        (void)HB_USBRefresh();
                        usb_gone_streak = 0;
                        browser_result =
                            HB_BrowserOpen(&browser);

                        if (browser_result != 0) {
                            printf("USB browser error: %d\n",
                                   browser_result);
                            fflush(stdout);
                            browser_error = browser_result;
                            active_screen = 3;
                            HB_LogSubmenu(
                                "enter file manager error",
                                active_screen);
                        } else {
                            HB_LogSubmenu(
                                "enter file manager",
                                active_screen);
                            (void)HB_USBDataRootReady();
                        }

                        usb_check_counter = 0;
                        redraw = 1;
                    }

                    break;

                case HB_INPUT_BACK:
                    running = 0;
                    break;

                default:
                    break;
            }
        }

        usleep(20000);
    }

    if (stop_requested)
        session_rc = HB_EXIT_HOME;
    else
        session_rc = requested_action;

cleanup:

    HB_BrowserClose(&browser);

    if (events) {
        HB_ReleaseInputDiag(
            "input event buffer",
            events->Release(events),
            &cleanup_errors);
        events = NULL;
    }

    if (graphics.dfb || graphics.primary) {
        if (HB_GraphicsCleanup(&graphics, &cleanup_errors)
                != DFB_OK) {
            fprintf(stderr,
                    "Homebrew graphics cleanup reported "
                    "errors\n");
            fflush(stderr);
        }
    }

    if (graphics_failed || render_failed || input_failed) {
        session_rc = HB_EXIT_ERROR;
    } else if (!session_ready) {
        session_rc = HB_EXIT_ERROR;
    }

    printf("Homebrew session exit code: %d\n", session_rc);

    if (cleanup_errors > 0) {
        fprintf(stderr,
                "Homebrew cleanup error count: %d "
                "(session exit %d)\n",
                cleanup_errors, session_rc);
        fflush(stderr);
    } else if (session_ready) {
        printf("Homebrew cleanup complete\n");
        fflush(stdout);
    }

    printf("Homebrew launcher exit code: %d\n", session_rc);
    fflush(stdout);

    return session_rc;
}