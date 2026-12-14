// 32-bit Unity 4.5 D3D11 bridge for SteamVR.
#define OPENVR_API_NODLL
#include "openvr_capi.h"
#define API __declspec(dllexport)
#define IMPORT __declspec(dllimport)
IMPORT int __stdcall GetModuleHandleExA(unsigned,const char*,void**);
IMPORT double sqrt(double);
IMPORT int strcmp(const char*,const char*);
IMPORT void *fopen(const char*,const char*);
IMPORT int fprintf(void*,const char*,...);
IMPORT int fclose(void*);
IMPORT long clock(void);
IMPORT int VR_InitInternal(EVRInitError*,EVRApplicationType);
IMPORT void *VR_GetGenericInterface(const char*,EVRInitError*);
IMPORT void VR_ShutdownInternal(void);
#include "pose.h"

#define LOG(...) do { void *f=fopen("lp-vr.log","a"); if(f){fprintf(f,__VA_ARGS__);fclose(f);} } while(0)
#include "projection.h"
static Fov fov[2];
static struct VR_IVRSystem_FnTable *systemVR;
static struct VR_IVRCompositor_FnTable *compositor;
static Matrix head={{{1,0,0,0},{0,1,0,0},{0,0,1,0}}},eyes[2];
static Center center={{0},1,0};
static int recenter=1,valid,frame=-1,submitted,failed,tracked;
enum { EyeSize=1728 };
static void *textures[2];
static float scales[2]={1,1};

static Matrix matrix(HmdMatrix34_t raw) {
    Matrix a;
    __builtin_memcpy(&a,&raw,sizeof(a));
    return a;
}

#include "frame_input.h"

// Unity returns a native COM pointer. Accept either a texture or its shader view.
typedef struct Object Object;
typedef struct {
    int (__stdcall *query)(Object*,const void*,Object**);
    unsigned (__stdcall *retain)(Object*);
    unsigned (__stdcall *release)(Object*);
    void *deviceChild[4];
    void (__stdcall *getResource)(Object*,Object**);
} Vtable;
struct Object { Vtable *vt; };
#include "capture.h"
#ifdef LP_TEST
#include "tests/timing.h"
#endif

API void StartVR(void) {
    if(compositor) return;
    EVRInitError err=0;
    VR_InitInternal(&err,EVRApplicationType_VRApplication_Scene);
    LOG("OpenVR init %d\n",err);
    if(err) return;
    systemVR=VR_GetGenericInterface("FnTable:IVRSystem_022",&err);
    if(systemVR) compositor=VR_GetGenericInterface("FnTable:IVRCompositor_028",&err);
    if(!compositor) {
        LOG("interface error %d\n",err);
        VR_ShutdownInternal();
        return;
    }
    // Unity unloads D3D11 while a DXVK worker can still be returning
    // through it. Keep the loaded modules until the process exits.
    void *module;
    int d3d=GetModuleHandleExA(1,"d3d11.dll",&module);
    int dxgi=GetModuleHandleExA(1,"dxgi.dll",&module);
    LOG("pinned D3D11 %d DXGI %d\n",d3d,dxgi);
#ifdef LP_TEST
    recording=remove("timing.once")==0;
    profile=recording && remove("gpu.once")==0;
#endif
    initControls();
    compositor->SetTrackingSpace(ETrackingUniverseOrigin_TrackingUniverseSeated);
    unsigned width,height;
    systemVR->GetRecommendedRenderTargetSize(&width,&height);
    LOG("SteamVR recommends %u x %u, rendering %d square\n",width,height,EyeSize);
    float raw[2][4];
    for(int i=0;i<2;i++) {
        eyes[i]=matrix(systemVR->GetEyeToHeadTransform(i));
        float *r=raw[i];
        systemVR->GetProjectionRaw(i,r,r+1,r+2,r+3);
        fov[i]=eyeFov(r[0],r[1],r[2],r[3]);
        LOG("eye %d x %.5f frustum %.3f %.3f %.3f %.3f\n",i,eyes[i].m[0][3],r[0],r[1],r[2],r[3]);
    }
}

static Pose OVR_GetRenderPose(int index,int eye) {
    if(compositor && frame!=index) {
        frame=index;
        TrackedDevicePose_t p={0};
#ifdef LP_TEST
        startSample();
#endif
        int err=compositor->WaitGetPoses(&p,1,0,0);
#ifdef LP_TEST
        if(recording) QueryPerformanceCounter(&samples[row].poses);
#endif
        valid=!err && p.bPoseIsValid;
        if(valid) {
            tracked++;
            Matrix m=matrix(p.mDeviceToAbsoluteTracking);
            if(recenter && center_on(&center,m)) recenter=0;
            head=relative(center,m);
        }
        if(index<4 || index%300==0) LOG("pose %d error %d valid %d\n",index,err,valid);
    }
    return pose(compose(head,eyes[eye&1]));
}


