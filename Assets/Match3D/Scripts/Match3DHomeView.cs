using UnityEngine;
using UnityEngine.UI;

// Artwork and controls are authored in the Home prefab.
// Safe-area layout preserves authored button positions; entrance motion returns to them.
public sealed class Match3DHomeView : MonoBehaviour {
    public UnityEngine.UI.Button signIn, invite, community, sameGames, glory;
    public RectTransform artwork;
    Match3DUIView view;
    PotGloryView gloryPage;
    PotLeaderboardView leaderboard;
    PotBottomTabs bottomTabs;
    Rect lastSafe;Vector2 lastSize;Vector2Int lastScreen;
#if UNITY_WEBGL && !UNITY_EDITOR
    static Sprite originalBackground;
    static void RestoreOriginalBackground(Match3DUIView ui){
        if(!originalBackground){
            var jpg=Resources.Load<TextAsset>("Match3D/HomeBackgroundOriginal");
            if(!jpg)return;
            var texture=new Texture2D(2,2,TextureFormat.RGB24,false);
            bool loaded=ImageConversion.LoadImage(texture,jpg.bytes,true);
            Resources.UnloadAsset(jpg);
            if(!loaded){Destroy(texture);return;}
            texture.name="Home background original";
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Bilinear;
            originalBackground=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100);
        }
        foreach(var image in ui.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            if(image.sprite&&image.sprite.name=="img_Homepage_bg2")image.sprite=originalBackground;
    }
#endif
    public static Match3DHomeView Create(Match3DFlow flow,RectTransform parent){
        var ui=Match3DUIView.Load("Home",parent);
#if UNITY_WEBGL && !UNITY_EDITOR
        RestoreOriginalBackground(ui);
#endif
        var home=ui.GetComponent<Match3DHomeView>();home.view=ui;
        var exchangeTab=ui.Bind("Tab Exchange",flow.PotTabClick(PotBottomTabs.Tab.Exchange,()=>{flow.ClosePotGlory();home.CloseLeaderboard();flow.ShowPotExchange();}));
        var gloryTab=ui.Bind("Tab Glory",flow.PotTabClick(PotBottomTabs.Tab.Glory,()=>{home.CloseLeaderboard();flow.ShowPotGlory();}));
        var homeTab=ui.Bind("Tab Home",flow.PotTabClick(PotBottomTabs.Tab.Home,()=>{home.CloseLeaderboard();flow.ClosePotGlory();}));
        var rankingTab=ui.Bind("Tab Ranking",flow.PotTabClick(PotBottomTabs.Tab.Ranking,flow.ShowPotLeaderboard));
        var teamButton=ui.Bind("Tab Team",flow.ShowPotTeamComingSoon);
        var tabBar=ui.Get<RectTransform>("Pot Home Tabs");
        tabBar.GetComponent<Image>().enabled=false;
        var homeHit=(RectTransform)homeTab.transform;
        var regularHit=(RectTransform)gloryTab.transform;
        homeHit.sizeDelta=regularHit.sizeDelta;
        homeHit.anchoredPosition=new Vector2(homeHit.anchoredPosition.x,regularHit.anchoredPosition.y);
        home.bottomTabs=PotBottomTabs.Attach(tabBar,ui.Get<RectTransform>("Footer background"),
            PotBottomTabs.Tab.Home,exchangeTab,gloryTab,homeTab,rankingTab,teamButton);
        home.bottomTabs.Content=ui.Get<RectTransform>("Safe content");
        ui.Bind("Pot Elementary",flow.ShowPotElementary);
        var benefits=home.gameObject.AddComponent<PotBenefits>();
        ui.Bind("Settings",()=>{
            var existing=home.GetComponentInChildren<Match3DHomeMenu>();
            if(existing){Destroy(existing.gameObject);return;}
            var menu=Match3DUIView.Load("HomeMenu",home.transform).GetComponent<Match3DHomeMenu>();
            menu.FollowArtwork(home.artwork);
            menu.Connect(flow,benefits);
        });
        home.gameObject.AddComponent<PotHomeReplayEntry>().Configure(ui);
        if(home.signIn){home.signIn.gameObject.SetActive(true);home.signIn.onClick.AddListener(()=>{flow.HomeClick();flow.ShowSignIn();});home.signIn.gameObject.AddComponent<Match3DSignInBadge>();}
        if(home.invite)home.invite.onClick.AddListener(()=>{flow.HomeClick();flow.ShowInvites();});
        if(home.community)Match3DUIView.AddClickListener(home.community,flow.ShowPotPlayerCommunity);
        var dailyRewards=ui.Bind("Pot Daily Rewards",flow.ShowPotClubRewards);
        var clearanceReplay=ui.Bind("Pot Clearance Replay",()=>flow.ShowPotClearanceReplays());
        if(home.sameGames)Match3DUIView.AddClickListener(home.sameGames,flow.ShowPotSameGames);
        if(!home.artwork)home.Layout();
        Match3DHomeButtonMotion.Attach(ui.Get<UnityEngine.UI.Button>("Pot Elementary"),.13f,true);
        Match3DHomeButtonMotion.Attach(ui.Get<UnityEngine.UI.Button>("Elite"),.08f,true);
        Match3DHomeButtonMotion.Attach(ui.Get<UnityEngine.UI.Button>("Bachelor"),.18f,true);
        Match3DHomeButtonMotion.Attach(ui.Get<UnityEngine.UI.Button>("Settings"),0,false);
        Match3DHomeButtonMotion.Attach(home.invite,.04f,false);
        Match3DHomeButtonMotion.Attach(dailyRewards,.04f,false);
        Match3DHomeButtonMotion.Attach(clearanceReplay,.08f,false);
        Match3DHomeButtonMotion.Attach(home.community,.12f,false);
        Match3DHomeButtonMotion.Attach(home.sameGames,.12f,false);
        return home;
    }
    public void OpenLeaderboard(string endpoint){
        if(leaderboard)return;
        var rankingTab=view.Get<Button>("Tab Ranking");
        var footer=view.Get<RectTransform>("Footer background");
        leaderboard=PotLeaderboardView.Open(transform,endpoint);
        leaderboard.transform.SetSiblingIndex(Mathf.Min(rankingTab.transform.parent.GetSiblingIndex(),footer.GetSiblingIndex()));
        view.Show("Safe content",false);
        bottomTabs.Content=leaderboard.TabContent;
        bottomTabs.Select(PotBottomTabs.Tab.Ranking);
        Layout();
    }

