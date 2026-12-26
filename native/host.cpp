#include <windows.h>
#include <metahost.h>
#include <wrl/client.h>
#include <comdef.h>
#import "mscorlib.tlb" raw_interfaces_only high_property_prefixes("_get","_put","_putref") rename("ReportEvent","ClrReportEvent") rename("or","ClrOr")
using Microsoft::WRL::ComPtr;
static void check(HRESULT hr) { if(FAILED(hr)) _com_issue_error(hr); }

// Load only the embedded engine from this executable into our own CLR.
int runEngine() {
    ComPtr<ICLRMetaHost> meta;
    check(CLRCreateInstance(CLSID_CLRMetaHost,IID_PPV_ARGS(&meta)));
    ComPtr<ICLRRuntimeInfo> runtime;
    check(meta->GetRuntime(L"v4.0.30319",IID_PPV_ARGS(&runtime)));
    ComPtr<ICorRuntimeHost> host;
    check(runtime->GetInterface(CLSID_CorRuntimeHost,IID_PPV_ARGS(&host)));
    check(host->Start());
    ComPtr<IUnknown> domain;
    check(host->GetDefaultDomain(&domain));
    ComPtr<mscorlib::_AppDomain> app;
    check(domain.As(&app));
    auto res=FindResource(nullptr,MAKEINTRESOURCE(101),RT_RCDATA);
    auto size=SizeofResource(nullptr,res);
    SAFEARRAY* bytes=SafeArrayCreateVector(VT_UI1,0,size);
    if(!bytes || !size) return 2;
    memcpy(bytes->pvData,LockResource(LoadResource(nullptr,res)),size);
    ComPtr<mscorlib::_Assembly> assembly;
    HRESULT hr=app->Load_3(bytes,&assembly);
    SafeArrayDestroy(bytes);
    check(hr);
    ComPtr<mscorlib::_MethodInfo> entry;
    check(assembly->get_EntryPoint(&entry));
    _variant_t result;
    check(entry->Invoke_3(_variant_t(),nullptr,&result));
    return result.intVal;
}
