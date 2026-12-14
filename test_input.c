// Exercise the production poll against controlled SteamVR samples.
#include <assert.h>
#include <stdio.h>
#include <string.h>
#include "openvr_capi.h"
#define API
#define IMPORT
void *VR_GetGenericInterface(const char *,EVRInitError *);
#define LOG(...) ((void)0)
static struct VR_IVRSystem_FnTable systemTable,*systemVR=&systemTable;
static int compositor=1;
#include <math.h>
#include "pose.h"
static Center center={{1,2,3},1,0};
static int valid=1,recenter;
static Matrix matrix(HmdMatrix34_t raw) {
    Matrix m;
    memcpy(&m,&raw,sizeof(m));
    return m;
}
#include "frame_input.h"
static int events=2,ack;
static bool nextEvent(struct VREvent_t *event,uint32_t size) {
    assert(size==sizeof(*event));
    if(!events) return false;
    event->eventType=--events ? EVREventType_VREvent_ButtonPress : EVREventType_VREvent_Quit;
    return true;
}
static void acknowledge(void) { ack++; }
static bool tracked=true,rolled;
static EVRInputError getAim(VRActionHandle_t id,ETrackingUniverseOrigin space,
                             InputPoseActionData_t *p,uint32_t size,VRInputValueHandle_t device) {
    assert(id==22 && space==ETrackingUniverseOrigin_TrackingUniverseSeated);
    assert(size==sizeof(*p) && !device);
    p->bActive=p->pose.bDeviceIsConnected=true;
    p->pose.bPoseIsValid=tracked;
    p->pose.mDeviceToAbsoluteTracking=(HmdMatrix34_t){{{1,0,0,2},{0,1,0,4},{0,0,1,0}}};
    if(rolled) p->pose.mDeviceToAbsoluteTracking=(HmdMatrix34_t){{{0,-1,0,2},{1,0,0,4},{0,0,1,0}}};
    return 0;
}

static bool focused=true;
static unsigned down;
static float sticks[4],result[4];
static bool available(void) { return focused; }
static EVRInputError update(VRActiveActionSet_t *set,uint32_t size,uint32_t n) {
    assert(set==&gameSet && size==sizeof(gameSet) && n==1);
    return 0;
}
static EVRInputError analog(VRActionHandle_t id,InputAnalogActionData_t *data,
                            uint32_t size,VRInputValueHandle_t device) {
    assert(id<2 && size==sizeof(*data) && !device);
    data->bActive=true;
    data->x=sticks[2*id];
    data->y=sticks[2*id+1];
    return 0;
}
static EVRInputError digital(VRActionHandle_t id,InputDigitalActionData_t *data,
                             uint32_t size,VRInputValueHandle_t device) {
    assert(id>=2 && id<Actions && size==sizeof(*data) && !device);
    data->bActive=true;
    data->bState=!!(down&(1u<<(id-2)));
    return 0;
}
static int viewAvailable, pulses;
static EVRInputError vibrate(VRActionHandle_t id,float start,float duration,float frequency,
                             float amplitude,VRInputValueHandle_t device) {
    assert(id==30+pulses && start==0 && duration==.08f && amplitude==.6f && !device);
    pulses++;
    return 0;
}
static int poll(void) {
    memset(result,0,sizeof(result));
    return FrameRead(result,result+1,result+2,result+3,&viewAvailable);
}
int main(void) {
    struct VR_IVRInput_FnTable table={.UpdateActionState=update,
        .GetAnalogActionData=analog,.GetDigitalActionData=digital};
    table.GetPoseActionDataForNextFrame=getAim;
    table.TriggerHapticVibrationAction=vibrate;
    buzz[0]=30; buzz[1]=31;
    aim=22;
    Vec o,d,u;
    input=&table;
    systemTable.IsInputAvailable=available;
    for(int i=0;i<Actions;i++) handles[i]=i;
    assert(!poll());
    assert(FrameAim(&o,&d,&u)==1 && o.x==1 && o.y==2 && o.z==3 && d.z==1);
    assert(u.y==1 && u.x==0 && u.z==0);
    rolled=true;
    assert(FrameAim(&o,&d,&u)==1 && u.x==-1 && u.y==0 && d.z==1);
    rolled=false;
    systemTable.PollNextEvent=nextEvent;
    systemTable.AcknowledgeQuit_Exiting=acknowledge;
    assert(FrameQuitRequested() && ack==1 && !FrameQuitRequested());
    center.c=0; center.s=1;
    assert(FrameAim(&o,&d,&u)==1 && o.x==3 && o.z==-1 && d.x==1 && d.z==0);
    tracked=false;
    assert(!FrameAim(&o,&d,&u));
    tracked=true;
    for(int i=0;i<4;i++) {
        for(int sign=-1;sign<=1;sign+=2) {
            sticks[i]=sign;
            assert(!poll());
            for(int j=0;j<4;j++) assert(result[j]==(j==i?sign:0));
            sticks[i]=sign*.15f;
            assert(!poll() && !result[i]);
        }
        sticks[i]=0;
    }
    systemBuzz();
    assert(pulses==2);
    assert(Actions==9 && !strcmp(paths[7],"/actions/game/in/start")
           && !strcmp(paths[8],"/actions/game/in/back"));
    for(int i=0;i<7;i++) {
        down=1u<<i;
        assert(poll()==(1<<i));
        down=0;
        assert(!poll());
    }
    down=64;
    assert(poll()==64 && viewAvailable);
    focused=false;
    assert(!poll() && !viewAvailable);
    focused=true;
    assert(!poll() && !viewAvailable);
    down=0;
    assert(!poll() && viewAvailable);
    down=1;
    sticks[2]=1;
    focused=false;
    assert(!poll() && !result[2]);
    assert(!FrameAim(&o,&d,&u));
    focused=true;
    assert(!poll() && !result[2]);
    down=0;
    sticks[2]=0;
    assert(!poll());
    down=1;
    sticks[2]=1;
    assert(poll()==1 && result[2]==1);
    assert(poll()==1 && FrameAim(&o,&d,&u)==1);
    sticks[2]=0;
    assert(FrameRead(result,result+1,result+2,result+3,&viewAvailable)==1 && result[2]==0);
    puts("Frame axes, button masks, aim tracking and focus rearming passed");
}
