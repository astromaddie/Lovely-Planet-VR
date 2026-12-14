// Unity creates its window through CreateSwapChainForHwnd. SteamVR takes
// the eye texture directly, so only the desktop needs this Present.
static IDXGIFactory7Vtbl factoryTable, *factoryMethods;
static IDXGISwapChain4Vtbl windowTable, *windowMethods;
static int skipMirror;

static HRESULT STDMETHODCALLTYPE mirrorPresent(IDXGISwapChain4 *window,UINT sync,UINT flags) {
    int skip=skipMirror;
    skipMirror=0;
    if(skip && !flags && !sync) return S_OK;
    return windowMethods->Present(window,sync,flags);
}

static HRESULT STDMETHODCALLTYPE createWindow(IDXGIFactory7 *factory,IUnknown *owner,
        HWND hwnd,const DXGI_SWAP_CHAIN_DESC1 *desc,
        const DXGI_SWAP_CHAIN_FULLSCREEN_DESC *full,IDXGIOutput *output,IDXGISwapChain1 **result) {
    HRESULT hr=factoryMethods->CreateSwapChainForHwnd(factory,owner,hwnd,desc,full,output,result);
    if(FAILED(hr) || !result || !*result || owner!=(IUnknown*)device) return hr;
    IDXGISwapChain4 *window=NULL;
    if(FAILED(IDXGISwapChain1_QueryInterface(*result,&IID_IDXGISwapChain4,(void**)&window))) return hr;
    // Unity replaces the window during startup. Never hold a reference
    // across that change or replace a table used by an older window.
    if((void*)window==*result && (!windowMethods || windowMethods==window->lpVtbl)) {
        if(!windowMethods) {
            windowMethods=window->lpVtbl;
            windowTable=*windowMethods;
            windowTable.Present=mirrorPresent;
        }
        window->lpVtbl=&windowTable;
        LOG("Desktop mirror every other stereo pair\n");
    }
    IDXGISwapChain4_Release(window);
    return hr;
}

static void observeWindow(void) {
    IDXGIDevice *dx=NULL;
    IDXGIAdapter *adapter=NULL;
    IDXGIFactory7 *factory=NULL;
    if(FAILED(ID3D11Device_QueryInterface(device,&IID_IDXGIDevice,(void**)&dx))) return;
    HRESULT hr=IDXGIDevice_GetAdapter(dx,&adapter);
    IDXGIDevice_Release(dx);
    if(FAILED(hr)) return;
    hr=IDXGIAdapter_GetParent(adapter,&IID_IDXGIFactory7,(void**)&factory);
    IDXGIAdapter_Release(adapter);
    if(FAILED(hr)) return;
    if(!factoryMethods) {
        factoryMethods=factory->lpVtbl;
        factoryTable=*factoryMethods;
        factoryTable.CreateSwapChainForHwnd=createWindow;
    }
    if(factory->lpVtbl==factoryMethods) factory->lpVtbl=&factoryTable;
    IDXGIFactory7_Release(factory);
}
