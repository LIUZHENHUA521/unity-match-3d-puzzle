using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// One HUD mesh for all simultaneous matches. No particle objects or callbacks on pooled items.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PotBubbleEffect : Graphic {
    struct Bubble {
        public int id;
        public Vector2 center;
        public float scale, start;
        public bool popped;
    }

    // Atlas rectangles in pixels, measured from the top left.
    static readonly Rect Film = new Rect(0, 0, 160, 160);
    static readonly Rect Drop = new Rect(160, 0, 80, 80);
    static readonly Rect Glow = new Rect(160, 80, 80, 80);
    static readonly Rect Star = new Rect(0, 160, 80, 80);
    static readonly Rect Flash = new Rect(80, 160, 80, 80);
    static readonly Rect Ring = new Rect(160, 160, 80, 80);
    static readonly Rect Dot = new Rect(240, 0, 16, 16);
    // x / y offset, radius and lifetime. One tray cell is 97 design units.
    static readonly Vector4[] Drops = {
        new Vector4(-116,57,15,.392f), new Vector4(-62,86,10,.350f),
        new Vector4(-9,63,19,.408f), new Vector4(50,92,13,.445f),
        new Vector4(121,62,20,.383f), new Vector4(96,20,9,.324f),
        new Vector4(60,-46,11,.270f), new Vector4(-65,-40,8,.294f),
        new Vector4(-93,16,10,.312f)
    };

    const float Lift = 45f, Cell = 97f;
    internal const float BurstSeconds = .49f;
    internal const float FormSeconds = ItemFlightMotion.MergeSeconds+ItemFlightMotion.ShrinkSeconds;
    static PotBubbleEffect current;
    float? replayClock;
    readonly List<Bubble> bubbles = new List<Bubble>(8);
    Texture2D atlas;
    public override Texture mainTexture => atlas;
    public int ActiveCount => bubbles.Count;
    public int PoppedCount {
        get { int n=0; foreach(var b in bubbles) if(b.popped)n++; return n; }
    }

    public static void Install(Transform hud) {
        var texture=Resources.Load<Texture2D>("Match3D/PotBubble");
        if(!texture)return;
        var go=new GameObject("Pot match bubbles",typeof(RectTransform));
        go.layer=hud.gameObject.layer;
        var rect=(RectTransform)go.transform;
        rect.SetParent(hud,false);
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        var effect=go.AddComponent<PotBubbleEffect>();
        effect.raycastTarget=false;
        effect.atlas=texture;
    }

    protected override void OnEnable() {
        base.OnEnable();
        current=this;
    }

    protected override void OnDisable() {
        bubbles.Clear();
        replayClock=null;
        if(current==this)current=null;
        base.OnDisable();
    }

    public static void ClearAll() {
        if(!current)return;
        current.replayClock=null;
        if(current.bubbles.Count==0)return;
        current.bubbles.Clear();
        current.SetVerticesDirty();
    }

    public static Vector3 Begin(GameObject item) {
        var camera=Camera.main;
        var tray=Match3DTray.Instance;
        if(!current || !camera || !tray || !item)return Vector3.zero;
        return Add(camera,item.transform.position,new Bubble {id=item.GetInstanceID(),start=Time.time});
    }

    static Vector3 Add(Camera camera,Vector3 start,Bubble bubble) {
        var tray=Match3DTray.Instance;
        float spacing=Vector3.Distance(tray.SlotPosition(0),tray.SlotPosition(1));
        var up=camera.transform.up*spacing;
        var point=camera.WorldToViewportPoint(start);
        float scale=(camera.WorldToViewportPoint(start+up).y-point.y)/Cell;
        if(point.z<=0 || scale<=0)return Vector3.zero;
        bubble.center=point;
        bubble.scale=scale;
        current.bubbles.Add(bubble);
        current.SetVerticesDirty();
        return up*(Lift/Cell);
    }

    // Replay freezes Time.time. Rebuild only the effects intersecting its current playhead.
    internal static void ReplayAt(Camera camera,Vector3 center,float time,float impact) {
        if(!current || !Match3DTray.Instance)return;
        current.replayClock=time;
        bool popped=time>=impact;
        Add(camera,center,new Bubble {popped=popped,start=popped?impact:impact-FormSeconds});
    }

    // The combine coroutine owns the instant of impact, including on a slow frame.
    public static void Pop(GameObject item) {
        if(!current || !item)return;
        for(int i=current.bubbles.Count-1;i>=0;i--) {
            var bubble=current.bubbles[i];
            if(bubble.popped || bubble.id!=item.GetInstanceID())continue;
            bubble.popped=true;
            bubble.start=Time.time;
            current.bubbles[i]=bubble;
            current.SetVerticesDirty();
            return;
        }
    }

    void Update() {
        if(replayClock.HasValue || bubbles.Count==0 || Time.deltaTime<=0)return;
        for(int i=bubbles.Count-1;i>=0;i--) {
            var b=bubbles[i];
            if(Time.time-b.start > (b.popped ? BurstSeconds : 1.5f))bubbles.RemoveAt(i);
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        // Canvas layout can finish after a seek or a viewport change.
        var rect=rectTransform.rect;
        foreach(var source in bubbles) {
            var b=source;
            b.center=rect.min+Vector2.Scale(rect.size,b.center);
            b.scale*=rect.height;
            float age=(replayClock??Time.time)-b.start;
            if(b.popped)DrawBurst(mesh,b,age);
            else DrawFilm(mesh,b,age);
        }
    }

    static float Ramp(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    static void DrawFilm(VertexHelper mesh,Bubble b,float age) {
        float t=age-ItemFlightMotion.MergeSeconds;
        if(t<-.11f)return;
        float rise=Ramp(t,0,ItemFlightMotion.ShrinkSeconds);
        float pressure=Ramp(t,-.064f,.009f)-Ramp(t,.009f,.073f);
        float wobble=.17f*pressure-.075f*Mathf.Sin(rise*Mathf.PI)+.03f*Mathf.Sin(3*rise*Mathf.PI);
        float r=42*Ramp(t,-.11f,.007f)+28*Ramp(t,.006f,.172f)+4*Mathf.Sin(rise*Mathf.PI);
        float y=Lift*rise;
        Quad(mesh,b,Glow,0,y,r*1.78f,r*1.78f,.28f);
        Quad(mesh,b,Film,0,y,r*1.05f*(1+wobble),r*1.05f*(1-wobble),Ramp(t,-.105f,-.018f));
        Quad(mesh,b,Star,-r*.68f,y+r*.72f,26,26,Ramp(t,-.03f,.065f));
        Quad(mesh,b,Star,r*.82f,y-r*.48f,16,16,Ramp(t,.033f,.145f));
    }

    static void DrawBurst(VertexHelper mesh,Bubble b,float age) {
        float pulse=Mathf.Clamp01(1-age/.147f);
        float ring=70+46*(1-pulse*pulse*pulse);
        Quad(mesh,b,Flash,0,Lift,136,136,pulse*pulse);
        Quad(mesh,b,Ring,0,Lift,ring,ring,pulse);
        for(int i=0;i<Drops.Length;i++) {
            var d=Drops[i];
            if(age>d.w+.038f)continue;
            float t=Mathf.Clamp01(age/d.w);
            var end=new Vector2(d.x,d.y);
            var p=Vector2.Lerp(end.normalized*49,end,1-Mathf.Pow(1-t,2.55f));
            p.x+=5*Mathf.Sin(t*5.34f+i)*t;
            // Keep the spray below the combo counter in the row above the tray.
            p.y+=Lift+10*Mathf.Sin(t*Mathf.PI)-8*t*t;
            float size=d.z*(.4f+.8f*Ramp(t,0,.22f)-.14f*t+.09f*Mathf.Sin(14*t))*(1-Ramp(t,.78f,1));
            float stretch=.12f*Mathf.Sin(11*t);
            Quad(mesh,b,Drop,p.x,p.y,size*(1+stretch),size*(1-stretch),1-Ramp(t,.82f,1));
            float glint=14*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(d.w-.065f,d.w+.038f,age));
            Quad(mesh,b,Star,p.x,p.y,glint,glint,.9f);
        }
        for(int i=0;i<17;i++) {
            float t=Mathf.Clamp01(age/(.164f+i%5*.032f));
            float distance=48+(25+i*31%60)*(1-Mathf.Pow(1-t,3));
            float size=(i%3==0?26:5)*(1-t);
            Quad(mesh,b,i%3==0?Star:Dot,Mathf.Cos(i*2.4f)*distance,
                Lift-Mathf.Sin(i*2.4f)*distance*.73f+t*24,size,size,1-t*.6f);
        }
    }

    static void Quad(VertexHelper mesh,Bubble b,Rect tile,float x,float y,float rx,float ry,float alpha) {
        if(rx<=0 || ry<=0 || alpha<=0)return;
        Vector2 p=b.center+new Vector2(x,y)*b.scale;
        rx*=b.scale;ry*=b.scale;
        float u=tile.xMin/256,v=1-tile.yMax/256,u2=tile.xMax/256,v2=1-tile.yMin/256;
        Color32 color=new Color(1,1,1,alpha);
        int i=mesh.currentVertCount;
        mesh.AddVert(new Vector3(p.x-rx,p.y-ry),color,new Vector2(u,v));
        mesh.AddVert(new Vector3(p.x-rx,p.y+ry),color,new Vector2(u,v2));
        mesh.AddVert(new Vector3(p.x+rx,p.y+ry),color,new Vector2(u2,v2));
        mesh.AddVert(new Vector3(p.x+rx,p.y-ry),color,new Vector2(u2,v));
        mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
    }
}
