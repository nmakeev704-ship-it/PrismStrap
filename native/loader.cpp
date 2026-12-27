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
static bool fallback=false,webReady=false;
static HWND startButton,stopButton;
static ComPtr<IStream> preview;
static HRESULT failed();
static bool closing,testing;
static int cycles=0;
static bool testFailed=false;
static wstring exe,profile;
static void removeLegacyShortcut(){
    wchar_t folder[MAX_PATH];
    if(FAILED(SHGetFolderPathW(nullptr,CSIDL_STARTUP,nullptr,0,folder)))return;
    wstring shortcut=wstring(folder)+L"\\PrismStrap.lnk";
    if(!PathFileExistsW(shortcut.c_str()))return;
    ComPtr<IShellLinkW> link;
    ComPtr<IPersistFile> file;
    if(FAILED(CoCreateInstance(__uuidof(ShellLink),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&link)))||
       FAILED(link.As(&file))||FAILED(file->Load(shortcut.c_str(),STGM_READ)))return;
    wchar_t target[MAX_PATH]={},args[256]={};
    if(link->GetPath(target,MAX_PATH,nullptr,0)==S_OK && !_wcsicmp(target,exe.c_str()) &&
       link->GetArguments(args,256)==S_OK && !wcscmp(args,L"--auto"))
        DeleteFileW(shortcut.c_str());
}


