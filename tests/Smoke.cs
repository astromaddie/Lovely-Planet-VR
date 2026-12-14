// Compile only into a disposable copy. Both poses for rendering are live.
// test.once enables a short input sequence in a fresh GOG profile.
using System.IO;
using UnityEngine;
using System.Runtime.InteropServices;

public sealed partial class FrameVR
{
    static bool testing;
    static int age;
    static string mode;

    static void PointAt(Vector3 target)
    {
        hand=new Vector3(.29f,-.33f,.28f);
        direction=(Quaternion.Inverse(BaseRotation())*(target-source.transform.position)-hand).normalized;
        up=Vector3.up;
        tracking=true;
    }

    static string oldMusic;
    static void PointerInput()
    {
        if(scene=="introscene" && source)
            PointAt(source.transform.position+BaseRotation()*head.rotation*Vector3.forward*2);
        if(scene=="mainmenu" && instance.menu)
        {
            var m=instance.menu;
            if(tick==30) m.switchToMenu("world",0);
            if(tick==70) x=1;
            if(tick==85) x=-1;
            if(tick==200) buttons=Restart;
            if(tick==505) buttons=Back;
            if(tick==560) buttons=Fire;
            if(m.OptionsMenu.gameObject.activeInHierarchy)
            {
                foreach(var item in m.OptionsMenu.items)
                    if(item.name=="vsync") PointAt(item.position+BaseRotation()*BoardOffset);
                if(tick==355 || tick==375) buttons=Select;
                if(tick==345) CaptureScene(1);
                if(tick==395)
                {
                    oldMusic=m.OptionsMenu.musicText.text;
                    foreach(Transform t in m.OptionsMenu.transform)
                        if(t.name=="downarrow" && t.localPosition.y<0)
                            PointAt(t.position+BaseRotation()*BoardOffset);
                    buttons=Fire;
                }
                if(tick==475)
                {
                    Debug.Log("Control page music unchanged="+(oldMusic==m.OptionsMenu.musicText.text));
                    foreach(var t in m.OptionsMenu.items)
                        if(t.name=="credits") PointAt(t.position+BaseRotation()*BoardOffset);
                    buttons=Select;
                }
                if(tick==490)
                {
                    Debug.Log("Control credits="+m.CreditsChip.gameObject.activeInHierarchy);
                    PointAt(LinkPosition(source.transform.position+BaseRotation()*head.position,
                        Upright(BaseRotation()*head.rotation)));
                    buttons=Fire;
                }
            }
            else if(tick>90)
            {
                var list=instance.Islands();
                if(list)
                {
                    int index=0;
                    if(GameManagerScript.currentWorld=="city")
                    {
                        if(tick==580) list.setActiveLength(2);
                        if(tick>580) index=1;
                        if(tick==725) buttons=Select;
                    }
                    PointAt(list.getItemPosition(index));
                }
            }
        }
        if(level)
        {
            if(tick==30 || tick==80)
            {
                var t=source.transform.Find("Frontend/ReadyControls/start");
                if(t) PointAt(source.transform.position+BaseRotation()*head.position+
                    Upright(BaseRotation()*head.rotation)*source.transform.InverseTransformPoint(t.position));
                buttons=Fire;
            }
            if(tick>=100 && tick<113) turn=1;
            if(tick==135) buttons=Menu;
            if(tick>135 && tick<180)
            {
                var basis=BaseRotation();
                var center=source.transform.position+basis*head.position;
                PointAt(LinkPosition(center,Upright(basis*head.rotation)));
                if(tick==170) buttons=Fire;
            }
            if(tick==120 || tick==150 || tick==190)
                Debug.Log("Control "+tick+" "+LevelManagerScript.gameState+" yaw="+heading+" pause="+paused);
            if(tick==200) LevelManagerScript.exitReached();
            if(tick==325 || tick==370)
            {
                PointAt(source.transform.position+BaseRotation()*head.position+
                    Upright(BaseRotation()*head.rotation)*Vector3.forward*2);
                buttons=Select;
            }
            if(tick==410) Application.Quit();
        }
        if(age>=1370) Application.Quit();
    }

    [DllImport(Lib, CallingConvention=C)] static extern void Benchmark(int stage,int scene,int update);

    [DllImport(Lib, CallingConvention=C)] static extern void CaptureReference(int eye,System.IntPtr texture,int level);

    bool ReferencePair()
    {
        if(mode!="capture" && mode!="pointer" && mode!="controls") return false;
        if(scene=="mainmenu") return tick==180 || (mode=="pointer" && tick==345);
        return (mode=="capture" || mode=="controls") && level && LevelManagerScript.gameState==GameState.gsPlaying && playFrames==119;
    }

