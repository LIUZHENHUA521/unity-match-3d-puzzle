using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Active PickHighlight Medium (3) path recovered from the shipped WX package.
// This is deliberately independent of Toon materials: source draws separate stencil/overlay/glow/outline geometry.
[DisallowMultipleComponent, RequireComponent(typeof(Camera))]
public sealed class ItemHighlight : MonoBehaviour {
    public const float OutlineWidth=.2f, GlowWidth=.25f, GlowIntensity=1.86f;
    public const float OverlayIntensity=.5f, OverlayMinimum=.5f, AnimationSpeed=1f;
    // Blue selection palette: bright blue surface with a lighter blue halo.
    public static readonly Color OverlayColor=new Color32(51,153,255,255);
    public static readonly Color GlowColor=new Color32(102,204,255,255);
    // OnEnable j85382 indices 4..7, IEEE 0x3f350529, not rounded sqrt(0.5).
    static readonly Vector2[] Directions={new Vector2(-.70711f,.70711f),new Vector2(.70711f,.70711f),new Vector2(.70711f,-.70711f),new Vector2(-.70711f,-.70711f)};
    // Readable static meshes get smoothed normals; skins and GPU-only meshes
    // draw through their renderer without requiring a CPU mesh copy.
    sealed class Part {public Renderer renderer;public Mesh mesh;public bool drawRenderer;public Material[] overlays;}
    sealed class Group {
        public GameObject target;public readonly List<Part> parts=new List<Part>();
        public Material[] glow,outline;public Material screenHalo;
    }
    readonly Group selection=new Group();readonly List<Group> toolGroups=new List<Group>();
    static readonly int SilhouetteId=Shader.PropertyToID("_Match3DHighlightSilhouette");
    Camera view;CommandBuffer commands;Material mask,silhouette;Mesh screenQuad;float toolsExpireAt,replayTime;
    // A host backbuffer can have depth without stencil. In that case the
    // NotEqual outline passes cover the entire item in opaque black. Keep the
    // screen-space halo on WebGL without relying on the host framebuffer stencil.
    public bool UseStencilOutlines {get;set;}=Application.platform!=RuntimePlatform.WebGLPlayer;
    public GameObject Target=>selection.target;
    public int DrawCount {get;private set;}
    public int RendererCount=>selection.parts.Count;
    public int ToolTargetCount=>toolGroups.Count;
    public bool HasCommands=>commands!=null&&commands.sizeInBytes>0;
    public static ItemHighlight For(Camera camera){var effect=camera.GetComponent<ItemHighlight>();return effect?effect:camera.gameObject.AddComponent<ItemHighlight>();}
    public static float OverlayPulse(float scaledTime)=>Mathf.Abs(.5f-Mathf.Repeat(scaledTime%1000*AnimationSpeed,1))*2*(1-OverlayMinimum)+OverlayMinimum;
    public static float GlowPulse(float scaledTime)=>1+.25f*Mathf.Sin(scaledTime*3*AnimationSpeed);
    static Material MaterialFor(string name){var shader=Resources.Load<Shader>("Match3D/Highlight/"+name);if(!shader)throw new System.InvalidOperationException("Missing source highlight shader "+name);return new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
    void Awake(){view=GetComponent<Camera>();}
    void Ensure(){
        if(commands!=null)return;if(!view)view=GetComponent<Camera>();mask=MaterialFor("Mask");silhouette=MaterialFor("Silhouette");
        screenQuad=new Mesh{name="Source highlight stencil clear",hideFlags=HideFlags.HideAndDontSave};
        screenQuad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};screenQuad.triangles=new[]{0,1,2,0,2,3};
        commands=new CommandBuffer{name="Source Highlight Medium"};view.AddCommandBuffer(CameraEvent.AfterForwardAlpha,commands);
    }
    public void Select(GameObject item){Clear();if(item)Populate(selection,item,false);}
    // j19876 + j65259: two effect slots, SetTarget/true, restart shared .3 real-time timeout (WaitForSecondsRealtime).
    public void ShowAutoFind(IReadOnlyList<GameObject> items,float duration=.3f){
        ClearTools();if(items==null)return;
        for(int i=0;i<items.Count;i++)if(items[i]){
            int slot=i%2;if(slot<toolGroups.Count){DisposeGroup(toolGroups[slot]);Populate(toolGroups[slot],items[i],true);}
            else{var group=new Group();Populate(group,items[i],true);toolGroups.Add(group);}
        }
        toolsExpireAt=Time.unscaledTime+duration;
    }
    void Update(){if(!PotReplayPlayer.Active)TickToolLifetime(Time.unscaledTime);}
    public void CaptureReplay(PotReplayPresentation snapshot){snapshot.selectedId=PotReplayPresentation.Id(selection.target);snapshot.highlightIds=toolGroups.Select(g=>PotReplayPresentation.Id(g.target)).Where(id=>id>=0).ToArray();snapshot.highlightRemaining=Mathf.Max(0,toolsExpireAt-Time.unscaledTime);snapshot.highlightTime=Time.time;}
    public void ApplyReplay(PotReplayPresentation snapshot,Dictionary<int,GameObject> objects,float offset){
        replayTime=snapshot.highlightTime+offset;objects.TryGetValue(snapshot.selectedId,out var selected);if(selection.target!=selected)Select(selected);
        var ids=snapshot.highlightRemaining>offset?snapshot.highlightIds:new int[0];
        if(!toolGroups.Select(g=>PotReplayPresentation.Id(g.target)).SequenceEqual(ids))ShowAutoFind(ids.Where(objects.ContainsKey).Select(id=>objects[id]).ToArray(),1000);
    }
    void TickToolLifetime(float unscaledNow){if(toolGroups.Count>0&&unscaledNow>=toolsExpireAt)ClearTools();}
    void Populate(Group group,GameObject item,bool lighting){
        Ensure();group.target=item;
        var overlayColor=lighting?new Color(.0156862736f,.869899094f,1,1):OverlayColor;
        var glowColor=lighting?new Color(.133333340f,.941176534f,1,1):GlowColor;
        group.screenHalo=MaterialFor("ScreenHalo");
        group.screenHalo.SetColor("_HaloColor",glowColor);
        group.screenHalo.SetColor("_EdgeColor",overlayColor);
        // The screen halo uses only positions and UVs. Keep the original mesh and
        // skip all eight stencil materials and normal smoothing on WebGL.
        if(UseStencilOutlines){
            group.glow=new Material[4];group.outline=new Material[4];
            for(int i=0;i<4;i++){
                var glow=group.glow[i]=MaterialFor("Glow");var outline=group.outline[i]=MaterialFor("Outline");
                // Medium .5 factor times serialized pass alpha (.5 Lighting, 1 Pick); pass offset multiplies width.
                glow.SetVector("_Glow",new Vector4(GlowIntensity*.5f*(lighting?.5f:1),GlowWidth/100*(lighting?2:1),.75f,.5f));
                glow.SetVector("_Glow2",new Vector4(OutlineWidth/100,AnimationSpeed,1,0));glow.SetColor("_GlowColor",glowColor);
                outline.SetFloat("_OutlineWidth",OutlineWidth/100);outline.SetColor("_OutlineColor",Color.black);
            }
        }
        foreach(var renderer in item.GetComponentsInChildren<Renderer>(true)){
            var skin=renderer as SkinnedMeshRenderer;var filter=renderer.GetComponent<MeshFilter>();
            Mesh source=skin?skin.sharedMesh:(filter?filter.sharedMesh:null);if(!source)continue;
            bool drawRenderer=!UseStencilOutlines||skin!=null||!source.isReadable;
            var part=new Part{renderer=renderer,drawRenderer=drawRenderer,mesh=drawRenderer?source:Instantiate(source)};
            if(!part.drawRenderer){part.mesh.name="Source selected geometry";part.mesh.hideFlags=HideFlags.HideAndDontSave;Smooth(part.mesh,Groups(source.vertices));}
            var materials=renderer.sharedMaterials;part.overlays=new Material[source.subMeshCount];
            for(int i=0;i<part.overlays.Length;i++){
                var material=part.overlays[i]=MaterialFor("Overlay");var original=i<materials.Length?materials[i]:null;
                material.SetColor("_OverlayColor",new Color(overlayColor.r,overlayColor.g,overlayColor.b,OverlayIntensity));
                material.SetVector("_OverlayData",new Vector4(AnimationSpeed,OverlayMinimum,1,1));
                if(original&&original.HasProperty("_MainTex")){
                    material.mainTexture=original.GetTexture("_MainTex");material.mainTextureScale=original.GetTextureScale("_MainTex");material.mainTextureOffset=original.GetTextureOffset("_MainTex");
                }
                material.SetColor("_OverlayBackColor",original&&original.HasProperty("_Color")?original.GetColor("_Color"):Color.white);
            }
            group.parts.Add(part);
        }
    }
    static int[][] Groups(Vector3[] vertices){
        var groups=new Dictionary<Vector3,List<int>>();for(int i=0;i<vertices.Length;i++){if(!groups.TryGetValue(vertices[i],out var list))groups.Add(vertices[i],list=new List<int>());list.Add(i);}
        var result=new List<int[]>();foreach(var list in groups.Values)if(list.Count>1)result.Add(list.ToArray());return result.ToArray();
    }
    static void Smooth(Mesh mesh,int[][] groups){var normals=mesh.normals;if(normals.Length!=mesh.vertexCount)return;foreach(var group in groups){var n=Vector3.zero;foreach(int i in group)n+=normals[i];n.Normalize();foreach(int i in group)normals[i]=n;}mesh.normals=normals;}
    void OnPreRender(){Rebuild();}
    public void Rebuild(){
        if(commands==null)return;commands.Clear();DrawCount=0;
        if(selection.target&&selection.target.activeInHierarchy)DrawGroup(selection);else DisposeGroup(selection);
        for(int i=toolGroups.Count-1;i>=0;i--){var group=toolGroups[i];if(group.target&&group.target.activeInHierarchy)DrawGroup(group);else{DisposeGroup(group);toolGroups.RemoveAt(i);}}
    }
    bool Visible(Part p)=>p.renderer&&p.renderer.enabled&&p.renderer.gameObject.activeInHierarchy;
    void Draw(Part p,Material material,int submesh){
        if(p.drawRenderer)commands.DrawRenderer(p.renderer,material,submesh,0);
        else commands.DrawMesh(p.mesh,p.renderer.localToWorldMatrix,material,submesh,0);
        DrawCount++;
    }
    void DrawGroup(Group group){
        if(!UseStencilOutlines||group.glow==null){
            foreach(var p in group.parts)if(Visible(p))for(int s=0;s<p.mesh.subMeshCount;s++)Draw(p,p.overlays[s],s);
            DrawScreenHalo(group);
            return;
        }
        commands.DrawMesh(screenQuad,Matrix4x4.identity,mask,0,1);DrawCount++;
        for(int i=0;i<4;i++){
            var d=Directions[i];group.glow[i].SetVector("_GlowDirection",new Vector4(d.x,d.y*view.aspect,0,0));
            group.outline[i].SetVector("_OutlineDirection",new Vector4(d.x*OutlineWidth/100,d.y*view.aspect*OutlineWidth/100,0,0));
        }
        foreach(var p in group.parts)if(Visible(p))for(int s=0;s<p.mesh.subMeshCount;s++)Draw(p,mask,s);
        foreach(var p in group.parts)if(Visible(p))for(int s=0;s<p.mesh.subMeshCount;s++){
            Draw(p,p.overlays[s],s);foreach(var material in group.glow)Draw(p,material,s);foreach(var material in group.outline)Draw(p,material,s);
        }
        commands.DrawMesh(screenQuad,Matrix4x4.identity,mask,0,1);DrawCount++;
    }
    // Build a union silhouette in a color-only texture. Neither pass needs stencil
    // or samples the camera color buffer, so the WX host backbuffer is sufficient.
    void DrawScreenHalo(Group group){
        int width=Mathf.Max(1,view.pixelWidth),height=Mathf.Max(1,view.pixelHeight);
        commands.GetTemporaryRT(SilhouetteId,width,height,0,FilterMode.Bilinear,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        commands.SetRenderTarget(SilhouetteId);
        commands.ClearRenderTarget(false,true,Color.clear);
        foreach(var p in group.parts)if(Visible(p))for(int s=0;s<p.mesh.subMeshCount;s++)Draw(p,silhouette,s);
        // Pixel sizes scale with the short screen edge, keeping the perceived width
        // consistent across device pixel ratios and portrait render resolutions.
        float scale=Mathf.Max(.5f,Mathf.Min(width,height)/720f);
        group.screenHalo.SetVector("_HaloPixels",new Vector4(2f*scale,6f*scale*GlowPulse(PotReplayPlayer.Active?replayTime:Time.time),.65f+.2f*Mathf.Sin((PotReplayPlayer.Active?replayTime:Time.time)*3*AnimationSpeed),0));
        commands.Blit(SilhouetteId,BuiltinRenderTextureType.CameraTarget,group.screenHalo,0);DrawCount++;
        commands.ReleaseTemporaryRT(SilhouetteId);
    }
    // Clear ordinary selection only: AutoFind stays lit during the pick flight for source _pickMoveTime.
    public void Clear(){DisposeGroup(selection);if(commands!=null){commands.Clear();DrawCount=0;}}
    public void ClearTools(){foreach(var group in toolGroups)DisposeGroup(group);toolGroups.Clear();if(commands!=null){commands.Clear();DrawCount=0;}}
    public void ClearAll(){Clear();ClearTools();}
    static void DisposeGroup(Group group){
        group.target=null;
        foreach(var p in group.parts){if(!p.drawRenderer&&p.mesh)Release(p.mesh);foreach(var m in p.overlays)if(m)Release(m);}group.parts.Clear();
        if(group.glow!=null)foreach(var m in group.glow)if(m)Release(m);
        if(group.outline!=null)foreach(var m in group.outline)if(m)Release(m);
        if(group.screenHalo)Release(group.screenHalo);group.screenHalo=null;
        group.glow=null;group.outline=null;
    }
    static void Release(Object obj){if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);}
    void OnDisable(){ClearAll();}
    void OnDestroy(){ClearAll();if(commands!=null){if(view)view.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,commands);commands.Release();commands=null;}if(mask)Release(mask);if(silhouette)Release(silhouette);if(screenQuad)Release(screenQuad);}
}