static void trace(const wstring& text){
    if(testing)std::wofstream(L".stage\\loader-test.log",ios::app)<<text<<endl;
}
static void status(int n){
    trace(L"state "+to_wstring(n));
    state=n;
    if(fallback){
        EnableWindow(startButton,n==0||n==4);
        EnableWindow(stopButton,n==1||n==2);
        InvalidateRect(window,nullptr,TRUE);
        return;
    }
    if(!webReady||!view)return;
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
    if(controller&&!fallback){
        bool visible=!IsIconic(window)&&rc.right>0&&rc.bottom>0;
        if(visible)controller->put_Bounds(rc);
        controller->put_IsVisible(visible);
    }
}
static LRESULT CALLBACK proc(HWND h,UINT m,WPARAM w,LPARAM l){
    switch(m){
    case WM_PAINT:{
        PAINTSTRUCT ps;auto dc=BeginPaint(h,&ps);
        RECT r;GetClientRect(h,&r);
        SetDCBrushColor(dc,RGB(10,15,23));FillRect(dc,&r,(HBRUSH)GetStockObject(DC_BRUSH));
        SetBkMode(dc,TRANSPARENT);SetTextColor(dc,RGB(206,229,247));
        auto font=CreateFont(-22,0,0,0,FW_SEMIBOLD,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
        auto old=SelectObject(dc,font);
        const wchar_t* labels[]={L"Готов к запуску",L"Запуск…",L"HUD запущен",L"Остановка…",L"Ошибка запуска HUD"};
        if(fallback)r.bottom-=95;
        DrawText(dc,fallback?labels[state]:L"PrismStrap  ·  Загрузка…",-1,&r,DT_CENTER|DT_VCENTER|DT_SINGLELINE);
        SelectObject(dc,old);DeleteObject(font);EndPaint(h,&ps);return 0;
    }
    case WM_COMMAND:
        if(fallback&&LOWORD(w)==101)launch();
        if(fallback&&LOWORD(w)==102)stop();
        return 0;
    case WM_TIMER:
        if(w==2){KillTimer(h,2);if(!webReady)failed();return 0;}
        if(w==3){
            KillTimer(h,3);
            if(!IsWindowVisible(h)||IsIconic(h)||!view||
               FAILED(SHCreateStreamOnFileEx(L".stage\\Page-Loader.png",STGM_CREATE|STGM_WRITE|STGM_SHARE_EXCLUSIVE,
                    FILE_ATTRIBUTE_NORMAL,TRUE,nullptr,&preview)))return failed();
            auto hr=view->CapturePreview(COREWEBVIEW2_CAPTURE_PREVIEW_IMAGE_FORMAT_PNG,preview.Get(),
                Callback<ICoreWebView2CapturePreviewCompletedHandler>([](HRESULT result)->HRESULT{
                    preview.Reset();
                    if(FAILED(result))return failed();
                    trace(L"visible launcher captured");status(state);return S_OK;
                }).Get());
            if(FAILED(hr))failed();
            return 0;
        }
        if(child){
            if(WaitForSingleObject(child,0)==WAIT_OBJECT_0){
                DWORD code=0;GetExitCodeProcess(child,&code);trace(L"child exit "+to_wstring(code));CloseHandle(child);child=nullptr;
                status(code?4:0);
                if(closing)DestroyWindow(h);
            }else if(state==1&&WaitForSingleObject(readyEvent,0)==WAIT_OBJECT_0)status(2);
        }
        return 0;
    case WM_SIZE:if(window)resize();return 0;
    case WM_CLOSE:closing=true;KillTimer(h,2);stop();return 0;
    case WM_DESTROY:PostQuitMessage(0);return 0;
    }
    return DefWindowProc(h,m,w,l);
}
static HRESULT failed(){
    if(fallback||closing)return S_OK;
    KillTimer(window,2);fallback=true;
    if(testing){testFailed=true;PostMessage(window,WM_CLOSE,0,0);return S_OK;}
    if(controller)controller->put_IsVisible(FALSE);
    SetWindowLongPtr(window,GWL_STYLE,WS_OVERLAPPED|WS_CAPTION|WS_SYSMENU|WS_MINIMIZEBOX|WS_VISIBLE|WS_CLIPCHILDREN);
    SetWindowPos(window,nullptr,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOZORDER|SWP_FRAMECHANGED);
    RECT r;GetClientRect(window,&r);
    auto button=[&](int id,int offset,const wchar_t* label){
        return CreateWindow(L"BUTTON",label,WS_CHILD|WS_VISIBLE|BS_PUSHBUTTON,r.right/2+offset,r.bottom/2,170,48,
                            window,(HMENU)(INT_PTR)id,GetModuleHandle(nullptr),nullptr);
    };
    startButton=button(101,-180,L"Запуск");stopButton=button(102,10,L"Остановить");
    SetWindowText(window,L"PrismStrap · Резервный режим");
    ShowWindow(window,SW_RESTORE);status(state);return S_OK;
}
static HRESULT browser(HRESULT hr,ICoreWebView2Controller* c){
    trace(L"controller "+to_wstring(hr));
    if(FAILED(hr)||!c)return failed();
    if(fallback||closing){c->Close();return S_OK;}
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
            if(fallback||closing)return S_OK;
            if(cmd==L"ready"&&!webReady){
                webReady=true;KillTimer(window,2);resize();
                if(testing&&GetEnvironmentVariable(L"PRISM_TEST_PREVIEWS",nullptr,0))SetTimer(window,3,650,nullptr);
                else status(state);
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
    if(fallback||closing)return S_OK;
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
    const bool legacy=mode==L"--auto";
    testing=mode==L"--test-loader";
    bool loader=testing||mode.empty()||legacy||mode==L"--updated";
    CoInitializeEx(nullptr,loader?COINIT_APARTMENTTHREADED:COINIT_MULTITHREADED);
    try{
        if(!loader)return runEngine();
        if(!testing)removeLegacyShortcut();
        if(legacy)return 0;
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
        ShowWindow(window,SW_SHOWNORMAL);
        if(!IsWindowVisible(window))ShowWindow(window,SW_RESTORE);
        UpdateWindow(window);
        SetTimer(window,2,12000,nullptr);
        if(FAILED(CreateCoreWebView2EnvironmentWithOptions(nullptr,(profile+L"\\WebView").c_str(),nullptr,
            Callback<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler>(environment).Get())))failed();
        MSG msg;
        while(GetMessage(&msg,nullptr,0,0)>0){TranslateMessage(&msg);DispatchMessage(&msg);}
        if(controller)controller->Close();
        view.Reset();controller.Reset();CoUninitialize();return testing&&(testFailed||cycles!=2)?6:0;
    }catch(const _com_error& e){OutputDebugString(e.ErrorMessage());return 2;}
    catch(...){return 1;}
}