    static int TimingScene()
    {
        if(!level) return scene=="mainmenu" ? 1 : 0;
        return scene=="bombsquad" ? 3 : scene=="hetro" ? 4 : 2;
    }

    static void TimingInput()
    {
        if(scene=="mainmenu" && instance.menu)
        {
            if(tick==20) instance.menu.switchToMenu("world",0);
            var list=instance.Islands();
            if(list) PointAt(list.getItemPosition(0));
            if(tick==(mode=="motion" ? 80 : 510))
            {
                GameManagerScript.currentWorld="village";
                GameManagerScript.loadLevel("plato");
            }
        }
        if(level)
        {
            tracking=true;
            hand=new Vector3(.24f,-.24f,.36f);
            direction=Quaternion.Euler(3,12,0)*Vector3.forward;
            up=Vector3.up;
            if(mode=="motion")
            {
                if(tick>=160 && tick<445) y=.8f;
                if(tick==215 || tick==385) turn=1;
                if(tick==300) turn=-1;
                if(tick==175 || tick==330) buttons=Jump;
            }
            else if(tick==100) turn=-1;
            if(tick==85 || tick%40==0) buttons=Fire;
            if(tick%120==60)
                Debug.Log("Benchmark "+scene+" "+tick+" "+LevelManagerScript.gameState
                    +" enemies="+LevelManagerScript.numEnemies+" position="+player.position+" yaw="+player.eulerAngles.y);
            if(tick==510)
            {
                if(mode=="motion" && scene=="plato") GameManagerScript.loadLevel("bombsquad");
                else if(mode=="motion" && scene=="bombsquad")
                {
                    GameManagerScript.currentWorld="mountains";
                    GameManagerScript.loadLevel("hetro");
                }
                else Application.Quit();
            }
        }
        if(age>1900) Application.Quit();
    }

    static void SweepInput()
    {
        if(scene=="mainmenu" && tick==80)
        {
            GameManagerScript.currentWorld="city";
            GameManagerScript.loadLevel("jumping");
        }
        if(age>650) Application.Quit();
        if(!level) return;
        tracking=true;
        var yaw=Quaternion.Euler(0,head.rotation.eulerAngles.y,0);
        float a=(tick-100)*Mathf.PI/120;
        hand=head.position+yaw*new Vector3(.69f*Mathf.Cos(a),-.24f-.16f*Mathf.Sin(a),
                                            .46f+.13f*Mathf.Cos(2*a));
        var q=yaw*Quaternion.Euler(20*Mathf.Sin(a),45*Mathf.Cos(a),95*Mathf.Sin(2*a));
        direction=q*Vector3.forward;
        up=q*Vector3.up;
        if(tick==160) turn=1;
        if(tick==280) Recenter();
        if(tick==341) Application.Quit();
    }

    // Read back the actual cap centres and one rim vertex in body space.
    // This catches a stale pose, a detached hand or a roll at vertical.
    readonly Vector3[] lastRim=new Vector3[2];
    readonly float[] lastLength=new float[2];
    int sweepFrames;
    void CheckSweep(Vector3 center,Quaternion basis)
    {
        if(tick<100 || tick>340) return;
        var model=gun.transform.Find("sunshineGun/arms");
        var hands=gun.transform.Find("sunshineGun/hands");
        var v=model.GetComponent<MeshFilter>().sharedMesh.vertices;
        var inv=Quaternion.Inverse(basis*Quaternion.Euler(0,head.rotation.eulerAngles.y,0));
        for(int side=0;side<2;side++)
        {
            int k=side==0 ? -193 : 0;
            var a=model.TransformPoint(v[350+k]);
            var b=model.TransformPoint(v[337+k]);
            var rim=inv*(model.TransformPoint(v[354+k])-a);
            var shoulder=new Vector3(side==0 ? -.21f : .21f,-.24f,-.06f);
            var grip=side==0 ? new Vector3(-.139f,-.728f,-.062f) : new Vector3(.13f,-.061f,-.095f);
            float length=(b-a).magnitude;
            if(!((inv*(a-center)-shoulder).magnitude<.00005f &&
                 (hands.TransformPoint(grip)-b).magnitude<.00005f &&
                 Mathf.Abs(rim.magnitude-.015887f)<.00005f &&
                 (tick==100 || (Vector3.Angle(lastRim[side],rim)<5 &&
                                Mathf.Abs(length-lastLength[side])<.02f))))
                Debug.LogError("Arm sweep failed at "+tick+" side "+side);
            lastLength[side]=length;
            lastRim[side]=rim;
        }
        if(++sweepFrames==241) Debug.Log("Arm sweep finished at "+tick);
    }

