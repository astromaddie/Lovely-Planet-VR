// D3D11 plugin for the Unity 4 player. I shadow individual COM objects.
#define COBJMACROS
#include <initguid.h>
#include <d3d11_4.h>
#include <dxgi1_6.h>
#include <stdio.h>
#include "instanced.h"
#define API __declspec(dllexport)
#define LOG(...) do { FILE *f=fopen("stereo.log","a"); if(f){fprintf(f,__VA_ARGS__);fclose(f);} } while(0)
static ID3D11Device *device;
static ID3D11DeviceContext *context;
static ID3D11DeviceVtbl *dev;
static ID3D11DeviceContextVtbl *ctx;
static ID3D11Device5Vtbl deviceTable;
static ID3D11DeviceContext4Vtbl contextTable;
static const GUID sourceKey={0x96e2260d,0x3810,0x4118,{0xa0,0xdf,0x19,2,0xa3,5,6,7}};
static const GUID variantKey={0xdcb8cc8f,0x3998,0x4ffc,{0x86,5,0xce,0xea,0xe6,6,7,8}};
static StereoLens lens;
static int created, active, draws, misses, pairs, compiled, warnings;
#include "mirror.h"

static HRESULT STDMETHODCALLTYPE createVS(ID3D11Device *d,const void *code,SIZE_T size,
        ID3D11ClassLinkage *link,ID3D11VertexShader **vs) {
    HRESULT hr=dev->CreateVertexShader(d,code,size,link,vs);
    if(!created++) LOG("First shader %lu bytes\n",size);
    if(SUCCEEDED(hr) && vs && *vs && !link && size<=1048576)
        ID3D11VertexShader_SetPrivateData(*vs,&sourceKey,size,code);
    return hr;
}

static ID3D11VertexShader *variant(ID3D11VertexShader *vs) {
    ID3D11VertexShader *alt=NULL;
    UINT n=sizeof(alt);
    if(SUCCEEDED(ID3D11VertexShader_GetPrivateData(vs,&variantKey,&n,&alt))) return alt;
    n=0;
    ID3D11VertexShader_GetPrivateData(vs,&sourceKey,&n,NULL);
    if(!n || n>1048576) {
        if(warnings++<5) LOG("No bytecode %p\n",vs);
        return NULL;
    }
    Word *code=malloc(n);
    if(!code) return NULL;
    Word *out=NULL;
    if(SUCCEEDED(ID3D11VertexShader_GetPrivateData(vs,&sourceKey,&n,code)))
        out=stereo_shader(code,n,&lens);
    HRESULT hr=out ? dev->CreateVertexShader(device,out,out[6],NULL,&alt) : E_INVALIDARG;
    if(SUCCEEDED(hr) && alt) {
        ID3D11VertexShader_SetPrivateDataInterface(vs,&variantKey,(IUnknown*)alt);
        ++compiled;
    } else if(warnings++<8) {
        LOG("Variant failed %lx source %u output %u\n",(long)hr,n,out?out[6]:0);
    }
    free(out);
    free(code);
    return alt;
}

// Keep the original shader alive while its variant is bound. A Unity shader
// switch replaces the logical binding. Restore it before returning to Unity.
static ID3D11VertexShader *original,*bound;
static void forget(void) {
    if(original) {
        ID3D11VertexShader_Release(original);
        original=NULL;
    }
    if(bound) {
        ID3D11VertexShader_Release(bound);
        bound=NULL;
    }
}
static void restore(void) {
    if(original && bound) ctx->VSSetShader(context,original,NULL,0);
    forget();
}
static void STDMETHODCALLTYPE bindVS(ID3D11DeviceContext *c,ID3D11VertexShader *vs,
        ID3D11ClassInstance *const *classes,UINT count) {
    if(active && original) forget();
    ctx->VSSetShader(c,vs,classes,count);
}
static int instance(void) {
    if(!active) return 0;
    ++draws;
    if(!original) {
        ctx->VSGetShader(context,&original,NULL,NULL);
        if(original) bound=variant(original);
        if(bound) ctx->VSSetShader(context,bound,NULL,0);
    }
    if(!bound) ++misses;
    return bound!=NULL;
}
static void STDMETHODCALLTYPE draw(ID3D11DeviceContext *c,UINT n,UINT first) {
    int mode=instance();
    if(mode>0) ctx->DrawInstanced(c,n,2,first,0);
    else ctx->Draw(c,n,first);
}
static void STDMETHODCALLTYPE indexed(ID3D11DeviceContext *c,UINT n,UINT first,INT base) {
    int mode=instance();
    if(mode>0) ctx->DrawIndexedInstanced(c,n,2,first,base,0);
    else ctx->DrawIndexed(c,n,first,base);
}

// The Unity player uses direct rendering. The camera calls and both
// boundaries here run on the same thread as the immediate context.
API int StereoBegin(const StereoLens *projection) {
    if(!context || active || !projection) return 0;
    if(compiled && memcmp(&lens,projection,sizeof(lens))) return 0;
    lens=*projection;
    draws=misses=0;
    active=1;
    return 1;
}

API int StereoEnd(void) {
    if(!active) return 0;
    restore();
    active=0;
    ++pairs;
    skipMirror=draws && !misses && (pairs%2==0);
    if(pairs<=4 || pairs%240==0 || misses)
        LOG("Pair %d draws %d missed %d variants %d of %d\n",pairs,draws,misses,compiled,created);
    return misses ? -misses : draws;
}

API void UnitySetGraphicsDevice(void *ptr,int renderer,int event) {
    LOG("Device %p renderer %d event %d\n",ptr,renderer,event);
    if((event==1 || event==2) && device) {
        restore();
        skipMirror=0;
        active=0;
        compiled=created=pairs=0;
        context->lpVtbl=ctx;
        device->lpVtbl=dev;
        ID3D11DeviceContext_Release(context);
        context=NULL;
        device=NULL;
    }
    if((event!=0 && event!=3) || renderer!=2 || !ptr || device) return;
    // Only shadow the full interface when the object implements every
    // entry we copy. An older or wrapped interface uses the normal path.
    ID3D11Device5 *latest=NULL;
    ID3D11DeviceContext4 *immediate=NULL;
    if(FAILED(ID3D11Device_QueryInterface((ID3D11Device*)ptr,&IID_ID3D11Device5,(void**)&latest))) return;
    ID3D11Device5_Release(latest);
    if((void*)latest!=ptr) return;
    device=ptr;
    dev=device->lpVtbl;
    dev->GetImmediateContext(device,&context);
    if(SUCCEEDED(ID3D11DeviceContext_QueryInterface(context,&IID_ID3D11DeviceContext4,(void**)&immediate)))
        ID3D11DeviceContext4_Release(immediate);
    if((void*)immediate!=(void*)context) {
        ID3D11DeviceContext_Release(context);
        context=NULL;
        device=NULL;
        return;
    }
    ctx=context->lpVtbl;
    memcpy(&deviceTable,dev,sizeof(deviceTable));
    memcpy(&contextTable,ctx,sizeof(contextTable));
    ID3D11DeviceVtbl *dt=(void*)&deviceTable;
    ID3D11DeviceContextVtbl *ct=(void*)&contextTable;
    dt->CreateVertexShader=createVS;
    ct->VSSetShader=bindVS;
    ct->Draw=draw;
    ct->DrawIndexed=indexed;
    device->lpVtbl=dt;
    context->lpVtbl=ct;
    observeWindow();
}

API void StereoObserve(ID3D11Device *d) {
    LOG("Early device %p\n",d);
    UnitySetGraphicsDevice(d,2,0);
}
