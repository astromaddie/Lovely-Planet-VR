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
        if(mode!="capture" && mode!="pointer") return false;
        if(scene=="mainmenu") return tick==180 || (mode=="pointer" && tick==345);
        return mode=="capture" && level && LevelManagerScript.gameState==GameState.gsPlaying && playFrames==119;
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
            if(tick==238) buttons=Back;
            if(tick==290) buttons=Menu;
            if(tick==358) buttons=Center;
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
