using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed partial class FrameVR : MonoBehaviour
{
    const string Lib = "LPBridge";
    const CallingConvention C = CallingConvention.Cdecl;
    const int Size = 1728, Front = 1 << 12;
    const int Select=1, Back=2, Restart=4, Jump=8, Fire=16, Center=32, Menu=64, View=128;
    const float GunScale = .18f;

    [StructLayout(LayoutKind.Sequential)]
    struct Pose { public Quaternion rotation; public Vector3 position; }
    [DllImport(Lib, CallingConvention=C)] static extern void StartVR();
    [DllImport(Lib, CallingConvention=C)] static extern int Ready();
    [DllImport(Lib, CallingConvention=C)] static extern void ReadEye(int frame, int eye, out Pose pose, out Matrix4x4 projection, float near, float far);
    [DllImport(Lib, CallingConvention=C)] static extern void ReadHead(out Pose pose);
    [DllImport(Lib, CallingConvention=C)] static extern int SetEye(int i, IntPtr texture, float scale);
    [DllImport(Lib, CallingConvention=C)] static extern void UnityRenderEvent(int id);
    [DllImport(Lib, CallingConvention=C)] static extern void Recenter();
    [DllImport(Lib, CallingConvention=C)] static extern int FrameRead(out float x, out float y, out float dx, out float dy);
    [DllImport(Lib, CallingConvention=C)] static extern int FrameAim(out Vector3 p, out Vector3 d, out Vector3 up);
    [DllImport(Lib, CallingConvention=C)] static extern int FrameQuitRequested();
    [DllImport(Lib, CallingConvention=C)] static extern void CaptureScene(int level);

    static FrameVR instance;
    static int frame=-1, buttons, pressed, tick, nav;
    static float x,y,turn,heading;
    static SnapTurn snap;
    static bool navReady=true, paused, tracking, level;
    static Vector3 hand, direction, up;
    static Pose head;
    static readonly Pose[] eyes = new Pose[2];
    static readonly Matrix4x4[] projections = new Matrix4x4[2];
    static Camera source;
    static Transform player;
    static Gun gun;
    static string scene;
    readonly RenderTexture[] targets = new RenderTexture[2];
    readonly IntPtr[] bound = new IntPtr[2];
    Camera view;
    TextMesh label, shadow;
    MainMenuScript menu;
    GUILayer gui;
    string levelName;
    int playFrames;

    public static void Boot()
    {
        if (instance) return;
        StartVR();
        if (Ready()==0)
        {
            Debug.LogError("LPVR: OpenVR unavailable. Launch the VR copy from Steam.");
            Application.Quit();
            return;
        }
        var root = new GameObject("Lovely Planet VR");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<FrameVR>();
    }

    IEnumerator Start()
    {
        Application.runInBackground=true;
        QualitySettings.antiAliasing=0;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        view=gameObject.AddComponent<Camera>();
        view.enabled=false;
        gui=view.gameObject.AddComponent<GUILayer>();
        for(int i=0;i<2;i++)
        {
            targets[i]=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGB32);
            targets[i].Create();
        }
        var wait=new WaitForEndOfFrame();
        while(true)
        {
            yield return wait;
            Render();
        }
    }

    static void Reflect(ref Pose p)
    {
        p.position.z=-p.position.z;
        p.rotation.x=-p.rotation.x;
        p.rotation.y=-p.rotation.y;
    }

    static void Pause(bool value)
    {
        if (paused==value) return;
        paused=value;
        Time.timeScale=paused ? 0 : 1;
        AudioListener.pause=paused;
    }

    void OnLevelWasLoaded(int index)
    {
        Pause(false);
        tick=playFrames=0;
        heading=0;
        source=null;
        player=null;
        gun=null;
        level=false;
        scene=Application.loadedLevelName;
        menu=null;
        stickControl=false;
        if(scene=="mainmenu") menu=FindObjectOfType(typeof(MainMenuScript)) as MainMenuScript;
    }

    void Update() { Poll(); }

    // Whichever game script asks first owns this frame's single pose sample.
    static void Poll()
    {
        if (!instance || frame==Time.frameCount) return;
        frame=Time.frameCount;
        tick++;
        if (FrameQuitRequested()!=0) { Application.Quit(); return; }
        if (!source || !source.enabled || !source.gameObject.activeInHierarchy)
        {
            source=Camera.main;
            if (!source)
            {
                var fly=GameObject.Find("Fly Camera");
                if(fly) source=fly.camera;
            }
            scene=Application.loadedLevelName;
            player=source ? source.transform.parent : null;
            level=player && player.GetComponent<FPSInputController>();
            gun=level ? LevelManagerScript.gun : null;
            Debug.Log("LPVR scene "+scene+" level="+level+" camera="+source+" player="+player);
        }
        for(int i=0;i<2;i++)
        {
            Matrix4x4 m;
            ReadEye(frame,i,out eyes[i],out m,.035f,2200);
            Reflect(ref eyes[i]);
            projections[i]=m.transpose;
        }
        ReadHead(out head);
        Reflect(ref head);
        float vertical;
        int old=buttons;
        buttons=FrameRead(out x,out y,out turn,out vertical);
        tracking=FrameAim(out hand,out direction,out up)!=0;
#if LP_TEST
        TestInput();
#endif
        pressed=buttons & ~old;
        if ((pressed & Center)!=0) Recenter();
        if (level && (pressed & (Menu|Back))!=0) Pause(!paused);

        heading+=snap.Step(turn,level && !paused);
        nav=0;
        if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(y))<.3f) navReady=true;
        if ((!level || paused) && navReady && Mathf.Max(Mathf.Abs(x),Mathf.Abs(y))>.55f)
        {
            nav=Mathf.Abs(y)>Mathf.Abs(x) ? (y>0 ? 2 : -2) : (x>0 ? 1 : -1);
            navReady=false;
        }
        instance.Point();
        if(tick==12) Debug.Log("LPVR "+scene+" HMD "+head.position+" "+head.rotation.eulerAngles+" hand="+tracking);
    }

    public static bool Paused() { return paused || Time.deltaTime<=0; }
    static bool Down(int mask) { Poll(); return (pressed & mask)!=0; }
    public static bool GetTriggerKeyDown()
    {
        Poll();
        if(!level) return Down(Select|Fire);
        if(paused) return false;
        if(LevelManagerScript.gameState==GameState.gsPlaying) return tracking && Down(Fire);
        return Down(Select|Fire);
    }
    public static bool GetJumpKey() { Poll(); return !paused && (buttons & (Select|Jump))!=0; }
    public static bool GetBackKeyUp() { Poll(); return Down(level ? View : Back|Menu|View); }
    public static bool GetRestartKeyUp()
    {
        return Down(Restart) && !paused && LevelManagerScript.gameState!=GameState.gsReady;
    }
    public static bool GetLookKeyUp()
    {
        return Down(Restart) && !paused && (!level || LevelManagerScript.gameState==GameState.gsReady);
    }
    public static bool GetLeftKeyUp() { Poll(); return nav==-1; }
    public static bool GetRightKeyUp() { Poll(); return nav==1; }
    public static bool GetUpKeyUp() { Poll(); return nav==2; }
    public static bool GetDownKeyUp() { Poll(); return nav==-2; }
    public static bool Intro(string key) { return Down(Select|Fire|Menu|Back); }
    // Ignore emulated joystick and mouse axes. SteamVR owns both sticks.
    public static float Axis(string axis) { return 0; }
    public static void ResetTurn() { heading=0; }

    static Quaternion BaseRotation()
    {
        if (level) return player.rotation*Quaternion.Euler(0,heading,0);
        Quaternion rotation=source.transform.rotation;
        return scene=="mainmenu" ? Quaternion.Euler(0,rotation.eulerAngles.y,0) : rotation;
    }

    public static Vector3 Move(Vector3 original)
    {
        Poll();
        if(!level || paused || LevelManagerScript.gameState!=GameState.gsPlaying) return Vector3.zero;
        var yaw=Quaternion.Euler(0,head.rotation.eulerAngles.y,0);
        return BaseRotation()*yaw*Vector3.ClampMagnitude(new Vector3(x,0,y),1);
    }

    public static float Reach() { return 2.25f*GunScale; }
    static Vector3 origin;
    public static bool Aim(Gun item)
    {
        Poll();
        if(!level || !tracking || paused) return false;
        SetGun(item,source.transform.position,BaseRotation());
        return true;
    }

    static void SetGun(Gun item, Vector3 anchor, Quaternion basis)
    {
        Transform t=item.transform;
        t.localScale=Vector3.one*GunScale;
        t.position=anchor+basis*hand;
        t.rotation=basis*Quaternion.LookRotation(direction,up);
        origin=t.position;
    }

    static bool loggedShot;
    public static void Shot(Bullet bullet)
    {
        if(loggedShot) return;
        loggedShot=true;
        Quaternion basis=BaseRotation();
        Debug.Log("LPVR shot hand="+origin.ToString("F4")+" aim="+(basis*direction).ToString("F4")
            +" head="+(basis*head.rotation*Vector3.forward).ToString("F4")
            +" spawn="+bullet.transform.position.ToString("F4")+" velocity="+bullet.rigidbody.velocity.ToString("F4"));
    }

    TextMesh Text(string name, Font font, Color color)
    {
        var obj=new GameObject(name);
        obj.layer=12;
        var mesh=obj.AddComponent<TextMesh>();
        mesh.font=font;
        mesh.renderer.sharedMaterial=font.material;
        mesh.renderer.material.renderQueue=name=="Time" ? 3999 : 3998;
        mesh.anchor=TextAnchor.MiddleCenter;
        mesh.fontSize=56;
        mesh.characterSize=.018f;
        mesh.color=color;
        return mesh;
    }

    void Hud(Vector3 center, Quaternion facing)
    {
        if (!label)
        {
            var font=Resources.GetBuiltinResource(typeof(Font),"Arial.ttf") as Font;
            label=Text("Time",font,new Color(.19f,.04f,.25f));
            shadow=Text("Outline",font,Color.white);
            string world=GameManagerScript.currentWorld;
            levelName=Char.ToUpper(world[0])+world.Substring(1)+" "+(GameManagerScript.getLevelIndexInWorld(world,scene)+1);
        }
        bool playing=LevelManagerScript.gameState==GameState.gsPlaying;
        label.renderer.enabled=shadow.renderer.enabled=playing || paused;
        if(!playing && !paused) return;
        float time=Time.timeSinceLevelLoad-LevelManagerScript.currentTime;
        label.text=shadow.text=levelName+"     "+(paused ? "Paused" : time.ToString("F2"));
        label.transform.rotation=shadow.transform.rotation=facing;
        label.transform.position=center+facing*new Vector3(0,.56f,1.55f);
        shadow.transform.position=label.transform.position+facing*new Vector3(.004f,-.005f,.001f);
    }

    void Render()
    {
        Poll();
        if (!source) return;
#if LP_TEST
        Benchmark(0,level ? 2 : scene=="mainmenu" ? 1 : 0,tick);
#endif
        if (QualitySettings.vSyncCount!=0) QualitySettings.vSyncCount=0;
        if (Application.targetFrameRate!=-1) Application.targetFrameRate=-1;
        var tr=source.transform;
        Vector3 anchor=tr.position;
        Quaternion basis=BaseRotation(), saved=tr.rotation;
        Vector3 center=anchor+basis*head.position;
        Quaternion gaze=basis*head.rotation;
        Quaternion facing=Upright(gaze);
        Transform options=null;
        Vector3 oldPosition=Vector3.zero;
        view.CopyFrom(source);
        view.enabled=false;
        gui.enabled=scene=="introscene";
        view.nearClipPlane=.035f;
        view.farClipPlane=2200;
        view.rect=new Rect(0,0,1,1);
        try
        {
            if (level)
            {
                // Move camera children once about the head centre. The gun
                // uses the tracking origin, independent of either eye.
                Hud(center,facing);
                tr.position=center;
                tr.rotation=facing;
                if(!gun) gun=LevelManagerScript.gun;
                if(gun)
                {
                    if(tracking) SetGun(gun,anchor,basis);
                    else gun.transform.localScale=Vector3.zero;
                }
            }
            if(menu && menu.OptionsMenu && menu.OptionsMenu.gameObject.activeInHierarchy)
            {
                // The flat camera is almost touching the options board.
                options=menu.OptionsMenu.transform;
                oldPosition=options.position;
                options.position+=basis*BoardOffset;
            }
            DrawPointer(center,facing);
            DrawEyes(anchor,basis);
        }
        finally
        {
            if(beam) beam.gameObject.SetActive(false);
            if(options) options.position=oldPosition;
            view.targetTexture=null;
            RenderTexture.active=null;
            if(level)
            {
                tr.position=anchor;
                tr.rotation=saved;
                if(gun && tracking) SetGun(gun,anchor,basis);
            }
        }
        if(level && LevelManagerScript.gameState==GameState.gsPlaying && ++playFrames==120)
            CaptureScene(1);
        if(scene=="mainmenu" && tick==180) CaptureScene(0);
        UnityRenderEvent(1);
    }

    void DrawEyes(Vector3 anchor, Quaternion basis)
    {
        int mask=source.cullingMask & ~Front;
        for(int i=0;i<2;i++)
        {
#if LP_TEST
            Benchmark(1+i,0,0);
#endif
            RenderTexture target=targets[i];
            view.targetTexture=target;
            view.transform.position=anchor+basis*eyes[i].position;
            view.transform.rotation=basis*eyes[i].rotation;
            view.projectionMatrix=projections[i];
            view.clearFlags=source.clearFlags;
            view.cullingMask=mask;
            view.Render();
            if(level || scene=="mainmenu" || pointing)
            {
                view.clearFlags=CameraClearFlags.Depth;
                view.cullingMask=Front;
                view.Render();
            }
            var ptr=target.GetNativeTexturePtr();
            if(ptr!=bound[i] && SetEye(i,ptr,1)!=0) bound[i]=ptr;
        }
#if LP_TEST
        Benchmark(3,0,0);
#endif
    }

    void OnApplicationQuit()
    {
        StopAllCoroutines();
        Pause(false);
        if(view) view.targetTexture=null;
        RenderTexture.active=null;
        UnityRenderEvent(3);
        foreach(var target in targets) if(target) target.Release();
    }
}