API void ReadEye(int index,int eye,Pose *out,Projection *projection,float nearZ,float farZ) {
    *out=OVR_GetRenderPose(index,eye);
    *projection=perspective(fov[eye],nearZ,farZ);
}

API void Recenter(void) { recenter=1; systemBuzz(); }
API int Ready(void) { return compositor!=0; }

static int diagnostic,captureMenu,captureLevel;
API void CaptureScene(int level) {
    int *state=level?&captureLevel:&captureMenu;
    if(!*state) *state=1;
}
API void ReadHead(Pose *out) { *out=pose(head); }
static const unsigned textureID[]={0x6f15aaf2,0x4e89d208,0x9548b49a,0x9c4fd335};
static const unsigned viewID[]={0xb0e06fe0,0x4e1a8192,0xd736cab1,0xb2104741};
static Object *asTexture(Object *source) {
    Object *texture=0,*view=0;
    if(source && source->vt->query(source,textureID,&texture)<0 &&
       source->vt->query(source,viewID,&view)>=0) {
        Object *resource=0;
        view->vt->getResource(view,&resource);
        view->vt->release(view);
        if(resource) {
            resource->vt->query(resource,textureID,&texture);
            resource->vt->release(resource);
        }
    }
    return texture;
}
#ifdef LP_TEST
API void CaptureReference(int eye,Object *source,int level) {
    if(!diagnostic) return;
    Object *tex=asTexture(source);
    if(!tex) return;
    VRTextureBounds_t bounds={0,1,1,0};
    capture(tex,level ? (eye?"ref-right.ppm":"ref-left.ppm")
                      : (eye?"ref-menu-right.ppm":"ref-menu-left.ppm"),bounds);
    tex->vt->release(tex);
}
#endif

static void releaseTextures(void) {
    for(int i=0;i<2;i++) {
        Object *obj=textures[i];
        if(obj) obj->vt->release(obj);
        textures[i]=0;
    }
}
API int SetEye(int i,Object *source,float scale) {
    if((unsigned)i>1) return 0;
    Object *next=asTexture(source),*old=textures[i];
    LOG("texture %d source %p resource %p scale %.3f\n",i,source,next,scale);
    textures[i]=next;
    scales[i]=scale;
    if(old) old->vt->release(old);
    return next!=0;
}

// Both callbacks are cdecl in this Unity player. Only COM and OpenVR use stdcall.
API void UnitySetGraphicsDevice(void *device,int renderer,int event) {
    LOG("graphics %d event %d\n",renderer,event);
    if(event==1 || event==2) releaseTextures();
}
API void UnityRenderEvent(int event) {
    if(!compositor) return;
    if(event==3) {
        LOG("shutdown pairs %d failed pairs %d tracked %d ms %ld\n",submitted,failed,tracked,clock());
#ifdef LP_TEST
        saveSamples();
#endif
        releaseTextures();
        input=0;
        compositor=0;
        VR_ShutdownInternal();
        return;
    }
    if(event!=1 || !textures[0] || !textures[1] || frame<0) return;
    if(!submitted) diagnostic=remove("capture.once")==0;
    // The managed side knows when each scene has settled.

    int errors[2];
    for(int i=0;i<2;i++) {
        Texture_t t={textures[i],ETextureType_TextureType_DirectX,EColorSpace_ColorSpace_Gamma};
        // Flip V for Unity's D3D11 targets. The combined camera uses a
        // 3456-wide texture, with a full 1728 columns for each eye.
        float s=scales[i];
        VRTextureBounds_t b={i*(1-s),1,i*(1-s)+s,0};
        if(diagnostic && captureMenu==1)
            capture(textures[i],i?"menu-right.ppm":"menu-left.ppm",b);
        if(diagnostic && captureLevel==1)
            capture(textures[i],i?"right.ppm":"left.ppm",b);
        errors[i]=compositor->Submit(i,&t,&b,0);
    }
    compositor->PostPresentHandoff();
#ifdef LP_TEST
    endSample();
#endif
    if(captureMenu==1) captureMenu=2;
    if(captureLevel==1) captureLevel=2;
    submitted++;
    if(errors[0] || errors[1]) failed++;
    if(diagnostic && submitted%150==0) {
        Compositor_CumulativeStats stats={0};
        compositor->GetCumulativeStats(&stats,sizeof(stats));
        LOG("presents %u dropped %u reprojected %u\n",stats.m_nNumFramePresents,
            stats.m_nNumDroppedFrames,stats.m_nNumReprojectedFrames);
    }
    if(submitted<6 || submitted%150==0 || (failed==1 && (errors[0] || errors[1])))
        LOG("submit %d frame %d left %d right %d failed pairs %d tracked %d ms %ld\n",
            submitted,frame,errors[0],errors[1],failed,tracked,clock());
}
