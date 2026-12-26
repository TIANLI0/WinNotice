// Standalone branch test. No hooks, no simulated input. Transparent test window and injected foreground selection.
#include <windows.h>
static HWND selected=nullptr;
static HWND SimulatedForeground(){return selected;}
static DWORD SimulatedExplorerPID(){return 0;}
#define GetForegroundWindow SimulatedForeground
#define GetCurrentProcessId SimulatedExplorerPID
#include "game-notices-cn.wh.cpp"
#undef GetForegroundWindow
#undef GetCurrentProcessId
#include <cstdio>
#define CHECK(b) do { if(!(b)){printf("failed line %d\n",__LINE__);++failed;}else ++passed; }while(0)
int main(){
    int failed=0,passed=0;
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    int w=GetSystemMetrics(SM_CXSCREEN),h=GetSystemMetrics(SM_CYSCREEN);
    HWND window=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TRANSPARENT|WS_EX_LAYERED|WS_EX_TOOLWINDOW,L"Static",L"",WS_POPUP,0,0,w,h,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    if(!window)return 1;
    SetLayeredWindowAttributes(window,0,0,LWA_ALPHA);
    auto before=GetForegroundWindow();
    ShowWindow(window,SW_SHOWNOACTIVATE);
    selected=window;
    HMONITOR monitor=MonitorFromWindow(window,MONITOR_DEFAULTTONEAREST);
    CHECK(CoversScreen(window,monitor));
    bool candidate=true;
    g_overlay.extra=L"UnrelatedGame.exe";
    CHECK(OverlayMonitor(&candidate)==nullptr && !candidate);
    CHECK(NextWait(false,false)==INFINITE);
    CHECK(NextWait(true,true)==120);
    CHECK(NextWait(true,false)==350);
    g_foregroundChanged=false;
    ForegroundEvent(nullptr,EVENT_SYSTEM_FOREGROUND,window,0,0,0,0);
    CHECK(g_foregroundChanged);
    CHECK(CompanionDirectory().ends_with(L"\\WinNotice\\GameNoticesUI"));
    CHECK(OverlayMonitor()==nullptr);
    WCHAR path[2048]{};
    GetModuleFileNameW(nullptr,path,ARRAYSIZE(path));
    g_overlay.extra=wcsrchr(path,L'\\')+1;
    CHECK(OverlayMonitor()==monitor);
    SetWindowPos(window,nullptr,40,40,w-160,h-260,SWP_NOZORDER|SWP_NOACTIVATE);
    CHECK(!CoversScreen(window,monitor));
    CHECK(OverlayMonitor(&candidate)==nullptr && candidate);
    CHECK(OverlayMonitor()==nullptr);
    SetWindowPos(window,nullptr,0,0,w,h-60,SWP_NOZORDER|SWP_NOACTIVATE);
    CHECK(OverlayMonitor()==nullptr);
    SetWindowPos(window,nullptr,0,0,w,h,SWP_NOZORDER|SWP_NOACTIVATE);
    CHECK(OverlayMonitor()==monitor);
    g_overlay.mode=L"never";
    CHECK(OverlayMonitor()==nullptr);
    g_overlay.mode=L"auto";g_overlay.extra.clear();
    g_overlay.gamePaths={path};
    CHECK(OverlayMonitor()==monitor);
    ShowWindow(window,SW_HIDE);
    CHECK(!OverlayMonitor());
    DestroyWindow(window);
    CHECK(GetForegroundWindow()==before);
    printf("%d checks passed, %d failed\n",passed,failed);
    return failed>0;
}
