// Smoke build only. Collect into memory and write after the last submission.
// On -force-gfx-direct Unity makes the D3D calls on the game thread.
typedef long long Counter;
IMPORT int __stdcall QueryPerformanceCounter(Counter*);
IMPORT int __stdcall QueryPerformanceFrequency(Counter*);
IMPORT void __stdcall GetSystemTimeAsFileTime(Counter*);

enum { MaxRows=2048 };
typedef struct {
    Counter start, poses, update, left, right, done, submit;
    double utc, gpu[2];
    int scene, tick, flags, packed;
    Compositor_CumulativeStats stats;
} Sample;
static Sample samples[MaxRows];
static int recording, row, profile;

typedef struct {
    Object *ctx, *query[4];
    int pending;
} GpuClock;
static GpuClock gpu;

#define SLOT(obj,index,result,...) ((result (__stdcall *)(Object*,__VA_ARGS__))((void**)((obj)->vt))[index])
static void releaseClock(void) {
    for(int i=0;i<4;i++) if(gpu.query[i]) gpu.query[i]->vt->release(gpu.query[i]);
    if(gpu.ctx) gpu.ctx->vt->release(gpu.ctx);
    gpu=(GpuClock){0};
}
static void createClock(Object *texture) {
    Object *dev=0;
    SLOT(texture,3,void,Object**)(texture,&dev);
    SLOT(dev,40,void,Object**)(dev,&gpu.ctx);
    for(int i=0;i<4;i++) {
        unsigned desc[2]={i==3 ? 3u : 2u,0}; // disjoint or timestamp
        if(SLOT(dev,24,int,unsigned*,Object**)(dev,desc,&gpu.query[i])<0) {
            LOG("No D3D11 timestamps\n");
            releaseClock();
            profile=0;
            break;
        }
    }
    dev->vt->release(dev);
}
static int readQuery(int i,void *data,unsigned size) {
    // D3D11_ASYNC_GETDATA_DONOTFLUSH. Never wait on an unfinished pair.
    return SLOT(gpu.ctx,29,int,Object*,void*,unsigned,unsigned)(gpu.ctx,gpu.query[i],data,size,1)==0;
}
static void collectClock(void) {
    if(!gpu.pending || row-gpu.pending<5) return;
    struct { Counter frequency; int disjoint,pad; } clockInfo;
    Counter stamps[3];
    if(!readQuery(3,&clockInfo,sizeof(clockInfo))) return;
    for(int i=0;i<3;i++) if(!readQuery(i,&stamps[i],sizeof(Counter))) return;
    if(!clockInfo.disjoint && clockInfo.frequency>0 && stamps[2]>stamps[1] && stamps[1]>stamps[0])
        for(int i=0;i<2;i++)
            samples[gpu.pending].gpu[i]=1000.0*(stamps[i+1]-stamps[i])/clockInfo.frequency;
    gpu.pending=0;
}
static void stampEye(int stage) {
    if(!profile || !textures[0]) return;
    if(!stage) {
        if(!gpu.ctx) createClock(textures[0]);
        collectClock();
        if(!gpu.ctx || gpu.pending || row%10!=0) return;
        gpu.pending=row;
        SLOT(gpu.ctx,27,void,Object*)(gpu.ctx,gpu.query[3]);
    }
    if(gpu.pending!=row) return;
    SLOT(gpu.ctx,28,void,Object*)(gpu.ctx,gpu.query[stage]);
    if(stage==2) SLOT(gpu.ctx,28,void,Object*)(gpu.ctx,gpu.query[3]);
}
#undef SLOT

static void startSample(void) {
    if(!recording || row>=MaxRows-1) { recording=0; return; }
    QueryPerformanceCounter(&samples[++row].start);
}
API void Benchmark(int stage,int scene,int tick) {
    if(!recording) return;
    Sample *s=&samples[row];
    if(stage==0) {
        s->scene=scene;
        s->tick=tick;
        QueryPerformanceCounter(&s->update);
    } else {
        QueryPerformanceCounter(stage==1 ? &s->left : stage==2 ? &s->right : &s->done);
        stampEye(stage-1);
    }
}
static void endSample(void) {
    if(!recording) return;
    Sample *s=&samples[row];
    QueryPerformanceCounter(&s->submit);
    s->packed=scales[0]==.5f;
    if(s->tick>0 && s->tick%60==0) {
        Counter utc;
        GetSystemTimeAsFileTime(&utc);
        s->utc=(utc-116444736000000000LL)*1e-7;
        compositor->GetCumulativeStats(&s->stats,sizeof(s->stats));
        Compositor_FrameTiming ft={0};
        ft.m_nSize=sizeof(ft);
        if(compositor->GetFrameTiming(&ft,7)) s->flags=ft.m_nReprojectionFlags;
    }
}
static void saveSamples(void) {
    releaseClock();
    if(!row) return;
    Counter freq;
    QueryPerformanceFrequency(&freq);
    double ms=1000.0/freq;
    void *f=fopen("timing.csv","wb");
    if(!f) return;
    fprintf(f,"pair,scene,tick,end_ms,interval,wait,game,setup,pass1,pass2,submit,gpu1,gpu2,utc,presents,dropped,reprojected,flags,packed\n");
    for(int i=1;i<=row;i++) {
        Sample *s=&samples[i];
        if(!s->submit || !s->tick) continue;
        fprintf(f,"%d,%d,%d,%.4f,%.4f,%.4f,%.4f,%.4f,%.4f,%.4f,%.4f,%.4f,%.4f,%.6f,%u,%u,%u,%d,%d\n",
            i,s->scene,s->tick,ms*(s->submit-samples[1].start),i==1 ? 0 : ms*(s->submit-s[-1].submit),
            ms*(s->poses-s->start),i==1 ? 0 : ms*(s->update-s->poses+s->start-s[-1].submit),
            ms*(s->left-s->update),ms*(s->right-s->left),ms*(s->done-s->right),
            ms*(s->submit-s->done),s->gpu[0],s->gpu[1],s->utc,
            s->stats.m_nNumFramePresents,s->stats.m_nNumDroppedFrames,s->stats.m_nNumReprojectedFrames,s->flags,s->packed);
    }
    fclose(f);
}
