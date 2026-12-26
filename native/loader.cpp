#include <windows.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <dwmapi.h>
#include <wrl.h>
#include <WebView2.h>
#include <string>
#include <filesystem>
#include <fstream>
#include <comdef.h>
using namespace Microsoft::WRL;
using namespace std;
namespace fs=std::filesystem;
int runEngine();
static HWND window;
static HANDLE child,stopEvent,readyEvent;
static ComPtr<ICoreWebView2Controller> controller;
static ComPtr<ICoreWebView2> view;
static int state;
static bool closing,autoStart,testing;
static int cycles=0;
static bool testFailed=false;
static wstring exe,profile;

static void trace(const wstring& text){
    if(testing)std::wofstream(L".stage\\loader-test.log",ios::app)<<text<<endl;
}
static void status(int n){
    trace(L"state "+to_wstring(n));
    state=n;
    if(!view)return;
    if(testing&&n==2)cycles++;
    if(testing&&n==4)testFailed=true;
    if(testing&&(n==4||(n==0&&cycles==2))){
        PostMessage(window,WM_CLOSE,0,0);return;
    }
    view->PostWebMessageAsString(((testing?L"test-":L"")+to_wstring(n)).c_str());
}
static void launch(){
    if(child||closing)return;
    ResetEvent(stopEvent);ResetEvent(readyEvent);
    STARTUPINFO si{sizeof(si)};PROCESS_INFORMATION pi{};
    auto cmd=L"\""+exe+L"\" --hud "+to_wstring(GetCurrentProcessId());
    if(!CreateProcess(exe.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,nullptr,&si,&pi)){status(4);return;}
    child=pi.hProcess;CloseHandle(pi.hThread);status(1);
}
static void stop(){
    if(child){SetEvent(stopEvent);status(3);}
    else if(closing)DestroyWindow(window);
}
static void resize(){
    RECT rc;GetClientRect(window,&rc);
    if(controller)controller->put_Bounds(rc);
}
static LRESULT CALLBACK proc(HWND h,UINT m,WPARAM w,LPARAM l){
    switch(m){
    case WM_TIMER:
        if(child){
            if(WaitForSingleObject(child,0)==WAIT_OBJECT_0){
                DWORD code=0;GetExitCodeProcess(child,&code);trace(L"child exit "+to_wstring(code));CloseHandle(child);child=nullptr;
                status(code?4:0);
                if(closing)DestroyWindow(h);
            }else if(state==1&&WaitForSingleObject(readyEvent,0)==WAIT_OBJECT_0)status(2);
        }
        return 0;
    case WM_SIZE:resize();return 0;
    case WM_CLOSE:closing=true;stop();return 0;
    case WM_DESTROY:PostQuitMessage(0);return 0;
    }
    return DefWindowProc(h,m,w,l);
}
static HRESULT failed(){
    if(!testing)MessageBox(window,L"Установите Microsoft Edge WebView2 Runtime и повторите запуск.",L"PrismStrap",MB_ICONERROR);
    PostMessage(window,WM_CLOSE,0,0);return S_OK;
}
static HRESULT browser(HRESULT hr,ICoreWebView2Controller* c){
    trace(L"controller "+to_wstring(hr));
    if(FAILED(hr)||!c)return failed();
    controller=c;
    if(FAILED(c->get_CoreWebView2(&view)))return failed();
    ComPtr<ICoreWebView2Settings> settings;
    view->get_Settings(&settings);
    settings->put_AreDevToolsEnabled(FALSE);settings->put_AreDefaultContextMenusEnabled(FALSE);
    settings->put_IsZoomControlEnabled(FALSE);settings->put_AreHostObjectsAllowed(FALSE);
    EventRegistrationToken token{};
    view->add_NavigationCompleted(Callback<ICoreWebView2NavigationCompletedEventHandler>(
        [](ICoreWebView2*,ICoreWebView2NavigationCompletedEventArgs* a)->HRESULT{
            BOOL success=FALSE;a->get_IsSuccess(&success);
            trace(success?L"navigated":L"navigation failed");
            if(!success)return failed();
            return S_OK;
        }).Get(),&token);
    view->add_NavigationStarting(Callback<ICoreWebView2NavigationStartingEventHandler>(
        [](ICoreWebView2*,ICoreWebView2NavigationStartingEventArgs* a)->HRESULT{
            // The first navigation is our embedded NavigateToString document.
            // WebView2 can expose a data URI here even when Source is about:blank.
            static bool loaded=false;
            if(loaded)a->put_Cancel(TRUE);
            loaded=true;return S_OK;
        }).Get(),&token);
    view->add_WebMessageReceived(Callback<ICoreWebView2WebMessageReceivedEventHandler>(
        [](ICoreWebView2*,ICoreWebView2WebMessageReceivedEventArgs* a)->HRESULT{
            LPWSTR message=nullptr;if(FAILED(a->TryGetWebMessageAsString(&message)))return S_OK;
            wstring cmd(message);CoTaskMemFree(message);trace(cmd);
            if(cmd==L"ready"){
                ShowWindow(window,autoStart?SW_SHOWMINNOACTIVE:SW_SHOW);
                if(autoStart)launch();else status(state);
            }else if(cmd==L"start")launch();
            else if(cmd==L"stop")stop();
            else if(cmd==L"quit")PostMessage(window,WM_CLOSE,0,0);
            else if(cmd==L"min")ShowWindow(window,SW_MINIMIZE);
            else if(cmd==L"drag"){ReleaseCapture();PostMessage(window,WM_NCLBUTTONDOWN,HTCAPTION,0);}
            return S_OK;
        }).Get(),&token);
    resize();
    auto r=FindResource(nullptr,MAKEINTRESOURCE(102),RT_RCDATA);
    auto bytes=(const char*)LockResource(LoadResource(nullptr,r));
    int n=SizeofResource(nullptr,r);
    wstring html(n,0);html.resize(MultiByteToWideChar(CP_UTF8,0,bytes,n,html.data(),n));
    if(FAILED(view->NavigateToString(html.c_str())))return failed();
    return S_OK;
}
static HRESULT environment(HRESULT hr,ICoreWebView2Environment* env){
    trace(L"environment "+to_wstring(hr));
    if(FAILED(hr)||!env||FAILED(env->CreateCoreWebView2Controller(window,Callback<ICoreWebView2CreateCoreWebView2ControllerCompletedHandler>(browser).Get())))return failed();
    return S_OK;
}
int WINAPI wWinMain(HINSTANCE instance,HINSTANCE,LPWSTR,int){
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    wchar_t file[32768];GetModuleFileName(nullptr,file,32768);exe=file;
    int argc=0;
    auto argv=CommandLineToArgvW(GetCommandLineW(),&argc);
    if(!argv)return 1;
    const wstring mode=argc>1?argv[1]:L"";
    LocalFree(argv);
    autoStart=mode==L"--auto";
    testing=mode==L"--test-loader";
    bool loader=testing||mode.empty()||autoStart||mode==L"--updated";
    CoInitializeEx(nullptr,loader?COINIT_APARTMENTTHREADED:COINIT_MULTITHREADED);
    try{
        if(!loader)return runEngine();
        HANDLE lock=CreateMutex(nullptr,FALSE,L"Local\\PrismStrap.Launcher");
        if(!lock||GetLastError()==ERROR_ALREADY_EXISTS){
            if(testing)return 5;
            HWND other=FindWindow(L"PrismLauncher",nullptr);
            if(other){ShowWindow(other,SW_RESTORE);SetForegroundWindow(other);}return 0;
        }
        PWSTR path=nullptr;
        if(FAILED(SHGetKnownFolderPath(FOLDERID_LocalAppData,0,nullptr,&path)))return 1;
        profile=wstring(path)+L"\\PrismStrap";CoTaskMemFree(path);
        fs::create_directories(profile);
        if(mode.empty()&&fs::exists(profile+L"\\auto-update.txt")&&runEngine()==10)return 0;
        auto id=to_wstring(GetCurrentProcessId());
        stopEvent=CreateEvent(nullptr,TRUE,FALSE,(L"Local\\PrismStop."+id).c_str());
        readyEvent=CreateEvent(nullptr,TRUE,FALSE,(L"Local\\PrismReady."+id).c_str());
        if(!stopEvent||!readyEvent)return 1;
        WNDCLASS wc{};wc.lpfnWndProc=proc;wc.hInstance=instance;wc.lpszClassName=L"PrismLauncher";
        wc.hIcon=LoadIcon(instance,MAKEINTRESOURCE(1));wc.hCursor=LoadCursor(nullptr,IDC_ARROW);
        RegisterClass(&wc);
        RECT area;SystemParametersInfo(SPI_GETWORKAREA,0,&area,0);
        int width=MulDiv(690,GetDpiForSystem(),96),height=MulDiv(470,GetDpiForSystem(),96);
        window=CreateWindow(wc.lpszClassName,L"PrismStrap",WS_POPUP|WS_MINIMIZEBOX|WS_SYSMENU,
            (area.right+area.left-width)/2,(area.bottom+area.top-height)/2,width,height,nullptr,nullptr,instance,nullptr);
        if(!window)return 1;
        DWORD corners=2;DwmSetWindowAttribute(window,33,&corners,sizeof(corners));
        SetTimer(window,1,120,nullptr);
        trace(L"window");
        if(testing)ShowWindow(window,SW_SHOWNOACTIVATE);
        if(FAILED(CreateCoreWebView2EnvironmentWithOptions(nullptr,(profile+L"\\WebView").c_str(),nullptr,
            Callback<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler>(environment).Get())))failed();
        MSG msg;
        while(GetMessage(&msg,nullptr,0,0)>0){TranslateMessage(&msg);DispatchMessage(&msg);}
        if(controller)controller->Close();
        view.Reset();controller.Reset();CoUninitialize();return testing&&(testFailed||cycles!=2)?6:0;
    }catch(const _com_error& e){OutputDebugString(e.ErrorMessage());return 2;}
    catch(...){return 1;}
}
