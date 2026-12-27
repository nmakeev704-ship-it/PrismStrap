#include "ui.h"
#include <dcomp.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <wincodec.h>
#include <wrl/client.h>
#include <backends/imgui_impl_win32.h>
#include <backends/imgui_impl_dx11.h>
#include <stdexcept>
#include <memory>
#include <future>
#include <fstream>
#include <filesystem>
using Microsoft::WRL::ComPtr;
extern IMGUI_IMPL_API LRESULT ImGui_ImplWin32_WndProcHandler(HWND,UINT,WPARAM,LPARAM);
static bool quit=false;
static LRESULT CALLBACK procedure(HWND h,UINT m,WPARAM w,LPARAM l){
    if(m==WM_CLOSE){quit=true;return 0;}
    if(GetWindowLong(h,GWL_EXSTYLE)&WS_EX_TRANSPARENT){
        if(m==WM_NCHITTEST)return HTTRANSPARENT;
        if(m==WM_MOUSEACTIVATE)return MA_NOACTIVATE;
        if(m==WM_SETCURSOR)return TRUE;
        if(m>=WM_MOUSEFIRST&&m<=WM_MOUSELAST)return 0;
    }
    if(ImGui_ImplWin32_WndProcHandler(h,m,w,l))return 1;
    return DefWindowProc(h,m,w,l);
}
static void check(HRESULT hr){
    if(FAILED(hr))throw std::runtime_error("Graphics HRESULT "+std::to_string(hr));
}
#include "snapshot.h"
class Overlay {
    HWND h=nullptr;
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> context;
    ComPtr<IDXGISwapChain1> chain;
    ComPtr<ID3D11RenderTargetView> target;
    ComPtr<IDCompositionDevice> compositor;
    ComPtr<IDCompositionTarget> surface;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<ID3D11ShaderResourceView> logo;
    int width=0,height=0,x=0,y=0;
    bool active=false,shown=false;
    Interface ui;
    void image(){
        auto r=FindResource(nullptr,MAKEINTRESOURCE(103),RT_RCDATA);
        auto p=(BYTE*)LockResource(LoadResource(nullptr,r));
        ComPtr<IWICImagingFactory> factory;
        check(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory)));
        ComPtr<IWICStream> bytes;
        check(factory->CreateStream(&bytes));
        check(bytes->InitializeFromMemory(p,SizeofResource(nullptr,r)));
        ComPtr<IWICBitmapDecoder> decoder;
        check(factory->CreateDecoderFromStream(bytes.Get(),nullptr,WICDecodeMetadataCacheOnLoad,&decoder));
        ComPtr<IWICBitmapFrameDecode> frame;
        check(decoder->GetFrame(0,&frame));
        ComPtr<IWICBitmapScaler> scaler;
        check(factory->CreateBitmapScaler(&scaler));
        check(scaler->Initialize(frame.Get(),168,98,WICBitmapInterpolationModeFant));
        ComPtr<IWICFormatConverter> convert;
        check(factory->CreateFormatConverter(&convert));
        check(convert->Initialize(scaler.Get(),GUID_WICPixelFormat32bppRGBA,WICBitmapDitherTypeNone,nullptr,0,WICBitmapPaletteTypeCustom));
        std::vector<BYTE> pixels(168*98*4);
        check(convert->CopyPixels(nullptr,168*4,(UINT)pixels.size(),pixels.data()));
        D3D11_TEXTURE2D_DESC d{};d.Width=168;d.Height=98;d.ArraySize=d.MipLevels=d.SampleDesc.Count=1;
        d.Format=DXGI_FORMAT_R8G8B8A8_UNORM;d.BindFlags=D3D11_BIND_SHADER_RESOURCE;
        D3D11_SUBRESOURCE_DATA data{pixels.data(),168*4,0};
        ComPtr<ID3D11Texture2D> texture;
        check(device->CreateTexture2D(&d,&data,&texture));
        check(device->CreateShaderResourceView(texture.Get(),nullptr,&logo));
        ui.logo=(ImTextureID)logo.Get();
    }
    void resize(int w,int ht){
        if(w==width&&ht==height)return;
        context->OMSetRenderTargets(0,nullptr,nullptr);target.Reset();
        check(chain->ResizeBuffers(0,w,ht,DXGI_FORMAT_UNKNOWN,0));
        ComPtr<ID3D11Texture2D> buffer;
        check(chain->GetBuffer(0,IID_PPV_ARGS(&buffer)));
        check(device->CreateRenderTargetView(buffer.Get(),nullptr,&target));
        width=w;height=ht;
    }
    void inputMode(bool menu){
        // HTTRANSPARENT alone only routes hits within the same GUI thread.
        // Layered + transparent lets Windows pass them to the player process.
        constexpr LONG passive=WS_EX_NOACTIVATE|WS_EX_TRANSPARENT;
        auto& io=ImGui::GetIO();
        LONG ex=GetWindowLong(h,GWL_EXSTYLE);
        if(menu){
            io.ConfigFlags&=~(ImGuiConfigFlags_NoMouse|ImGuiConfigFlags_NoMouseCursorChange);
            ex&=~passive;
        }else{
            if(GetCapture()==h)ReleaseCapture();
            io.ClearEventsQueue();
            io.ClearInputMouse();
            io.ConfigFlags|=ImGuiConfigFlags_NoMouse|ImGuiConfigFlags_NoMouseCursorChange;
            ex|=passive;
        }
        SetWindowLong(h,GWL_EXSTYLE,ex);
    }
    void render(bool menu,const wchar_t* png=nullptr,int testButton=-1,bool down=false){

        ImGui_ImplDX11_NewFrame();ImGui_ImplWin32_NewFrame();
        if(testButton>=0){
            // Only feed the test ImGui context. No system cursor movement.
            auto& io=ImGui::GetIO();
            io.ClearEventsQueue();
            io.AddMousePosEvent(560,300);
            io.AddMouseButtonEvent(testButton,down);
        }
        ImGui::NewFrame();
        ui.draw(menu);ImGui::Render();
        const float clear[4]{};
        context->OMSetRenderTargets(1,target.GetAddressOf(),nullptr);
        context->ClearRenderTargetView(target.Get(),clear);
        ImGui_ImplDX11_RenderDrawData(ImGui::GetDrawData());
        if(png)capture(device.Get(),context.Get(),chain.Get(),png);
        check(chain->Present(0,0));
    }
