using UnityEngine;

public sealed partial class FrameVR
{
    enum Action { None, Island, Option, Page, Options, Back, Resume, Look, Retry, Home, Advance, Scroll }
    static readonly Vector3 BoardOffset = new Vector3(0,.28f,1.4f);
    bool stickControl, pointing;
    Vector3 restHand, restDirection;
    Ray ray;
    MenuHit hit;
    Action action;
    int option = -1, slide;
    Vector3 normal;
    LineRenderer beam;
    Transform marker;
    TextMesh link, linkShadow;
    string caption;

    static Quaternion Upright(Quaternion gaze)
    {
        return Quaternion.LookRotation(gaze*Vector3.forward,Vector3.up);
    }

    void Target(Vector3 position, Quaternion rotation, float w, float h, Action kind, int index=0)
    {
        Quaternion inverse=Quaternion.Inverse(rotation);
        Vector3 p=inverse*(ray.origin-position), d=inverse*ray.direction;
        if (!hit.Test(p.x,p.y,p.z,d.x,d.y,d.z,w,h,index)) return;
        normal=rotation*Vector3.forward;
        if (Vector3.Dot(normal,ray.direction)>0) normal=-normal;
        action=kind;
    }

    static Vector3 LinkPosition(Vector3 center, Quaternion facing)
    {
        return center+facing*new Vector3(-.92f,-.32f,1.55f);
    }

    void Link(string text, Action kind, Vector3 center, Quaternion facing)
    {
        caption=text;
        Target(LinkPosition(center,facing),facing,.26f,.085f,kind);
    }

    Transform moreOptions, firstOptions;
    int musicRow, resolutionRow;

    void BoardLinks(OptionsMenuScript board, Vector3 offset)
    {
        // These two labels and the arrows below them aren't in items.
        // Scroll to the first setting on the next sheet without changing it.
        if(!moreOptions)
        {
            foreach(Transform t in board.transform)
            {
                if(t.name!="options" || !t.GetComponent<TextMesh>()) continue;
                if(t.localPosition.y<0) moreOptions=t;
                else firstOptions=t;
            }
            musicRow=resolutionRow=-1;
            for(int i=0;i<board.items.Length;i++)
            {
                if(board.items[i].name=="music") musicRow=i;
                if(board.items[i].name=="resolution") resolutionRow=i;
            }
        }
        PageTarget(moreOptions,offset,musicRow);
        PageTarget(firstOptions,offset,resolutionRow);
    }

    void PageTarget(Transform t, Vector3 offset, int index)
    {
        if(!t || index<0 || !t.gameObject.activeInHierarchy) return;
        Target(t.position+offset-t.up*.08f,t.rotation,.23f,.17f,Action.Page,index);
    }

    MenuScript Islands()
    {
        if(!menu || menu.menusHashtable==null || GameManagerScript.currentWorld==null) return null;
        return menu.menusHashtable[GameManagerScript.currentWorld] as MenuScript;
    }

    void MenuTargets(Vector3 center, Quaternion facing, Quaternion basis)
    {
        if(!menu) return;
        if(menu.CreditsChip.gameObject.activeInHierarchy)
        {
            Link("Back",Action.Back,center,facing);
            Target(center+facing*new Vector3(0,.29f,1.7f),facing,.8f,.29f,Action.Scroll,2);
            Target(center+facing*new Vector3(0,-.29f,1.7f),facing,.8f,.29f,Action.Scroll,-2);
            return;
        }
        var board=menu.OptionsMenu;
        if(board.gameObject.activeInHierarchy)
        {
            Link("Back",Action.Back,center,facing);
            BoardLinks(board,basis*BoardOffset);
            // The options are individually rotated pieces of text on several
            // sheets. Include exactly the translation applied in Render.
            for(int i=0;i<board.items.Length;i++)
            {
                var t=board.items[i];
                if(!t.gameObject.activeInHierarchy) continue;
                Target(t.position+basis*BoardOffset,t.rotation,.69f,
                       t.name=="resolution" || t.name=="framelimit" ? .245f : .2f,Action.Option,i);
            }
            return;
        }
        bool world=GameManagerScript.currentWorld=="world";
        Link(world ? "Options" : "Back",world ? Action.Options : Action.Back,center,facing);
        MenuScript list=Islands();
        if(!list) return;
        int count=list.getActiveLength();
        for(int i=0;i<count;i++)
            Target(list.getItemPosition(i),Quaternion.identity,2.65f,1.65f,Action.Island,i);
    }

