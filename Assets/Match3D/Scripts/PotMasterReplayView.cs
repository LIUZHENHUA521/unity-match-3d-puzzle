using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotMasterReplayView : MonoBehaviour {
    const float RowHeight=112,RowGap=12,RowStride=RowHeight+RowGap,ViewportHeight=856;
    const float GalleryWidth=615,GalleryViewportHeight=1022,GalleryRowHeight=110,GalleryRowStride=114;
    const float GalleryStatusY=1218;
    const float GalleryTabWidth=184;
    static readonly Color GalleryInk=new Color32(19,61,103,255);
    bool gallery,resetScroll;
    string tier="bachelor";
    float initialScroll=1;
    ScrollRect scroll;
    Button elementary,bachelor,elite;
    readonly System.Collections.Generic.List<Button> watchButtons=new System.Collections.Generic.List<Button>();
    Match3DUIView confirmation;
    public RectTransform content;public Text status;public Button retry,close;
    Match3DFlow flow;Action dismiss;string owner,date;PotReplayService.Reply list;
    readonly PotMasterReplayAccess access=new PotMasterReplayAccess();
    Match3DRewardedVideo ads;bool loading;int generation;float nextRefresh;
    IEnumerator replayPrefetch;
    PotReplayService.Reply prefetchedReplay;
    public static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h){
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
    }
    public static Image Art(Transform parent,string name,string asset,float x,float y,float w,float h){
        var i=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();i.sprite=Resources.Load<Sprite>("Match3D/PotMasterReplaySkin/"+asset);i.raycastTarget=false;return i;
    }
    public static Text Label(Transform parent,string name,string value,float x,float y,float w,float h,int size){
        var t=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Text>();t.font=Match3DDefaultFont.Current;t.fontSize=size;t.fontStyle=FontStyle.Bold;t.color=new Color32(0,130,218,255);t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;t.supportRichText=false;t.text=value;return t;
    }
    public static Button MakeButton(Transform parent,string name,string label,float x,float y,float w,float h,int size=25,Image hitArea=null){
        var art=Art(parent,name,"pot-button",x,y,w,h);
        if(!hitArea)hitArea=art;
        hitArea.raycastTarget=true;
        var b=hitArea.gameObject.AddComponent<Button>();b.targetGraphic=art;b.navigation=new Navigation{mode=Navigation.Mode.None};
        // The 64px sprite includes a lower shadow; center visible glyphs on its 52px button face.
        var text=Label(art.transform,"Label",label,0,0,w,h*52f/64f,size);text.alignByGeometry=true;text.color=Color.white;var outline=text.gameObject.AddComponent<Outline>();outline.effectColor=new Color32(0,100,170,255);outline.effectDistance=new Vector2(1,-1);return b;
    }
    public static PotMasterReplayView Create(Transform parent,bool gallery=false,bool showTabs=true){
        var root=Rect(parent,"PotMasterReplays",0,0,720,1280);root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
        root.gameObject.AddComponent<Image>().color=new Color(0,0,0,.7f);
        var design=Rect(root,"Replay layout",0,0,720,gallery?1421:1280);
        design.anchorMin=design.anchorMax=design.pivot=new Vector2(.5f,gallery?0:.5f);
        root.gameObject.AddComponent<Match3DUIFitContent>().content=design;
        var view=root.gameObject.AddComponent<PotMasterReplayView>();
        view.gallery=gallery;
        if(gallery)view.BuildGallery(design,showTabs);
        else{
            Art(design,"Panel","pot-panel",65,35,592,1200);
            view.BuildClose(design,581,117,81);
            view.BuildList(design,81,295,558,ViewportHeight);
            view.status=Label(design,"Status","正在加载…",100,1162,520,48,22);
            view.retry=MakeButton(design,"Retry","重试",270,670,180,72);
        }
        view.retry.gameObject.SetActive(false);
        return view;
    }
    void BuildGallery(RectTransform design,bool showTabs){
        if(showTabs){
            elementary=BuildTab(design,"Elementary tab","小学局",62,"elementary");
            bachelor=BuildTab(design,"Bachelor tab","本科局",252,"bachelor");
            elite=BuildTab(design,"Elite tab","清北局",442,"elite");
        }
        Art(design,"Gallery Panel","pot-gallery-panel",20,93,681,1292).raycastTarget=true;
        var heading=Label(design,"Ranking heading","今日最快通关 · 前 10 名",69,130,460,51,30);
        heading.alignment=TextAnchor.MiddleLeft;
        heading.color=GalleryInk;
        BuildList(design,53,201,GalleryWidth,GalleryViewportHeight);
        BuildClose(design,638,60,81,"pot-gallery-close");

        var reward=Art(design,"Replay fragment reward","pot-gallery-reward",50,1244,621,88);
        Art(reward.transform,"Red packet","pot-gallery-packet",47,20,39,48);
        var copy=Label(reward.transform,"Reward copy",
            "看完他人的回放，你和对方各得 <color=#B43412>1 个碎片</color>",100,0,510,88,26);
        copy.supportRichText=true;
        copy.color=new Color32(114,67,28,255);
        copy.alignment=TextAnchor.MiddleLeft;
        status=Label(design,"Status","正在加载…",61,GalleryStatusY,598,32,19);
        status.color=GalleryInk;
        retry=MakeGalleryButton(Art(design,"Retry","pot-gallery-watch",250,695,220,97),"重试",34);
    }
    Button BuildTab(Transform parent,string name,string label,float x,string value){
        var art=Art(parent,name,"pot-gallery-tab-off",x,15,GalleryTabWidth,94);
        art.raycastTarget=true;
        var button=art.gameObject.AddComponent<Button>();
        button.targetGraphic=art;
        button.transition=Selectable.Transition.None;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        Label(art.transform,"Tier label",label,0,2,GalleryTabWidth,79,32).color=Color.white;
        Match3DUIView.AddClickListener(button,()=>SelectTier(value));
        return button;
    }
    void BuildClose(Transform parent,float x,float y,float size,string asset="pot-close"){
        var art=Art(parent,"Close",asset,x,y,size,size);
        art.raycastTarget=true;
        close=art.gameObject.AddComponent<Button>();
        close.targetGraphic=art;
    }
    void BuildList(Transform design,float x,float y,float width,float height){
        var viewport=Rect(design,"Viewport",x,y,width,height);
        viewport.gameObject.AddComponent<Image>().color=Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        content=Rect(viewport,"Rows",0,0,width,height);
        scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport=viewport;
        scroll.content=content;
        scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
    }
    public void Connect(Match3DFlow f,Action onClose,string selectedTier="bachelor",float scrollPosition=1){
        flow=f;dismiss=onClose;owner=PotMasterReplayAccess.Account();date=Match3DFlow.Today;
        if(gallery)tier=selectedTier;
        initialScroll=scrollPosition;resetScroll=true;
        if(gallery)UpdateTabs();
        ads=gameObject.AddComponent<Match3DRewardedVideo>();gameObject.name="PotMasterReplay-"+Guid.NewGuid().ToString("N");
        Match3DUIView.AddClickListener(close,()=>dismiss());
        Match3DUIView.AddClickListener(retry,FetchOrLogin);
        FetchOrLogin();
    }
    void FetchOrLogin(){
        var account=Match3DInvitations.Instance;
        if(gallery&&string.IsNullOrEmpty(owner)&&account)
            StartCoroutine(account.EnsureReady(ok=>{
                if(!ok&&this&&isActiveAndEnabled&&string.IsNullOrEmpty(owner))
                    status.text=string.IsNullOrEmpty(account.Status)?"登录失败，请重试":account.Status;
            },()=>!this||!isActiveAndEnabled));
        Fetch();
    }
    void SelectTier(string value){
        if(value==tier||access.Busy||confirmation)return;
        generation++;
        loading=false;
        tier=value;
        access.Cancel();
        ClearReplayPrefetch();
        list=null;
        initialScroll=1;
        resetScroll=true;
        ClearRows();
        UpdateTabs();
        Fetch();
    }
    void UpdateTabs(){
        if(!bachelor)return;
        SetTab(elementary,tier=="elementary",access.Busy);
        SetTab(bachelor,tier=="bachelor",access.Busy);
        SetTab(elite,tier=="elite",access.Busy);
    }
    static void SetTab(Button button,bool selected,bool busy){
        button.interactable=!selected&&!busy;
        var art=(Image)button.targetGraphic;
        art.sprite=Resources.Load<Sprite>("Match3D/PotMasterReplaySkin/"+(selected?"pot-gallery-tab-on":"pot-gallery-tab-off"));
    }
    bool Current()=>this&&isActiveAndEnabled&&owner==PotMasterReplayAccess.Account()&&date==Match3DFlow.Today;
    void Update(){
        if(!Current()){
            if(gallery&&string.IsNullOrEmpty(owner)&&date==Match3DFlow.Today&&confirmation==null){
                owner=PotMasterReplayAccess.Account();
                if(!string.IsNullOrEmpty(owner))Fetch();
                return;
            }
            access.Cancel();dismiss?.Invoke();return;
        }
        if(!loading&&!access.Busy&&!confirmation&&Time.realtimeSinceStartup>=nextRefresh)Fetch();
    }
    void OnDisable(){generation++;access.Cancel();ClearReplayPrefetch();if(ads)ads.Cancel();}
    void Fetch(){
        if(loading||access.Busy||confirmation)return;
        nextRefresh=Time.realtimeSinceStartup+30;
        if(string.IsNullOrEmpty(owner)||!PotReplayService.Instance){ShowFetchError("回放服务暂不可用，请稍后重试");return;}
        if(gallery){
            scroll.viewport.gameObject.SetActive(true);
            status.rectTransform.anchoredPosition=new Vector2(61,-GalleryStatusY);
            status.rectTransform.sizeDelta=new Vector2(598,32);
            status.fontSize=19;
        }
        loading=true;UpdateWatchControls();nextRefresh=Time.realtimeSinceStartup+30;int request=++generation;status.text="正在加载…";retry.gameObject.SetActive(false);
        StartCoroutine(Match3DStartupRunner.Run(PotReplayService.Instance.Masters(reply=>{
            if(!Current()||request!=generation)return;loading=false;
            if(reply==null||!reply.ok){ShowFetchError(reply?.error??"加载失败，请重试");return;}
            Render(reply);
        },tier),error=>{if(!Current()||request!=generation)return;loading=false;ShowFetchError("加载失败，请重试");}));
    }
    void ShowFetchError(string message){
        UpdateWatchControls();
        if(gallery){
            scroll.viewport.gameObject.SetActive(false);
            status.rectTransform.anchoredPosition=new Vector2(61,-620);
            status.rectTransform.sizeDelta=new Vector2(598,58);
            status.fontSize=27;
        }
        status.text=message;
        retry.gameObject.SetActive(true);
    }
    bool HasRecordings(PotReplayService.Reply reply){
        if(!gallery)return PotMasterReplayAccess.Visible(reply,date);
        return reply!=null&&reply.ok&&reply.date==date&&!string.IsNullOrEmpty(reply.levelVersion)&&reply.list!=null&&reply.list.Length>0;
    }
    void ClearRows(){
        watchButtons.Clear();
        scroll.StopMovement();
        foreach(Transform child in content){
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        content.sizeDelta=gallery?new Vector2(GalleryWidth,GalleryViewportHeight):new Vector2(558,ViewportHeight);
    }
    public void Render(PotReplayService.Reply reply){
        if(list!=null&&list.levelVersion!=reply.levelVersion)access.Cancel();
        float position=resetScroll?initialScroll:scroll.verticalNormalizedPosition;
        resetScroll=false;
        list=reply;
        ClearRows();
        if(!HasRecordings(reply)){
            if(gallery){
                status.rectTransform.anchoredPosition=new Vector2(61,-564);
                status.text="今天暂时还没有公开通关回放";
            }else status.text="当前关卡通关回放不足 6 个";
            return;
        }
        int index=0;
        foreach(var item in reply.list){
            if(index>=10)break;
            if(gallery)BuildGalleryRow(item,index);
            else BuildLegacyRow(item,index);
            index++;
        }
        content.sizeDelta=gallery
            ?new Vector2(GalleryWidth,Mathf.Max(GalleryViewportHeight,index*GalleryRowStride-GalleryRowStride+GalleryRowHeight))
            :new Vector2(558,Mathf.Max(ViewportHeight,index*RowStride-RowGap));
        scroll.verticalNormalizedPosition=Mathf.Clamp01(position);
        if(gallery)status.rectTransform.anchoredPosition=new Vector2(61,-GalleryStatusY);
        status.text=gallery?"":"观看完整视频后播放所选回放";
    }
    void BuildLegacyRow(PotReplayService.Summary row,int index){
        var art=Art(content,"Pot replay row "+(index+1),"pot-row",0,index*RowStride,558,RowHeight);
        Label(art.transform,"Rank",(index+1).ToString(),14,28,40,50,30);
        AddAvatar(art.transform,row,61,19,74);
        PlayerName(art.transform,row,154,29,158,50);
        Label(art.transform,"Duration",Duration(row),322,29,96,50,24);
        Match3DUIView.AddClickListener(MakeButton(art.transform,"Watch","回放",437,30,105,64),()=>Watch(row));
    }
    void BuildGalleryRow(PotReplayService.Summary row,int index){
        var art=Art(content,"Replay row "+(index+1),"pot-gallery-row",0,index*GalleryRowStride,GalleryWidth,GalleryRowHeight);
        Label(art.transform,"Rank",(index+1).ToString(),8,0,44,110,25).color=GalleryInk;
        var avatar=Art(art.transform,"Default avatar","pot-gallery-avatar",50,16,77,77);
        if(Match3DUserProfileView.AllowedAvatar(row.avatarUrl)){
            var portrait=Rect(avatar.transform,"Player avatar",5,5,67,67).gameObject.AddComponent<PotAvatarGraphic>();
            portrait.raycastTarget=false;
            portrait.color=Color.clear;
            portrait.gameObject.AddComponent<PotMasterReplayAvatar>().Load(row.avatarUrl);
        }
        var name=PlayerName(art.transform,row,146,33,194,44);
        name.alignment=TextAnchor.MiddleLeft;
        name.color=GalleryInk;
        name.resizeTextMaxSize=29;
        Label(art.transform,"Time label","用时",354,15,90,30,20).color=GalleryInk;
        var badge=Art(art.transform,"Duration badge","pot-gallery-time",354,48,90,40);
        Label(badge.transform,"Duration",Duration(row),0,0,90,40,26).color=GalleryInk;

        var hitArea=Rect(art.transform,"Watch",455,12,144,86).gameObject.AddComponent<Image>();
        hitArea.color=Color.clear;
        var watch=MakeButton(hitArea.transform,"Watch artwork","回放",14,15,116,70,29,hitArea);
        watchButtons.Add(watch);
        Match3DUIView.AddClickListener(watch,()=>RequestWatch(row));
    }
    static Button MakeGalleryButton(Image face,string label,int size){
        face.raycastTarget=true;
        Vector2 dimensions=face.rectTransform.sizeDelta;
        Label(face.transform,"Label",label,0,0,dimensions.x,dimensions.y*47f/51f,size).color=Color.white;
        var button=face.gameObject.AddComponent<Button>();
        button.targetGraphic=face;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        return button;
    }
    static Text PlayerName(Transform parent,PotReplayService.Summary row,float x,float y,float w,float h){
        var label=Label(parent,"Player",string.IsNullOrWhiteSpace(row.nickName)?"微信玩家":row.nickName,x,y,w,h,25);
        label.resizeTextForBestFit=true;
        label.resizeTextMinSize=16;
        label.resizeTextMaxSize=25;
        return label;
    }
    static void AddAvatar(Transform parent,PotReplayService.Summary row,float x,float y,float size){
        var icon=Rect(parent,"Avatar",x,y,size,size).gameObject.AddComponent<PotAvatarGraphic>();
        icon.color=new Color32(193,235,250,255);
        icon.raycastTarget=false;
        if(Match3DUserProfileView.AllowedAvatar(row.avatarUrl))icon.gameObject.AddComponent<PotMasterReplayAvatar>().Load(row.avatarUrl);
        else{
            string name=string.IsNullOrWhiteSpace(row.nickName)?"玩家":row.nickName.Trim();
            Label(icon.transform,"Player initial",System.Globalization.StringInfo.GetNextTextElement(name),0,0,size,size,28).color=GalleryInk;
        }
    }
    static string Duration(PotReplayService.Summary row){
        int seconds=Mathf.Max(0,Mathf.FloorToInt(row.duration));
        return $"{seconds/60:00}:{seconds%60:00}";
    }
    void RequestWatch(PotReplayService.Summary row){
        if(!Current()||loading||access.Busy||confirmation||list==null)return;
        if(access.Paid(row.id)||row.mine){Watch(row);return;}
        var dialog=Match3DUIView.Load("CommonDialog",transform);
        confirmation=dialog;
        void Close(){
            dialog.gameObject.SetActive(false);
            Destroy(dialog.gameObject);
            confirmation=null;
        }
        dialog.GetComponent<Match3DCommonDialog>().Configure("观看回放",
            $"{(string.IsNullOrWhiteSpace(row.nickName)?"微信玩家":row.nickName)} · {(tier=="elementary"?"小学局":tier=="elite"?"清北局":"本科局")} · {Duration(row)}\n完整观看广告后，可播放这场回放。",
            "取消","看广告解锁",()=>{Close();ClearReplayPrefetch();},()=>{Close();Watch(row);});
        Match3DModalMotion.Play(dialog.gameObject);
        PrefetchReplay(row.id);
    }
    void UpdateWatchControls(){
        if(!gallery)return;
        UpdateTabs();
        foreach(var button in watchButtons)button.interactable=!access.Busy&&!loading;
    }
    void WatchFailed(int request,string message){
        ClearReplayPrefetch();
        access.Failed(request);
        UpdateWatchControls();
        status.text=message;
    }
    void Watch(PotReplayService.Summary row){
        if(!Current()||loading||list==null)return;
        int request=access.Begin(row.id);if(request<0)return;
        UpdateWatchControls();
        PrefetchReplay(row.id);
        if(access.Paid(row.id)||gallery&&row.mine){Download(row,request);return;}
        status.text="正在加载视频…";
        ads.ShowPotMasterReplay((ok,error)=>{
            if(!Current()||!access.Current(request))return;
            if(!access.CompleteAd(request,ok)){ClearReplayPrefetch();UpdateWatchControls();status.text=string.IsNullOrEmpty(error)?"完整观看视频后才能观看回放":error;return;}
            Download(row,request);
        });
    }
    void PrefetchReplay(string id){
        // The confirmation and Watch share one selected replay for the lifetime of this attempt.
        if(replayPrefetch!=null||!PotReplayService.Instance)return;
        replayPrefetch=Match3DStartupRunner.Run(PotReplayService.Instance.Detail(id,reply=>prefetchedReplay=reply),
            error=>prefetchedReplay=new PotReplayService.Reply{error=error.Message});
        StartCoroutine(replayPrefetch);
    }
    void ClearReplayPrefetch(){
        if(replayPrefetch!=null){
            StopCoroutine(replayPrefetch);
            (replayPrefetch as IDisposable)?.Dispose();
            replayPrefetch=null;
        }
        prefetchedReplay=null;
    }
    void Download(PotReplayService.Summary row,int request){
        status.text="正在确认回放…";
        StartCoroutine(Match3DStartupRunner.Run(DownloadCurrent(row,request),error=>{
            if(!Current()||!access.Current(request))return;WatchFailed(request,"网络异常，点击同一回放可重试");
        }));
    }
    IEnumerator DownloadCurrent(PotReplayService.Summary row,int request){
        // Recheck the current daily version after the video; an admin may replace it while the ad is playing.
        PotReplayService.Reply latest=null;yield return PotReplayService.Instance.Masters(reply=>latest=reply,tier);
        if(!Current()||!access.Current(request))yield break;
        if(latest==null||!latest.ok){WatchFailed(request,"确认失败，点击同一回放可重试");yield break;}
        if(!HasRecordings(latest)||latest.levelVersion!=list.levelVersion||!Array.Exists(latest.list,item=>item.id==row.id)){
            ClearReplayPrefetch();access.Cancel();Render(latest);UpdateWatchControls();status.text="关卡或回放列表已更新，请重新选择";yield break;
        }
        if(replayPrefetch!=null&&prefetchedReplay==null){
            status.text="正在下载回放…";
            while(Current()&&access.Current(request)&&prefetchedReplay==null)yield return null;
            if(!Current()||!access.Current(request))yield break;
        }
        var prepared=prefetchedReplay;
        ClearReplayPrefetch();
        status.text=prepared?.ok==true?"正在载入回放…":"正在下载回放…";
        flow.OpenPotMasterReplay(row.id,list.levelVersion,()=>Current()&&access.Current(request),error=>{if(Current())WatchFailed(request,error+"，点击同一回放可重试");},access.Consumed,tier,gallery,scroll.verticalNormalizedPosition,bachelor!=null,prepared);
    }
}