public:
    HWND handle()const{return h;}
    Overlay(){
        WNDCLASS wc{};wc.lpfnWndProc=procedure;wc.hInstance=GetModuleHandle(nullptr);
        wc.lpszClassName=L"PrismOverlay";RegisterClass(&wc);
        h=CreateWindowEx(WS_EX_TOPMOST|WS_EX_TOOLWINDOW|WS_EX_LAYERED|WS_EX_NOREDIRECTIONBITMAP|WS_EX_NOACTIVATE|WS_EX_TRANSPARENT,
            wc.lpszClassName,L"PrismStrap HUD",WS_POPUP,0,0,1280,800,nullptr,nullptr,wc.hInstance,nullptr);
        if(!h||!SetLayeredWindowAttributes(h,0,255,LWA_ALPHA))throw std::runtime_error("Create layered HUD");
        for(auto type:{D3D_DRIVER_TYPE_HARDWARE,D3D_DRIVER_TYPE_WARP}){
            HRESULT hr=D3D11CreateDevice(nullptr,type,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,nullptr,0,
                D3D11_SDK_VERSION,&device,nullptr,&context);
            if(SUCCEEDED(hr))break;
            if(type==D3D_DRIVER_TYPE_WARP)check(hr);
        }
        ComPtr<IDXGIDevice> dx;check(device.As(&dx));
        ComPtr<IDXGIAdapter> adapter;check(dx->GetAdapter(&adapter));
        ComPtr<IDXGIFactory2> factory;check(adapter->GetParent(IID_PPV_ARGS(&factory)));
        DXGI_SWAP_CHAIN_DESC1 d{};d.Width=1280;d.Height=800;d.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
        d.SampleDesc.Count=1;d.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;d.BufferCount=2;
        d.SwapEffect=DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;d.AlphaMode=DXGI_ALPHA_MODE_PREMULTIPLIED;
        check(factory->CreateSwapChainForComposition(device.Get(),&d,nullptr,&chain));
        check(DCompositionCreateDevice(dx.Get(),IID_PPV_ARGS(&compositor)));
        check(compositor->CreateTargetForHwnd(h,TRUE,&surface));
        check(compositor->CreateVisual(&visual));check(visual->SetContent(chain.Get()));
        check(surface->SetRoot(visual.Get()));check(compositor->Commit());
        image();
        IMGUI_CHECKVERSION();ImGui::CreateContext();
        auto& io=ImGui::GetIO();io.IniFilename=nullptr;io.LogFilename=nullptr;
        char dir[MAX_PATH];GetWindowsDirectoryA(dir,MAX_PATH);
        auto path=std::string(dir)+"\\Fonts\\";
        static const ImWchar ranges[]={0x20,0xff,0x400,0x52f,0x2000,0x206f,0x2100,0x214f,0x2605,0x2606,0};
        ImFontConfig cfg;cfg.OversampleH=2;cfg.OversampleV=1;
        ui.regular=io.Fonts->AddFontFromFileTTF((path+"segoeui.ttf").c_str(),24,&cfg,ranges);
        ui.bold=io.Fonts->AddFontFromFileTTF((path+"segoeuib.ttf").c_str(),36,&cfg,ranges);
        if(!ui.regular||!ui.bold)throw std::runtime_error("Segoe UI");
        inputMode(false);
        if(!ImGui_ImplWin32_Init(h)||!ImGui_ImplDX11_Init(device.Get(),context.Get()))throw std::runtime_error("ImGui");
    }
    ~Overlay(){
        ImGui_ImplDX11_Shutdown();ImGui_ImplWin32_Shutdown();ImGui::DestroyContext();DestroyWindow(h);
    }
    void test(const wchar_t* data){
        ui.receive(data);resize(1280,800);
        ui.state["nick"]="PrismPlayer";ui.state["fps"]=144;ui.state["latency"]=32;
        bool screenshots=GetEnvironmentVariableW(L"PRISM_TEST_PREVIEWS",nullptr,0)>0;
        inputMode(true);
        ui.page=Interface::Visual;
        render(true);
        render(true,nullptr,1,true);
        render(true,nullptr,1,false);
        if(!ui.expanded.count("graphics")||ui.dirty)throw std::runtime_error("Right click failed");
        bool previous=ui.settings.at("graphics").get<bool>();
        render(true,nullptr,0,true);
        render(true,nullptr,0,false);
        if(!ui.dirty||ui.settings.at("graphics")==previous)throw std::runtime_error("Left click failed");
        ui.settings["graphics"]=previous;
        ui.expanded.clear();ui.toast.clear();ui.until=0;
        for(int i=0;i<6;i++){
            ui.page=i==5?Interface::Visual:i;
            ui.manager=ui.page==Interface::Visual||ui.page==Interface::Utils;
            ui.slide=ui.manager?1.f:0.f;
            ui.expanded.clear();
            if(i==Interface::Utils)ui.expanded.insert("replay");
            if(i==5)ui.expanded={"graphics","cross"};
            auto png=L".stage\\Page-"+std::to_wstring(i)+L".png";
            render(true,screenshots?png.c_str():nullptr);
            if(ImGui::GetDrawData()->TotalVtxCount<100)throw std::runtime_error("Empty menu");
        }
        ui.settings["vignette"]=true;ui.settings["bars"]=true;
        ui.settings["keys"]=true;ui.settings["cross"]=true;render(false);
        // Probe from a different thread, without moving the real pointer.
        HWND below=CreateWindowEx(WS_EX_TOPMOST|WS_EX_NOACTIVATE,L"STATIC",L"Input test",
            WS_POPUP|WS_VISIBLE,32,32,300,200,nullptr,nullptr,GetModuleHandle(nullptr),nullptr);
        if(!below)throw std::runtime_error("Input test window");
        for(bool menu:{false,true,false}){
            inputMode(menu);
            SetWindowPos(h,HWND_TOPMOST,32,32,300,200,SWP_SHOWWINDOW|SWP_NOACTIVATE|SWP_FRAMECHANGED);
            auto hit=std::async(std::launch::async,[]{return WindowFromPoint(POINT{160,120});}).get();
            if(hit!=(menu?h:below))throw std::runtime_error(menu?"Menu hit test":"HUD blocked mouse");
            if(menu)SetCapture(h);
            else if(GetCapture()==h)throw std::runtime_error("HUD retained capture");
        }
        ShowWindow(h,SW_HIDE);DestroyWindow(below);
    }
    std::string tick(HWND game,bool menu,const wchar_t* data){
        MSG message;
        while(PeekMessage(&message,nullptr,0,0,PM_REMOVE)){TranslateMessage(&message);DispatchMessage(&message);}
        if(quit)return "exit";
        if(data)ui.receive(data);
        RECT rect{};POINT origin{};
        if(!game||IsIconic(game)||!GetClientRect(game,&rect)||rect.right<100||rect.bottom<100||!ClientToScreen(game,&origin)){
            if(shown){inputMode(false);ShowWindow(h,SW_HIDE);}
            shown=false;ui.edit=false;return {};
        }
        bool update=!shown||active!=menu||width!=rect.right||height!=rect.bottom||x!=origin.x||y!=origin.y;
        if(update){
            x=origin.x;y=origin.y;
            inputMode(menu);
            SetWindowPos(h,HWND_TOPMOST,x,y,rect.right,rect.bottom,SWP_SHOWWINDOW|SWP_FRAMECHANGED|(menu?0:SWP_NOACTIVATE));
            resize(rect.right,rect.bottom);
            if(menu){SetForegroundWindow(h);SetFocus(h);}
            active=menu;shown=true;
        }
        if(!menu&&!update&&!data&&!ui.settings.value("keys",false))return {};
        render(menu);
        if(ui.quit)return "exit";
        if(!ui.dirty&&ui.action.empty())return {};
        Json response={{"action",ui.action}};
        if(ui.dirty)response["settings"]=ui.settings;
        return response.dump();
    }
};
extern "C" __declspec(dllexport) const wchar_t* __cdecl PrismFrame(HWND game,int mode,const wchar_t* data,HWND* window){
    static std::unique_ptr<Overlay> layer;
    static std::wstring result;
    try{
        if(mode==-2){layer.reset();return nullptr;}
        if(!layer)layer=std::make_unique<Overlay>();
        *window=layer->handle();
        if(mode==-1)return nullptr;
        if(mode==2){layer->test(data);layer.reset();return nullptr;}
        auto msg=layer->tick(game,mode==1,data);
        if(msg.empty())return nullptr;
        result.resize(msg.size());
        result.resize(MultiByteToWideChar(CP_UTF8,0,msg.data(),(int)msg.size(),result.data(),(int)result.size()));
        return result.c_str();
    }catch(const std::exception& e){
        wchar_t folder[32768];
        if(GetEnvironmentVariable(L"LOCALAPPDATA",folder,32768))
            std::ofstream(std::filesystem::path(folder)/"PrismStrap"/"error.log")<<e.what();
        return L"failed";
    }
}
