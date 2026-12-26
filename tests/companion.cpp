// Exercise the actual helper handshake. Never publish a notification.
#include "game-notices-cn.wh.cpp"
#include <cstdio>

int main() {
    wchar_t dir[2048]{};
    auto len = GetCurrentDirectoryW(ARRAYSIZE(dir), dir);
    if (!len || len >= ARRAYSIZE(dir))
        return 4;
    auto folder = std::wstring(dir) + L"\\GameNoticesUI";
    if (!g_native.start(folder)) {
        puts("Could not launch the UI companion");
        return 1;
    }
    HANDLE handles[] = {g_native.ready, g_native.process};
    DWORD result = WaitForMultipleObjects(2, handles, FALSE, 15000);
    CloseHandle(g_native.writer);
    g_native.writer = nullptr;
    DWORD stopped = WaitForSingleObject(g_native.process, 8000);
    DWORD code = 0;
    GetExitCodeProcess(g_native.process, &code);
    // Unexpected early exits must not cause a restart loop.
    if (g_native.running() || !g_native.retryAt || g_native.start(folder))
        return 5;
    g_native.retryAt = 0;
    if (!g_native.start(folder) ||
        WaitForSingleObject(g_native.ready, 15000) != WAIT_OBJECT_0)
        return 6;
    HANDLE second = nullptr;
    if (!DuplicateHandle(GetCurrentProcess(), g_native.process, GetCurrentProcess(),
                         &second, SYNCHRONIZE, FALSE, 0))
        return 7;
    g_native.leaveGame();
    if (g_native.retryAt || WaitForSingleObject(second, 8000) != WAIT_OBJECT_0)
        return 8;
    CloseHandle(second);
    printf("WinUI companion: ready=%lu, shutdown=%lu, exit=%lu\n",
           result, stopped, code);
    return result == WAIT_OBJECT_0 && stopped == WAIT_OBJECT_0 && !code ? 0 : 2;
}
