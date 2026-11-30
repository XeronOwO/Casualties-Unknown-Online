/* Keep the acceptance player's first visible frame behind the desktop without moving it on a timer. */
#include <windows.h>
#include <commctrl.h>
#include <shellapi.h>
#include <limits.h>
#include <stdlib.h>

static const WCHAR accepted[] = L"CUO.AcceptanceWindow";
static const WCHAR starting[] = L"CUO.AcceptanceWindow.Starting";
static const WCHAR shown[] = L"CUO.AcceptanceWindow.ShownAtBottom";
static const WCHAR steamLaunchMarker[] = L"cuo-acceptance-steam-lobby.txt";
static HHOOK createHook;
static HHOOK subclassHook;
static HMODULE self;
static HWND gameWindow;
static BOOL tiled;
static LONG left;
static LONG top;

static BOOL UnityWindowClass(LPCWSTR name)
{
    const WCHAR* separator;
    if (name == NULL || IS_INTRESOURCE(name)) {
        return FALSE;
    }
    /* Sandboxie registers the real window class as Sandbox:<box>:UnityWndClass. */
    separator = wcsncmp(name, L"Sandbox:", 8) == 0 ? wcsrchr(name, L':') : NULL;
    return wcscmp(separator != NULL ? separator + 1 : name, L"UnityWndClass") == 0;
}

static BOOL ReadCoordinate(LPCWSTR value, LONG* result)
{
    WCHAR* end;
    long parsed = wcstol(value, &end, 10);
    if (end == value || *end != L'\0' || parsed == LONG_MIN || parsed == LONG_MAX) {
        return FALSE;
    }

    *result = parsed;
    return TRUE;
}

/* Steam supplies +connect_lobby itself. Only the exact lobby armed beside this executable
   by the opt-in acceptance command may reuse the startup hook. */
