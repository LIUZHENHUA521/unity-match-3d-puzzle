using UnityEngine;
using UnityEngine.UI;

// Authored PSD layout. Only safe-area containers and live quantities change at runtime.
public sealed class Match3DGameplayHUD : MonoBehaviour {
    public RectTransform header,footer;
    public Text[] quantities;
    readonly Image[] toolBackgrounds=new Image[BoardTools.ToolCount];
    readonly Sprite[] normalBackgrounds=new Sprite[BoardTools.ToolCount];
    readonly Image[] quantityBadges=new Image[BoardTools.ToolCount];
    readonly Sprite[] numberBadges=new Sprite[BoardTools.ToolCount];
    Sprite addBadge;
    Sprite usedBackground;Texture2D usedTexture;
    bool replay;
    public void SetReplayMode(){
        replay=true;header.gameObject.SetActive(true);
        var group=footer.gameObject.AddComponent<CanvasGroup>();group.interactable=false;group.blocksRaycasts=false;
        foreach(var button in footer.GetComponentsInChildren<Button>(true)){button.onClick.RemoveAllListeners();button.interactable=false;}
        GetComponent<BoardCameraZoomControls>().SetReplayMode();
    }
    public void ShowReplayTools(int[] remaining){
        for(int i=0;i<quantities.Length;i++){
            int count=remaining[i];
            SetToolState(i,count==0,count>0,count,false);
            if(count>0)quantities[i].fontSize=count<10?31:count<100?25:Mathf.Max(10,54/quantities[i].text.Length);
        }
    }
    public RectTransform ReplayToolTarget(int type){
        return type>=0&&type<BoardTools.ToolCount?GetComponent<Match3DUIView>().Get<RectTransform>(new[]{"Undo","Hint","Shuffle","AddTime"}[type]):null;
    }
    void SetupToolBackgrounds(){
        var view=GetComponent<Match3DUIView>();string[] keys={"Undo","Hint","Shuffle","AddTime"};
        for(int i=0;i<BoardTools.ToolCount;i++){
            var button=view.Get<Button>(keys[i]);button.transition=Selectable.Transition.None;
            toolBackgrounds[i]=button.GetComponent<Image>();normalBackgrounds[i]=toolBackgrounds[i].sprite;
            toolBackgrounds[i].canvasRenderer.SetColor(Color.white);
        }
        addBadge=Resources.Load<Sprite>("Match3D/GameplaySkin/image_add_circle");
        for(int i=0;i<quantities.Length;i++){
            quantityBadges[i]=quantities[i].transform.parent.GetComponent<Image>();
            numberBadges[i]=quantityBadges[i].sprite;
        }
        var source=normalBackgrounds[0];if(!source)return;
        // Preserve the authored shape/alpha while desaturating only the background.
        var texture=source.texture;var rt=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        try{
            Graphics.Blit(texture,rt);RenderTexture.active=rt;
            usedTexture=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
            usedTexture.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);usedTexture.Apply();
            var pixels=usedTexture.GetPixels32();
            for(int i=0;i<pixels.Length;i++){var c=pixels[i];byte grey=(byte)(c.r*.299f+c.g*.587f+c.b*.114f);pixels[i]=new Color32(grey,grey,grey,c.a);}
            usedTexture.SetPixels32(pixels);usedTexture.Apply();
            usedBackground=Sprite.Create(usedTexture,source.rect,new Vector2(source.pivot.x/source.rect.width,source.pivot.y/source.rect.height),source.pixelsPerUnit,0,SpriteMeshType.FullRect,source.border);
        }finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
    }
    void OnDestroy(){if(usedBackground)Destroy(usedBackground);if(usedTexture)Destroy(usedTexture);}
    Vector2 headerPosition,footerPosition;
    static Vector2Int windowSize;
    static float platformTopFraction;
    // Camera, HUD and every slot query share one screen snapshot per frame.
    static int insetFrame=-1;
    static float safeTop,safeBottom;
    public static float SafeTop { get { ReadInsets(); return safeTop; } }
    public static float SafeBottom { get { ReadInsets(); return safeBottom; } }
    static void ReadInsets(){
        if(insetFrame==Time.frameCount)return;
        insetFrame=Time.frameCount;
        var size=new Vector2Int(Screen.width,Screen.height);
        if(windowSize!=size)RefreshPlatformSafeArea();
        var area=Screen.safeArea;
        safeTop=HeaderInset(720,size.x,size.y,area,platformTopFraction);
        safeBottom=area.yMin*720f/Mathf.Max(1,size.x);
    }
    // SDK safe-area coordinates use logical pixels; normalize to the window
    // before converting to Unity pixels. Never add the two providers' insets.
    public static float HeaderInset(float canvasWidth,float width,float height,Rect safeArea,float platformTop=0){
        if(width<=0||height<=0)return 0;
        float unityTop=safeArea.width>0&&safeArea.height>0?Mathf.Clamp(height-safeArea.yMax,0,height):0;
        return Mathf.Max(unityTop,Mathf.Clamp01(platformTop)*height)*canvasWidth/width;
    }
    static void RefreshPlatformSafeArea(){
        windowSize=new Vector2Int(Screen.width,Screen.height);platformTopFraction=0;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        try{
            var info=WeChatWASM.WX.GetWindowInfo();
            if(info.windowHeight>0){
                float top=(float)info.statusBarHeight;
                if(!ReferenceEquals(info.safeArea,null))top=Mathf.Max(top,(float)info.safeArea.top);
                platformTopFraction=Mathf.Clamp01((top-(float)info.screenTop)/(float)info.windowHeight);
            }
        }catch(System.Exception){ /* Older hosts retain Unity's safe-area fallback. */ }
#endif
    }
    void Awake(){
        gameObject.AddComponent<BoardCameraZoomControls>().Build(header);
        SetupToolBackgrounds();headerPosition=header.anchoredPosition;footerPosition=footer.anchoredPosition;
        PotBubbleEffect.Install(transform);
    }
    void LateUpdate(){
        var camera=Camera.main;
        float scale=camera?GameplayBoardLayout.RegionScale(camera):1;
        // Both prefab anchors and pivots are on the left edge.
        var center=Vector2.right*(360*(1-scale));
        header.localScale=footer.localScale=Vector3.one*scale;
        header.anchoredPosition=center+headerPosition*scale+Vector2.down*GameplayBoardLayout.HeaderTop(scale);
        footer.anchoredPosition=center+footerPosition*scale+Vector2.up*SafeBottom;
        if(replay)return;
        bool limited=BoardTools.Enabled;
        bool unlimited=limited&&Match3DTestPrivileges.UnlimitedTools;
        for(int i=0;i<quantities.Length;i++){
            bool spent=limited&&!BoardTools.HasUseRemaining(i);
            bool showBadge=limited&&!spent;
            SetToolState(i,spent,showBadge,showBadge?BoardTools.Remaining(i):0,unlimited);
        }
    }
    void SetToolState(int i,bool spent,bool showBadge,int count,bool unlimited){
        toolBackgrounds[i].sprite=spent&&usedBackground?usedBackground:normalBackgrounds[i];
        quantityBadges[i].gameObject.SetActive(showBadge);
        if(!showBadge)return;
        bool empty=!unlimited&&count<=0;
        quantityBadges[i].sprite=empty?addBadge:numberBadges[i];
        quantities[i].enabled=!empty;
        quantities[i].text=unlimited?"∞":empty?"":count.ToString();
    }
}