    static bool returning;
    static float holdStart, runStart;
    static int backCount;
    static void ControlInput()
    {
        if((pressed & Back)!=0) backCount++;
        if((pressed & Center)!=0)
            Debug.Log("Controls recentred after "+(Time.realtimeSinceStartup-holdStart)+" s");
        if(age>1600) Application.Quit();
        if(scene=="mainmenu" && instance.menu)
        {
            if(returning)
            {
                Debug.Log("Controls returned to main menu");
                Application.Quit();
                return;
            }
            var m=instance.menu;
            if(tick==20) m.switchToMenu("world",0);
            if(tick==200 || tick==400) buttons=Restart;
            if(tick==300) buttons=Back;
            if(tick>=500 && tick<510) buttons=View;
            if(tick==290 || tick==360 || tick==490 || tick==505 || tick==570)
                Debug.Log("Controls "+tick+" options="+m.OptionsMenu.gameObject.activeInHierarchy);
            if(tick==600)
            {
                GameManagerScript.currentWorld="city";
                GameManagerScript.loadLevel("jumping");
            }
        }
        if(!level) return;
        tracking=true;
        hand=new Vector3(.24f,-.24f,.36f);
        direction=Vector3.forward;
        up=Vector3.up;
        if(tick==45 || tick==100 || tick==515 || tick==560) buttons=Fire;
        if(tick==240) buttons=Back;
        if(tick==250)
        {
            // A physical press with no source produces no action bits.
            if(File.ReadAllText("lp_frame.json").Contains("/input/bumper"))
                Debug.LogError("Unexpected bumper binding");
            else Debug.Log("Controls left bumper unbound");
        }
        if(tick==275) holdStart=Time.realtimeSinceStartup;
        if(tick==260 || tick==450) buttons=Menu;
        if(tick>=275 && tick<435) buttons=View;
        // City 1 goes straight back into play. Its start time changes
        // on reset even though the scene clock and game state carry on.
        if(tick==470)
        {
            runStart=LevelManagerScript.currentTime;
            buttons=Restart;
        }
        if(tick==471)
        {
            float start=LevelManagerScript.currentTime;
            if(start<=runStart || Time.timeSinceLevelLoad-start>.1f)
                Debug.LogError("Controls X failed to restart");
            else Debug.Log("Controls X reset start time from "+runStart+" to "+start);
        }
        if(tick==605 || tick==630) buttons=View;
        if(tick==630) returning=true;
        if(tick>=230 && tick%10==1)
            Debug.Log("Controls "+tick+" "+LevelManagerScript.gameState+" pause="+paused+
                      " time="+Time.timeSinceLevelLoad+" previous events="+pressed+" backs="+backCount);
    }

    static void TestInput()
    {
        if(age++==0 && File.Exists("test.once"))
        {
            mode=File.ReadAllText("test.once").Trim();
            File.Delete("test.once");
            testing=true;
        }
        if(!testing) return;
        buttons=0;
        x=y=turn=0;
        // A live controller pointing away from Skip would swallow the
        // scripted click. Only use the hand where the script places it.
        tracking=false;
        if(scene=="introscene" && tick==60) buttons=Select;
        if(mode=="controls") { ControlInput(); return; }
        if(mode=="sweep") { SweepInput(); return; }
        if(mode=="bench" || mode=="profile" || mode=="capture" || mode=="motion") { TimingInput(); return; }
        if(mode=="pointer") { PointerInput(); return; }
        if(scene=="mainmenu")
        {
            if(tick==85) x=1;
            if(tick==115) x=-1;
            if(tick==225 || tick==305 || tick==400) buttons=Select;
        }
        if(scene=="world1Intro" && tick%50==20) buttons=Fire;
        if(level)
        {
            tracking=true;
            hand=new Vector3(.24f,-.24f,.36f);
            Quaternion aim=Quaternion.Euler(3,12,0);
            direction=aim*Vector3.forward;
            up=aim*Vector3.up;
            if(tick==45 || tick==100) buttons=Fire;
            if(tick>=160 && tick<173) turn=1;
            if(tick>=175 && tick<210) y=1;
            if(tick==210 || tick==211) buttons=Select;
            if(tick==238) buttons=Menu;
            if(tick==290) buttons=Menu;
            if(tick==420) buttons=Restart;
            if(tick==460 || tick==461) buttons=Jump;
            if(tick%20==10)
                Debug.Log("Control "+tick+" "+LevelManagerScript.gameState+" "+player.position.ToString("F3")
                    +" yaw="+heading+" time="+Time.timeSinceLevelLoad+" pause="+paused);
            if(tick==670) Application.Quit();
        }
        if(age==1750) Application.Quit();
    }
}
