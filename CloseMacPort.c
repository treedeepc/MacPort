#define _WIN32_WINNT 0x0601
#include <windows.h>
#include <restartmanager.h>
#include <tlhelp32.h>
#include <wchar.h>

static WCHAR target[MAX_PATH], reader[MAX_PATH];
static int failed;

static BOOL sameImage(HANDLE process, LPCWSTR expected) {
    WCHAR path[32768];
    DWORD n = ARRAYSIZE(path);
    return QueryFullProcessImageNameW(process, 0, path, &n) && !_wcsicmp(path, expected);
}

// Older versions have no setup message. Ask Windows to close just the GUI
// process, allowing WPF SessionEnding and Closed to release the filesystem.
static BOOL legacyExit(HANDLE process, DWORD pid) {
    RM_UNIQUE_PROCESS app = {0};
    FILETIME exitTime, kernel, user;
    DWORD session;
    WCHAR key[CCH_RM_SESSION_KEY + 1] = {0};
    app.dwProcessId = pid;
    if (!GetProcessTimes(process, &app.ProcessStartTime, &exitTime, &kernel, &user) ||
        RmStartSession(&session, 0, key)) return FALSE;
    DWORD error = RmRegisterResources(session, 0, NULL, 1, &app, 0, NULL);
    if (!error) error = RmShutdown(session, 0, NULL);
    RmEndSession(session);
    return !error;
}

static BOOL CALLBACK closeWindow(HWND hwnd, LPARAM unused) {
    WCHAR cls[256], title[128];
    DWORD pid;
    if (!GetClassNameW(hwnd, cls, ARRAYSIZE(cls)) || wcsncmp(cls, L"HwndWrapper[", 12) ||
        !GetWindowTextW(hwnd, title, ARRAYSIZE(title)) || wcsncmp(title, L"MacPort ", 8)) return TRUE;
    GetWindowThreadProcessId(hwnd, &pid);
    HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, pid);
    if (!process) return TRUE;
    if (sameImage(process, target)) {
        DWORD_PTR response = 0;
        UINT msg = RegisterWindowMessageW(L"TreeDeep.MacPort.PrepareUpgrade.1");
        if (!msg || !IsWindowEnabled(hwnd) ||
            !SendMessageTimeoutW(hwnd, msg, 0, 0, SMTO_ABORTIFHUNG | SMTO_BLOCK, 5000, &response) ||
            (response == 0 ? !legacyExit(process, pid) : response != 1) ||
            WaitForSingleObject(process, 15000) != WAIT_OBJECT_0) failed = 1;
    }
    CloseHandle(process);
    return TRUE;
}

static BOOL running(void) {
    HANDLE list = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (list == INVALID_HANDLE_VALUE) return TRUE;
    PROCESSENTRY32W entry = { sizeof(entry) };
    BOOL found = FALSE;
    for (BOOL more = Process32FirstW(list, &entry); more; more = Process32NextW(list, &entry)) {
        if (_wcsicmp(entry.szExeFile,L"MacPort.exe") && _wcsicmp(entry.szExeFile,L"MacPortReader.exe")) continue;
        HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, entry.th32ProcessID);
        if (!p) continue;
        found = sameImage(p, target) || sameImage(p, reader);
        CloseHandle(p);
        if (found) break;
    }
    CloseHandle(list);
    return found;
}

int WINAPI wWinMain(HINSTANCE h, HINSTANCE prev, LPWSTR args, int show) {
    if (__argc != 2 || wcslen(__wargv[1]) > MAX_PATH - 24) return 2;
    swprintf(target, MAX_PATH, L"%ls\\MacPort.exe", __wargv[1]);
    swprintf(reader, MAX_PATH, L"%ls\\MacPortReader.exe", __wargv[1]);
    if (!EnumWindows(closeWindow, 0) || failed) return 1;
    for (int i=0; i<30; ++i) {
        if (!running()) return 0;
        Sleep(100);
    }
    return 1;
}