    // The ready screen and results move with the camera children in Render.
    void Prompt(Transform root, string name, Action kind, Vector3 center, Quaternion facing)
    {
        var t=root.Find(name);
        if(!t || !t.gameObject.activeInHierarchy) return;
        Vector3 local=source.transform.InverseTransformPoint(t.position);
        Target(center+facing*local,facing,.21f,.19f,kind);
    }

    void LevelTargets(Vector3 center, Quaternion facing)
    {
        if(paused)
        {
            Target(center+facing*new Vector3(0,.56f,1.55f),facing,.42f,.085f,Action.Resume);
            Link("Resume",Action.Resume,center,facing);
            return;
        }
        var front=source.transform.Find("Frontend");
        if(front)
        {
            Prompt(front,"ReadyControls/lookahead",Action.Look,center,facing);
            Prompt(front,"ReadyControls/start",Action.Advance,center,facing);
            Prompt(front,"Controls/try-again",Action.Retry,center,facing);
            Prompt(front,"Controls/main-menu",Action.Home,center,facing);
            Prompt(front,"Controls/conttext",Action.Advance,center,facing);
        }
        // The scorecard itself advances too, including its reveal animation.
        Target(center+facing*Vector3.forward*2.5f,facing,.94f,.85f,Action.Advance);
    }

    void Point()
    {
        pointing=false;
        caption=null;
        option=-1;
        slide=0;
        if(!source || (level && !paused && LevelManagerScript.gameState==GameState.gsPlaying))
        {
            stickControl=false;
            return;
        }
        if(!tracking) { stickControl=false; return; }
        if(nav!=0)
        {
            stickControl=true;
            restHand=hand;
            restDirection=direction;
        }
        if(stickControl && (hand-restHand).sqrMagnitude<.0064f &&
           Vector3.Dot(direction,restDirection)>.9945f) return;
        stickControl=false;
        pointing=true;
        Quaternion basis=BaseRotation(), facing=Upright(basis*head.rotation);
        Vector3 anchor=source.transform.position, center=anchor+basis*head.position;
        ray=new Ray(anchor+basis*hand,basis*direction);
        hit=new MenuHit();
        action=Action.None;
        if(scene=="mainmenu") MenuTargets(center,facing,basis);
        else if(level) LevelTargets(center,facing);
        else
        {
            Link(scene=="introscene" ? "Skip" : "Next",Action.Advance,center,facing);
            Target(center+facing*Vector3.forward*2,facing,1.7f,1.3f,Action.Advance);
        }

        if((pressed & (Select|Fire))==0) return;
        // Only a hit may confirm a menu item. Don't change the game's cursor
        // on hover. That would move the entire board away from the hand.
        if(action!=Action.Advance) pressed &= ~(Select|Fire);
        switch(action)
        {
            case Action.None: return;
            case Action.Island:
                var list=Islands();
                menu.cursorMoveBy(hit.index-list.getHighlight());
                if(list.getHighlight()!=hit.index) return;
                Debug.Log("LPVR selected "+GameManagerScript.currentWorld+" item "+list.getHighlight()
                    +" at "+list.getSelectedItemPosition().ToString("F3"));
                pressed|=Select;
                break;
            case Action.Page: case Action.Option:
                option=hit.index;
                break;
            case Action.Scroll: nav=hit.index; break;
            case Action.Options: case Action.Look: case Action.Retry: pressed|=Restart; break;
            case Action.Back: pressed|=Back; break;
            case Action.Home: pressed|=Back; break;
            case Action.Resume: Pause(false); pointing=false; caption=null; break;
        }
        Debug.Log("LPVR pointed "+scene+" "+action+" index="+hit.index+" at "+ray.GetPoint(hit.distance).ToString("F3"));
    }

