// Exercise the actual helper handshake. Never publish a notification.
#include "game-notices-cn.wh.cpp"
#include <cstdio>

int main() {
    if (!g_native.start()) {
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
    g_native.close();
    printf("WinUI companion: ready=%lu, shutdown=%lu, exit=%lu\n",
           result, stopped, code);
    return result == WAIT_OBJECT_0 && stopped == WAIT_OBJECT_0 && !code ? 0 : 2;
}