static BOOL ArmedSteamLaunch(WCHAR* path, WCHAR* filename, LPCWSTR lobby)
{
    char content[21];
    DWORD size;
    size_t length = wcslen(lobby);
    size_t index;
    HANDLE marker;
    if (length == 0 || length > 20 || wcscpy_s(filename, MAX_PATH - (filename - path), steamLaunchMarker) != 0) {
        return FALSE;
    }

    marker = CreateFileW(path, GENERIC_READ,
        FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (marker == INVALID_HANDLE_VALUE) {
        return FALSE;
    }
    if (!ReadFile(marker, content, sizeof(content), &size, NULL)) {
        size = 0;
    }
    CloseHandle(marker);
    if (size != length) {
        return FALSE;
    }
    for (index = 0; index < length; index++) {
        if (lobby[index] < L'0' || lobby[index] > L'9' || lobby[index] != content[index]) {
            return FALSE;
        }
    }
    return TRUE;
}

static BOOL AcceptancePlayer(void)
{
    static int cached;
    WCHAR path[MAX_PATH];
    WCHAR* filename;
    LPWSTR* arguments;
    int count;
    int index;
    BOOL haveLeft = FALSE;
    BOOL haveTop = FALSE;

    if (cached != 0) {
        return cached > 0;
    }
    cached = -1;
    if (GetModuleFileNameW(NULL, path, ARRAYSIZE(path)) == 0) {
        return FALSE;
    }
    path[ARRAYSIZE(path) - 1] = L'\0';
    filename = wcsrchr(path, L'\\');
    if (filename == NULL || _wcsicmp(filename + 1, L"CasualtiesUnknown.exe") != 0) {
        return FALSE;
    }

    arguments = CommandLineToArgvW(GetCommandLineW(), &count);
    if (arguments == NULL) {
        return FALSE;
    }
    for (index = 1; index < count; index++) {
        if (wcscmp(arguments[index], L"-cuo-acceptance") == 0) {
            cached = 1;
        } else if (index + 1 < count && _wcsicmp(arguments[index], L"+connect_lobby") == 0) {
            if (ArmedSteamLaunch(path, filename + 1, arguments[++index])) {
                cached = 1;
            }
        } else if (index + 1 < count && wcscmp(arguments[index], L"-cuo-window-x") == 0) {
            haveLeft = ReadCoordinate(arguments[++index], &left);
        } else if (index + 1 < count && wcscmp(arguments[index], L"-cuo-window-y") == 0) {
            haveTop = ReadCoordinate(arguments[++index], &top);
        }
    }
    LocalFree(arguments);
    tiled = haveLeft && haveTop;
    return cached > 0;
}

static LRESULT CALLBACK StartupWindowProc(HWND window, UINT message, WPARAM wParam, LPARAM lParam,
    UINT_PTR subclassId, DWORD_PTR data)
{
    (void)data;
    if (message == WM_NCDESTROY || GetPropW(window, starting) == NULL) {
        if (message == WM_NCDESTROY) {
            RemovePropW(window, starting);
        }
        RemoveWindowSubclass(window, StartupWindowProc, subclassId);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    if (message == WM_WINDOWPOSCHANGING) {
        WINDOWPOS* position = (WINDOWPOS*)lParam;
        if (tiled) {
            position->x = left;
            position->y = top;
            position->flags &= ~SWP_NOMOVE;
        }
        if ((position->flags & SWP_SHOWWINDOW) != 0 && GetPropW(window, shown) == NULL) {
            position->hwndInsertAfter = HWND_BOTTOM;
            position->flags &= ~SWP_NOZORDER;
            SetPropW(window, shown, (HANDLE)(ULONG_PTR)GetTickCount64());
        } else if (position->hwndInsertAfter != HWND_BOTTOM) {
            /* Keep the first placement when Unity requests another startup raise. */
            position->flags |= SWP_NOZORDER;
        }
    }

    return DefSubclassProc(window, message, wParam, lParam);
}

static LRESULT CALLBACK InstallWindowSubclass(int code, WPARAM wParam, LPARAM lParam)
{
    if (code == HC_ACTION) {
        const CWPRETSTRUCT* message = (const CWPRETSTRUCT*)lParam;
        if (message->hwnd == gameWindow && message->message == WM_NCCREATE && message->lResult != 0) {
            HMODULE pinned;
            /* The launching host can exit before this window does. Keep its callback code mapped. */
            if (GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
                    (LPCWSTR)&StartupWindowProc, &pinned)
                && SetPropW(gameWindow, starting, (HANDLE)1)
                && SetWindowSubclass(gameWindow, StartupWindowProc, 1, 0)) {
                SetPropW(gameWindow, accepted, (HANDLE)1);
            } else {
                RemovePropW(gameWindow, starting);
            }
        }
    }

    return CallNextHookEx(subclassHook, code, wParam, lParam);
}

static LRESULT CALLBACK StartupCbt(int code, WPARAM wParam, LPARAM lParam)
{
    if (code == HCBT_CREATEWND && AcceptancePlayer()) {
        CBT_CREATEWNDW* create = (CBT_CREATEWNDW*)lParam;
        CREATESTRUCTW* info = create->lpcs;
        if ((info->style & WS_CHILD) == 0 && UnityWindowClass(info->lpszClass)) {
            gameWindow = (HWND)wParam;
            create->hwndInsertAfter = HWND_BOTTOM;
            if (tiled) {
                info->x = left;
                info->y = top;
            }
        }
    } else if (code == HCBT_ACTIVATE && gameWindow == (HWND)wParam && GetPropW(gameWindow, starting) != NULL) {
        if (!((const CBTACTIVATESTRUCT*)lParam)->fMouse) {
            return 1;
        }
        /* A deliberate click can bring the player forward during startup. */
        RemovePropW(gameWindow, starting);
    }

    return CallNextHookEx(createHook, code, wParam, lParam);
}

__declspec(dllexport) void __stdcall QuietRemove(void)
{
    if (createHook != NULL) {
        UnhookWindowsHookEx(createHook);
        createHook = NULL;
    }
    if (subclassHook != NULL) {
        UnhookWindowsHookEx(subclassHook);
        subclassHook = NULL;
    }
}

__declspec(dllexport) BOOL __stdcall QuietInstall(void)
{
    createHook = SetWindowsHookExW(WH_CBT, StartupCbt, self, 0);
    subclassHook = SetWindowsHookExW(WH_CALLWNDPROCRET, InstallWindowSubclass, self, 0);
    if (createHook != NULL && subclassHook != NULL) {
        return TRUE;
    }
    QuietRemove();
    return FALSE;
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        self = instance;
        DisableThreadLibraryCalls(instance);
    }
    return TRUE;
}