    public static void OptionInput(OptionsMenuScript board, ref int selected)
    {
        Poll();
        if(!instance || instance.option<0 || board!=instance.menu.OptionsMenu) return;
        int next=instance.option;
        if(selected!=next)
        {
            selected=next;
            board.highlightChanged();
        }
        string name=board.items[next].name;
        if(instance.action==Action.Page)
        {
            Debug.Log("LPVR scrolled to "+name);
            return;
        }
        int side=instance.hit.horizontal<0 ? -1 : 1;
        switch(name)
        {
            case "music": case "sensei": instance.slide=side; break;
            case "exit": case "credits": case "cuntconfig": pressed|=Select; break;
            case "resolution":
                if(Mathf.Abs(instance.hit.horizontal)<.3f) pressed|=Select;
                else nav=side;
                break;
            default: nav=side; break;
        }
        Debug.Log("LPVR selected option "+selected+" "+name);
    }

    public static bool HoldLeft() { Poll(); return instance.slide<0 || x<-.55f; }
    public static bool HoldRight() { Poll(); return instance.slide>0 || x>.55f; }
    public static bool HoldUp() { Poll(); return nav==2; }
    public static bool HoldDown() { Poll(); return nav==-2; }

    void CreatePointer()
    {
        var root=new GameObject("Menu laser");
        root.layer=12;
        beam=root.AddComponent<LineRenderer>();
        beam.useWorldSpace=true;
        beam.SetVertexCount(2);
        var ink=new Material(Shader.Find("Sprites/Default"));
        ink.renderQueue=4000;
        beam.sharedMaterial=ink;
        marker=new GameObject("Hit").transform;
        marker.parent=root.transform;
        marker.gameObject.layer=12;
        const int n=32;
        var vertices=new Vector3[n+1];
        var indices=new int[n*3];
        for(int i=0;i<n;i++)
        {
            float a=2*Mathf.PI*i/n;
            vertices[i+1]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
            indices[i*3+1]=i+1;
            indices[i*3+2]=(i+1)%n+1;
        }
        var disc=new Mesh();
        disc.vertices=vertices;
        disc.triangles=indices;
        marker.gameObject.AddComponent<MeshFilter>().sharedMesh=disc;
        marker.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ink;
    }

    void DrawPointer(Vector3 center, Quaternion facing)
    {
        if(link) link.renderer.enabled=linkShadow.renderer.enabled=caption!=null;
        if(!pointing) return;
        if(caption!=null)
        {
            if(!link)
            {
                var font=Resources.GetBuiltinResource(typeof(Font),"Arial.ttf") as Font;
                link=Text("Action",font,new Color(.19f,.04f,.25f));
                linkShadow=Text("Shadow",font,Color.white);
                link.renderer.material.renderQueue=3999;
            }
            if(link.text!=caption) link.text=linkShadow.text=caption;
            link.transform.rotation=linkShadow.transform.rotation=facing;
            link.transform.position=LinkPosition(center,facing);
            linkShadow.transform.position=link.transform.position+facing*new Vector3(.004f,-.005f,.001f);
        }
        if(!beam) CreatePointer();
        beam.gameObject.SetActive(true);
        bool on=hit.distance>0;
        float length=on ? hit.distance : 2;
        beam.sharedMaterial.color=on ? new Color(.04f,.82f,1) : new Color(.19f,.04f,.25f,.7f);
        beam.SetWidth(.006f,.006f*length);
        beam.SetPosition(0,ray.origin);
        beam.SetPosition(1,ray.GetPoint(length-.025f));
        marker.gameObject.SetActive(on);
        if(!on) return;
        marker.position=ray.GetPoint(length)+normal*.012f;
        marker.rotation=Quaternion.LookRotation(normal);
        marker.localScale=Vector3.one*(.015f*length);
    }
}
