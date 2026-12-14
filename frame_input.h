// The first two actions are vectors. Button bits match FrameVR.cs.
#define ACTION(name) "/actions/game/in/" #name
static char *const paths[] = {
    ACTION(move), ACTION(turn), ACTION(select), ACTION(cancel), ACTION(restart),
    ACTION(jump), ACTION(fire),
    ACTION(start), ACTION(back)
};
#undef ACTION
enum { Actions = sizeof(paths)/sizeof(paths[0]) };
static struct VR_IVRInput_FnTable *input;
static VRActiveActionSet_t gameSet;
static VRActionHandle_t handles[Actions];
static VRActionHandle_t aim, buzz[2];
static char *const outputs[] = {"/actions/game/out/left", "/actions/game/out/right"};
static int canAim;
static unsigned armed, polls, lastActive, seen;
IMPORT char *_fullpath(char *,const char *,unsigned);

static void initControls(void) {
    EVRInitError err=0;
    char manifest[1024];
    input=VR_GetGenericInterface("FnTable:IVRInput_010",&err);
    aim=buzz[0]=buzz[1]=canAim=0;
    armed=polls=lastActive=seen=0;
    if(!input || !_fullpath(manifest,"lp_actions.json",sizeof(manifest))) {
        LOG("Frame input unavailable %d\n",err);
        input=0;
        return;
    }
    int rc=input->SetActionManifestPath(manifest);
    if(!rc) rc=input->GetActionSetHandle("/actions/game",&gameSet.ulActionSet);
    for(unsigned i=0;i<Actions && !rc;i++)
        rc=input->GetActionHandle(paths[i],&handles[i]);
    LOG("Frame actions %s result %d\n",manifest,rc);
    if(rc) input=0;
    else {
        if(input->GetActionHandle("/actions/game/in/aim",&aim)) aim=0;
        for(int i=0;i<2;i++)
            if(input->GetActionHandle(outputs[i],&buzz[i])) buzz[i]=0;
    }
}

static void systemBuzz(void) {
    if(!input) return;
    for(int i=0;i<2;i++) {
        int rc=buzz[i] ? input->TriggerHapticVibrationAction(buzz[i],0,.080f,150,.6f,0) : -1;
        LOG("Recentre %s 0.6 80ms result %d\n",outputs[i],rc);
    }
}

static void logBinding(const char *path,VRActionHandle_t handle) {
    InputBindingInfo_t info={0};
    uint32_t count=0;
    int e=input->GetActionBindingInfo(handle,&info,sizeof(info),1,&count);
    LOG("binding %s %d count %u %s %s\n",path,e,count,
        info.rchDevicePathName,info.rchInputPathName);
}

static float axis(float v) {
    if(v>0.18f) return (v-0.18f)/0.82f;
    if(v< -0.18f) return (v+0.18f)/0.82f;
    return 0;
}

API int FrameRead(float *x,float *y,float *dx,float *dy,int *viewAvailable) {
    *viewAvailable=0;
    canAim=0;
    *x=*y=*dx=*dy=0;
    if(!compositor || !input) return 0;
    unsigned active=0,pressed=0;
    int rc=input->UpdateActionState(&gameSet,sizeof(gameSet),1);
    int focus=systemVR->IsInputAvailable();
    polls++;
    if(!rc && focus) {
        canAim=aim!=0;
        for(unsigned i=0;i<Actions;i++) {
            unsigned bit=1u<<i;
            if(i<2) {
                InputAnalogActionData_t a={0};
                int e=input->GetAnalogActionData(handles[i],&a,sizeof(a),0);
                if(e || !a.bActive) continue;
                active|=bit;
                float u=axis(a.x),v=axis(a.y);
                if(!u && !v) armed|=bit;
                if(!(armed&bit) || (!u && !v)) continue;
                if(!i) { *x=u; *y=v; }
                else { *dx=u; *dy=v; }
            } else {
                InputDigitalActionData_t d={0};
                int e=input->GetDigitalActionData(handles[i],&d,sizeof(d),0);
                if(e || !d.bActive) continue;
                active|=bit;
                if(!d.bState) armed|=bit;
                if(!d.bState || !(armed&bit)) continue;
                pressed|=1u<<(i-2);
            }
            if(!(seen&bit)) {
                LOG("Frame received %s\n",paths[i]);
                seen|=bit;
            }
        }
    }
    armed&=active;
    // An inactive View is a cancellation, never a button release.
    *viewAvailable=!!(armed & (1u<<(Actions-1)));
    if(polls==1 || polls==300 || lastActive!=active) {
        LOG("Frame poll %u update %d focus %d active %03x\n",polls,rc,focus,active);
        lastActive=active;
    }
    if(polls==300) {
        for(unsigned i=0;i<Actions;i++) logBinding(paths[i],handles[i]);
        logBinding("/actions/game/in/aim",aim);
        for(int i=0;i<2;i++) logBinding(outputs[i],buzz[i]);
    }
    return pressed;
}

// Read the hand in the same space as this frame’s HMD.
API int FrameAim(Vec *origin,Vec *direction,Vec *up) {
    if(!canAim || !input || !valid || recenter) return 0;
    InputPoseActionData_t data={0};
    int err=input->GetPoseActionDataForNextFrame(aim,ETrackingUniverseOrigin_TrackingUniverseSeated,
                                                &data,sizeof(data),0);
    int ok=!err && data.bActive && data.pose.bPoseIsValid && data.pose.bDeviceIsConnected;
    if(polls==1 || polls==300)
        LOG("Frame aim error %d active %d valid %d\n",err,data.bActive,ok);
    if(!ok) return 0;
    Matrix hand=relative(center,matrix(data.pose.mDeviceToAbsoluteTracking));
    // SteamVR points down -Z. Unity reflects the tracking space across XY.
    *origin=(Vec){hand.m[0][3],hand.m[1][3],-hand.m[2][3]};
    *up=(Vec){hand.m[0][1],hand.m[1][1],-hand.m[2][1]};
    *direction=(Vec){-hand.m[0][2],-hand.m[1][2],hand.m[2][2]};
    return 1;
}

// SteamVR requests shutdown through the scene event queue, independently
// of game input focus. Unity owns the normal save and teardown sequence.
API int FrameQuitRequested(void) {
    if(!compositor || !systemVR) return 0;
    struct VREvent_t event;
    while(systemVR->PollNextEvent(&event,sizeof(event))) {
        if(event.eventType==EVREventType_VREvent_Quit) {
            LOG("SteamVR requested exit\n");
            systemVR->AcknowledgeQuit_Exiting();
            return 1;
        }
    }
    return 0;
}
