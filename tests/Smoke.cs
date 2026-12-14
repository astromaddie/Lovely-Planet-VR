// Compile only into a disposable copy. Both poses for rendering are live.
// test.once enables a short input sequence in a fresh GOG profile.
using System.IO;
using UnityEngine;

public sealed partial class FrameVR
{
    static bool testing;
    static int age;

    static void TestInput()
    {
        if(age++==0 && File.Exists("test.once"))
        {
            File.Delete("test.once");
            testing=true;
        }
        if(!testing) return;
        buttons=0;
        x=y=turn=0;
        if(scene=="introscene" && tick==60) buttons=Select;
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
