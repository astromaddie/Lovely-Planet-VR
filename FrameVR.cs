using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed partial class FrameVR : MonoBehaviour
{
    const string Lib = "LPBridge";
    const CallingConvention C = CallingConvention.Cdecl;
    const int Size = 1728, Front = 1 << 12;
    static ButtonInput input;
    const float Near=.035f;
    const float GunScale = .30f;
    const float Tip = GunClearance.FlatReach * GunScale;

    [StructLayout(LayoutKind.Sequential)]
    struct Pose { public Quaternion rotation; public Vector3 position; }
    [DllImport(Lib, CallingConvention=C)] static extern void StartVR();
    [DllImport(Lib, CallingConvention=C)] static extern int Ready();
    [DllImport(Lib, CallingConvention=C)] static extern void ReadEye(int frame, int eye, out Pose pose, out Matrix4x4 projection, float near, float far);
    [DllImport(Lib, CallingConvention=C)] static extern void ReadHead(out Pose pose);
    [DllImport(Lib, CallingConvention=C)] static extern int SetEye(int i, IntPtr texture, float scale);
    [DllImport(Lib, CallingConvention=C)] static extern void UnityRenderEvent(int id);
    [DllImport(Lib, CallingConvention=C)] static extern void Recenter();
    [DllImport(Lib, CallingConvention=C)] static extern int FrameRead(out float x, out float y, out float dx, out float dy, out int viewAvailable);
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
    static CharacterController body;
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
#if LP_STEREO
        // With just one slot Unity polls the previous frame's GPU query
        // before the next WaitGetPoses, even when the mirror didn't flip.
        QualitySettings.maxQueuedFrames=2;
#endif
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

    float savedStep;
    void RestoreStep()
    {
        if(savedStep==0) return;
        Time.fixedDeltaTime=savedStep;
        savedStep=0;
    }

    void OnLevelWasLoaded(int index)
    {
        RestoreStep();
        Pause(false);
        tick=playFrames=0;
        heading=0;
        source=null;
        player=null;
        body=null;
        gun=null;
        if(arms!=null) Destroy(arms.mesh);
        arms=null;
        launches.Clear();
        level=false;
        scene=Application.loadedLevelName;
        grass=null;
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
            body=level ? player.GetComponent<CharacterController>() : null;
            gun=level ? LevelManagerScript.gun : null;
            Debug.Log("LPVR scene "+scene+" level="+level+" camera="+source+" player="+player);
        }
        for(int i=0;i<2;i++)
        {
            Matrix4x4 m;
            ReadEye(frame,i,out eyes[i],out m,Near,2200);
            Reflect(ref eyes[i]);
            projections[i]=m.transpose;
        }
        ReadHead(out head);
        Reflect(ref head);
        float vertical;
        int viewAvailable;
        buttons=FrameRead(out x,out y,out turn,out vertical,out viewAvailable);
        tracking=FrameAim(out hand,out direction,out up)!=0;
#if LP_TEST
        TestInput();
        if(testing) viewAvailable=1;
#endif
        pressed=input.Step(buttons,viewAvailable!=0,Time.realtimeSinceStartup,level,paused);
        if ((pressed & Center)!=0) Recenter();
        if ((pressed & Menu)!=0) Pause(!paused);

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
    public static bool GetBackKeyUp() { Poll(); return Down(Back); }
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
    public static bool Intro(string key) { return Down(Select|Fire|Back); }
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

    static Vector3 origin, aim;
    static float push;
    // Gun.pullTrigger asks for the spawn distance after Aim sets the pose.
    public static float Reach() { return Tip+push; }

    public static bool Aim(Gun item)
    {
        Poll();
        if(!level || !tracking || paused) return false;
        SetGun(item,source.transform.position,BaseRotation());
        origin=item.transform.position;
        aim=item.transform.forward;
        Bounds capsule=body.bounds;
        float depth=Vector3.Dot(origin-capsule.center,aim)+Tip;
        push=GunClearance.Push(depth,aim.y,capsule.extents.x,capsule.extents.y);
        return true;
    }

    static void SetGun(Gun item, Vector3 anchor, Quaternion basis)
    {
        Transform t=item.transform;
        t.localScale=Vector3.one*GunScale;
        t.rotation=basis*Quaternion.LookRotation(direction,up);
        t.position=anchor+basis*hand;
    }

    // Share the game's mesh and material. The temporary renderer has no
    // collider or rigidbody. Reuse it once the two positions coincide.
    sealed class Launch
    {
        public Bullet bullet;
        public Renderer original;
        public readonly MeshRenderer cube;
        public Vector3 tip;
        public int step;

        public Launch()
        {
            var obj=new GameObject("Shot");
            obj.AddComponent<MeshFilter>();
            cube=obj.AddComponent<MeshRenderer>();
            cube.enabled=false;
        }

        public void Draw()
        {
            if(!bullet) return;
            if(step<0 || !Paused()) step++;
            float fraction=GunClearance.DrawFraction(step);
            if(fraction>=1 || !bullet.refundable || !bullet.gameObject.activeInHierarchy || !original.enabled)
            {
                bullet=null;
                return;
            }
            var t=bullet.transform;
            cube.transform.position=Vector3.Lerp(tip,t.position,fraction);
            cube.transform.rotation=t.rotation;
            cube.transform.localScale=t.lossyScale;
            original.enabled=false;
            cube.enabled=true;
        }
    }

    static readonly List<Launch> launches=new List<Launch>();
    static void StartLaunch(Bullet bullet)
    {
        Launch slot=null;
        foreach(var l in launches)
        {
            if(l.bullet==bullet) l.bullet=null;
            if(!l.bullet) slot=l;
        }
        if(push<=0) return;
        if(slot==null)
        {
            slot=new Launch();
            launches.Add(slot);
        }
        slot.bullet=bullet;
        slot.original=bullet.renderer;
        slot.tip=origin+aim*Tip;
        slot.step=-1;
        slot.cube.gameObject.layer=bullet.gameObject.layer;
        slot.cube.GetComponent<MeshFilter>().sharedMesh=bullet.GetComponent<MeshFilter>().sharedMesh;
        slot.cube.sharedMaterial=slot.original.sharedMaterial;
    }

    static bool loggedShot;
    public static void Shot(Bullet bullet)
    {
        StartLaunch(bullet);
        if(loggedShot) return;
        loggedShot=true;
        Quaternion basis=BaseRotation();
        Debug.Log("LPVR shot gun="+origin.ToString("F4")+" aim="+(basis*direction).ToString("F4")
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

    // Unity otherwise draws a third world view and a third foreground pass
    // before WaitForEndOfFrame. Leave the cameras enabled for Camera.main.
    readonly Camera[] desktop=new Camera[4];
    readonly int[] masks=new int[4];
    int masked;

    // Each blade normally searches for Camera.main every update. Their
    // roots are static. Share the search and keep the game's LookAt target.
    Transform[] grass;
    Vector3 lastGrass;
    bool faced;

    // Reassigning the same scale costs about 35 ms on the snow tiles
    // alone. Vector3's == would also skip small changes as they sink.
    public static void SetScale(Transform item, Vector3 scale)
    {
        var old=item.localScale;
        if(old.x!=scale.x || old.y!=scale.y || old.z!=scale.z)
            item.localScale=scale;
    }

    void PrepareScenery()
    {
        var objects=FindObjectsOfType(typeof(GrassScript));
        grass=new Transform[objects.Length];
        for(int i=0;i<objects.Length;i++)
        {
            var g=(GrassScript)objects[i];
            if(!g.enabled) continue;
            grass[i]=g.transform;
            g.enabled=false;
        }
        faced=false;
        if(scene=="mainmenu")
        {
            // The menu has no rigidbodies or character controllers. Its
            // animations run in Update. Keep the 100 Hz step for the levels.
            savedStep=Time.fixedDeltaTime;
            Time.fixedDeltaTime=.1f;
        }
        BatchScenery();
    }

    void BatchScenery()
    {
        // Leave scripted and animated pieces independent, including children
        // of moving objects. Skip level shaders that deform local vertices.
        var scenery=new List<GameObject>();
        foreach(MeshFilter item in FindObjectsOfType(typeof(MeshFilter)))
        {
            var t=item.transform;
            var r=item.renderer;
            if(!r || !r.enabled || r.isPartOfStaticBatch) continue;
            if(level)
            {
                if(t.root.name!="Architecture") continue;
                bool fixedShader=true;
                foreach(var material in r.sharedMaterials)
                    if(!material || !material.shader || material.shader.name!="Self-Illumin/Diffuse")
                        fixedShader=false;
                if(!fixedShader) continue;
            }
            else if(!t.root.name.EndsWith("Scenery")) continue;
            while(t && !t.GetComponent<MonoBehaviour>() && !t.animation && !t.rigidbody
                  && !t.GetComponent<Animator>()) t=t.parent;
            if(!t) scenery.Add(item.gameObject);
        }
        if(scenery.Count>1) StaticBatchingUtility.Combine(scenery.ToArray(),null);
    }

    void LateUpdate()
    {
        if(!source || (!level && scene!="mainmenu")) return;
        if(grass==null) PrepareScenery();
        Vector3 cameraPosition=source.transform.position;
        if(!faced || lastGrass!=cameraPosition)
        {
            for(int i=0;i<grass.Length;i++)
                if(grass[i]) grass[i].LookAt(cameraPosition);
            lastGrass=cameraPosition;
            faced=true;
        }
        if(masked!=0 || Camera.allCamerasCount>desktop.Length) return;
        int count=Camera.GetAllCameras(desktop);
        for(int i=0;i<count;i++)
        {
            var c=desktop[i];
            if(c.targetTexture) continue;
            desktop[masked]=c;
            masks[masked++]=c.cullingMask;
            c.cullingMask=0;
        }
    }

    void RestoreCameras()
    {
        while(masked>0)
        {
            int i=--masked;
            if(desktop[i]) desktop[i].cullingMask=masks[i];
        }
    }

    bool combined;
    void Mirror()
    {
        float aspect=(float)Screen.width/Screen.height;
        float w=Mathf.Min(1,aspect), h=Mathf.Min(1,1/aspect);
        GL.PushMatrix();
        try
        {
            GL.LoadPixelMatrix(0,1,1,0);
            float scale=combined ? .5f : 1;
            Graphics.DrawTexture(new Rect(0,0,1,1),combined ? wide : targets[0],
                new Rect((.5f-.5f*w)*scale,.5f-.5f*h,w*scale,h),0,0,0,0);
        }
        finally { GL.PopMatrix(); }
    }

    void Render()
    {
        bool mirror=masked>0;
        RestoreCameras();
        Poll();
        if (!source) return;
#if LP_TEST
        Benchmark(0,TimingScene(),tick);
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
        view.nearClipPlane=Near;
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
                    if(tracking)
                    {
                        SetGun(gun,anchor,basis);
                        DrawArms(center,basis);
                    }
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
            foreach(var l in launches) l.Draw();
            DrawEyes(anchor,basis);
        }
        finally
        {
            foreach(var l in launches)
                if(l.cube.enabled)
                {
                    l.cube.enabled=false;
                    l.original.enabled=true;
                }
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
        if(mirror) Mirror();
    }

    void DrawEyes(Vector3 anchor, Quaternion basis)
    {
        int mask=source.cullingMask & ~Front;
#if LP_TEST
        Benchmark(1,0,0);
#endif
        combined=DrawStereo(anchor,basis,mask);
        if(!combined) DrawSeparate(anchor,basis,mask,false);
#if LP_TEST
        else if(ReferencePair()) DrawSeparate(anchor,basis,mask,true);
        Benchmark(3,0,0);
#endif
    }

    void DrawSeparate(Vector3 anchor,Quaternion basis,int mask,bool reference)
    {
        for(int i=0;i<2;i++)
        {
#if LP_TEST
            if(i==1) Benchmark(2,0,0);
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
#if LP_TEST
            if(reference) { CaptureReference(i,ptr,scene=="mainmenu" && tick==180 ? 0 : 1); continue; }
#endif
            if(ptr!=bound[i] && SetEye(i,ptr,1)!=0) bound[i]=ptr;
        }
    }

    void OnApplicationQuit()
    {
        RestoreStep();
        RestoreCameras();
        StopAllCoroutines();
        Pause(false);
        if(view) view.targetTexture=null;
        RenderTexture.active=null;
        UnityRenderEvent(3);
        if(wide) wide.Release();
        foreach(var target in targets) if(target) target.Release();
    }
}