    void CloseLeaderboard(){
        if(!leaderboard)return;
        leaderboard.gameObject.SetActive(false);
        Destroy(leaderboard.gameObject);
        leaderboard=null;
        view.Show("Safe content",true);
        bottomTabs.Content=view.Get<RectTransform>("Safe content");
        bottomTabs.Select(PotBottomTabs.Tab.Home);
    }
    public PotGloryView OpenGlory(){
        if(gloryPage)return gloryPage;
        var tabs=view.Get<RectTransform>("Pot Home Tabs");
        gloryPage=Match3DUIView.Load("PotGlory",transform).GetComponent<PotGloryView>();
        gloryPage.transform.SetSiblingIndex(Mathf.Min(tabs.GetSiblingIndex(),view.Get<RectTransform>("Footer background").GetSiblingIndex()));
        view.Show("Safe content",false);
        bottomTabs.Content=gloryPage.safeContent;
        bottomTabs.Select(PotBottomTabs.Tab.Glory);
        Layout();
        return gloryPage;
    }
    public void CloseGlory(){
        if(!gloryPage)return;
        gloryPage.gameObject.SetActive(false);
        Destroy(gloryPage.gameObject);
        gloryPage=null;
        view.Show("Safe content",true);
        bottomTabs.Content=view.Get<RectTransform>("Safe content");
        bottomTabs.Select(PotBottomTabs.Tab.Home);
    }
    void LateUpdate(){
        if(!view)return;
        if(((RectTransform)transform).rect.size!=lastSize || Screen.safeArea!=lastSafe || lastScreen!=new Vector2Int(Screen.width,Screen.height))Layout();
    }
    void Layout(){
        if(!view)return;
        // Device Simulator can briefly report editor viewport dimensions during creation.
        if(Screen.width<=0 || Screen.height<=0 || Screen.safeArea.xMax>Screen.width || Screen.safeArea.yMax>Screen.height)return;
        ApplyLayout(new Vector2Int(Screen.width,Screen.height),Screen.safeArea);
    }
    void ApplyLayout(Vector2Int screen,Rect safeArea){
        lastSize=((RectTransform)transform).rect.size;lastSafe=safeArea;lastScreen=screen;
        float scale=lastSize.x/screen.x;
        float bottomInset=safeArea.yMin*scale;
        var safe=view.Get<RectTransform>("Safe content");
        safe.offsetMin=new Vector2(safeArea.xMin*scale,bottomInset);
        safe.offsetMax=new Vector2(-(screen.x-safeArea.xMax)*scale,-(screen.y-safeArea.yMax)*scale);
        if(artwork){
            var tabs=view.Get<RectTransform>("Pot Home Tabs");
            float tabsScale=lastSize.x/tabs.sizeDelta.x;
            float tabsHeight=tabs.sizeDelta.y*tabsScale;
            tabs.localScale=Vector3.one*tabsScale;
            tabs.anchoredPosition=new Vector2(0,bottomInset);
            var inset=view.Get<RectTransform>("Footer background");
            inset.sizeDelta=new Vector2(0,bottomInset);

            // The artwork canvas includes the tab row in its design height.
            float contentHeight=artwork.sizeDelta.y-tabs.sizeDelta.y;
            float fit=Mathf.Min(1,Mathf.Min(safe.rect.width/artwork.sizeDelta.x,(safe.rect.height-tabsHeight)/contentHeight));
            fit=Mathf.Max(.001f,fit);
            artwork.localScale=Vector3.one*fit;
            artwork.anchoredPosition=new Vector2(0,(tabsHeight-tabs.sizeDelta.y*fit)*.5f);
            if(gloryPage)gloryPage.FitInsets(new Vector2(safe.offsetMin.x,bottomInset+tabsHeight),safe.offsetMax);
            if(leaderboard)leaderboard.FitInsets(new Vector2(safe.offsetMin.x,bottomInset+tabsHeight),safe.offsetMax);
            return;
        }
        var footer=view.Get<RectTransform>("Footer background");
        // Match the authored tab-bar height rather than hard-coding button positions.
        var bar=(RectTransform)view.Get<Transform>("Tab Home").parent;
        footer.sizeDelta=new Vector2(footer.sizeDelta.x,bar.rect.height+bottomInset);
        if(leaderboard)leaderboard.FitInsets(new Vector2(safe.offsetMin.x,bottomInset+bar.rect.height),safe.offsetMax);
    }
}
