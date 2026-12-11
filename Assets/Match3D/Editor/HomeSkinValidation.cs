using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class HomeSkinValidation {
    static int step;static double due,deadline;static string report="";
    static Vector3 elementaryCenter;
    static void Check(bool value,string message){if(!value)throw new Exception(message);report+="PASS "+message+"\n";}
    public static void Run(){
        HomeSkinAssets.Ensure();Directory.CreateDirectory("Builds/HomePreview");
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.OpenScene("Assets/Scenes/Match3D.unity");
        EditorApplication.isPlaying=true;step=0;due=EditorApplication.timeSinceStartup+5;deadline=due+90;EditorApplication.update+=Tick;
    }
    static Button Button(string name){return UnityEngine.Object.FindObjectsOfType<Button>().First(b=>b.name==name);}
    static readonly string[] Tabs={"Tab Exchange","Tab Glory","Tab Home","Tab Ranking","Tab Team"};
    static readonly string[] SideEntries={"PotSameGamesEntry","Pot Daily Rewards","Pot Clearance Replay","Pot Player Community"};
    static void Click(string name){
        var button=Button(name);
        var rect=(RectTransform)button.transform;
        var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
        var hits=new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer,hits);
        Check(hits.Count>0&&hits[0].gameObject==button.gameObject,"hit area "+name);
        ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
    }
    static void CheckNotice(string expected){
        var notice=UnityEngine.Object.FindObjectOfType<Match3DTips>();
        Check(notice&&notice.GetComponent<Match3DUIView>().Get<Text>("Message").text==expected,expected);
    }
    static void Tick(){
        if(EditorApplication.timeSinceStartup<due||!EditorApplication.isPlaying)return;
        try{
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timed out");
            var flow=Match3DFlow.Instance;if(!flow||!flow.StartupComplete)return;
            switch(step++){
                case 0:
                    Check(flow.ScreenName=="home","launch home");
                    Check(UnityEngine.Object.FindObjectsOfType<Button>().Where(b=>b.name.StartsWith("Tab ")).Select(b=>b.name).OrderBy(n=>n).SequenceEqual(Tabs.OrderBy(n=>n)),"exactly five home tabs");
                    Check(!Button("Tab Home").IsInteractable(),"selected home tab is disabled");
                    Check(Button("Pot Elementary").image.sprite.name=="PotHomeElementary","elementary uses Photoshop sprite");
                    Check(Button("Tab Home").transform.parent.GetComponent<PotBottomTabs>(),"tabs use layered Photoshop artwork");
                    due=EditorApplication.timeSinceStartup+1;
                    return;
                case 1:
                    Capture(720,1565,"phone-long");Capture(720,1280,"phone-standard");Capture(768,1024,"tablet");
                    Capture(820,1792,"phone-bottom-inset",68,65);
                    break;
                case 2:
                    var elementary=(RectTransform)Button("Pot Elementary").transform;
                    elementaryCenter=elementary.TransformPoint(elementary.rect.center);
                    ExecuteEvents.Execute(elementary.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerDownHandler);
                    break;
                case 3:
                    var pressed=(RectTransform)Button("Pot Elementary").transform;
                    Check(pressed.localScale.x<.99f,"elementary shrinks when pressed");
                    Check(Vector3.Distance(elementaryCenter,pressed.TransformPoint(pressed.rect.center))<.01f,"elementary shrinks around its center");
                    ExecuteEvents.Execute(pressed.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerUpHandler);
                    Click("Tab Home");Check(flow.ScreenName=="home","selected tab stays on home");Click("Tab Ranking");
                    Check(UnityEngine.Object.FindObjectOfType<PotLeaderboardView>()&&!Button("Tab Ranking").IsInteractable(),"ranking opens and selects its tab");
                    Click("Tab Home");break;
                case 4:Click("Pot Elementary");CheckNotice("小学局暂未开放");Check(flow.ScreenName=="home","elementary display does not start a run");Click("Tab Exchange");break;
                case 5:
                    var exchange=UnityEngine.Object.FindObjectOfType<PotExchangeView>();
                    Check(exchange&&flow.BlocksGameplay,"exchange opens fragment wallet");
                    Click("Exchange Home");
                    Click("Tab Glory");break;
                case 6:
                    var glory=UnityEngine.Object.FindObjectOfType<PotGloryView>();
                    Check(glory&&flow.BlocksGameplay&&!Button("Tab Glory").IsInteractable(),"glory opens the album and selects its tab");
                    Click("Tab Home");
                    Click("Tab Team");CheckNotice("尽情期待");
                    Check(flow.ScreenName=="home"&&!Button("Tab Home").IsInteractable()&&Button("Tab Team").IsInteractable(),
                        "team keeps home selected");
                    break;
                case 7:
                    Check(Button("Bachelor").transform.Find("Pot replay caption")&&Button("Elite").transform.Find("Pot replay caption"),"both existing tiers retain replay captions");
                    Click("PotSameGamesEntry");
                    Check(UnityEngine.Object.FindObjectsOfType<Match3DUIView>().Any(v=>v.name.StartsWith("PotSameGames")),"same games opens from the left");
                    flow.ClosePotExchange();
                    var daily=Button("Pot Daily Rewards");
                    daily.interactable=false;
                    Click(daily.name);
                    Check(!flow.BlocksGameplay,"disabled daily rewards does not open a modal");
                    daily.interactable=true;
                    Click(daily.name);
                    Check(UnityEngine.Object.FindObjectOfType<PotClubRewardsView>(),"daily rewards opens game-club tasks");
                    flow.ClosePotExchange();
                    Click("Pot Clearance Replay");
                    Check(UnityEngine.Object.FindObjectOfType<PotMasterReplayView>(),"clearance replay opens its gallery");
                    flow.ClosePotExchange();
                    Click("Pot Player Community");
                    Check(UnityEngine.Object.FindObjectOfType<PotPlayerCommunityView>(),"player community opens its dialog");
                    flow.ClosePotExchange();
                    Finish(null);break;
            }
            due=EditorApplication.timeSinceStartup+.5;
        }catch(Exception e){Finish(e);}
    }
    static void Capture(int width,int height,string name,int bottom=0,int top=0){
        var canvas=GameObject.Find("Goose UI").GetComponent<Canvas>();var cam=Camera.main;
        var target=new RenderTexture(width,height,24);target.Create();
        cam.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var view=UnityEngine.Object.FindObjectOfType<Match3DHomeView>();
        typeof(Match3DHomeView).GetMethod("ApplyLayout",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,
            new object[]{new Vector2Int(width,height),new Rect(0,bottom,width,height-bottom-top)});
        Canvas.ForceUpdateCanvases();
        var ui=view.GetComponent<Match3DUIView>();
        var corners=new Vector3[4];
        var tabs=ui.Get<RectTransform>("Pot Home Tabs");
        tabs.GetWorldCorners(corners);
        var lowerLeft=cam.WorldToViewportPoint(corners[0]);var upperRight=cam.WorldToViewportPoint(corners[2]);
        Check(Mathf.Abs(lowerLeft.x)<.003f&&Mathf.Abs(upperRight.x-1)<.003f,name+" tab bar spans screen width");
        Check(Mathf.Abs(lowerLeft.y-(float)bottom/height)<.003f,name+" tab controls sit above bottom inset");
        ui.Get<RectTransform>("Footer background").GetWorldCorners(corners);
        Check(Mathf.Abs(cam.WorldToViewportPoint(corners[0]).y)<.003f&&Mathf.Abs(cam.WorldToViewportPoint(corners[2]).y-lowerLeft.y)<.003f,name+" bottom inset filled to screen edge");
        Button("Elite").GetComponent<RectTransform>().GetWorldCorners(corners);
        Check(cam.WorldToViewportPoint(corners[0]).y>upperRight.y,name+" clear gap above tab bar");
        foreach(string button in new[]{"Pot Elementary","Bachelor","Elite"}.Concat(Tabs).Concat(SideEntries)){
            var rect=Button(button).GetComponent<RectTransform>();rect.GetWorldCorners(corners);
            var points=corners.Select(p=>cam.WorldToViewportPoint(p)).ToArray();
            Check(points.All(p=>p.x>=-.01f&&p.x<=1.01f&&p.y>=-.01f&&p.y<=1.01f),name+" bounds "+button);
        }
        var left=Button(SideEntries[0]).GetComponent<RectTransform>().anchoredPosition;
        var right=SideEntries.Skip(1).Select(key=>Button(key).GetComponent<RectTransform>().anchoredPosition).ToArray();
        Check(left.x<360 && right.All(point=>point.x==right[0].x && point.x>360) &&
            right[0].y>right[1].y && right[1].y>right[2].y && left.y==right[2].y,
            name+" side columns and button order");
        float Y(string key){
            var rect=(RectTransform)Button(key).transform;
            return cam.WorldToViewportPoint(rect.TransformPoint(rect.rect.center)).y;
        }
        float elementary=Y("Pot Elementary"),bachelor=Y("Bachelor"),elite=Y("Elite"),home=Y("Tab Home");
        Check(elementary>bachelor&&bachelor>elite&&elite>home,$"{name} tier order ({elementary:F3}, {bachelor:F3}, {elite:F3}, {home:F3})");
        cam.Render();var previous=RenderTexture.active;RenderTexture.active=target;
        var texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
        if(bottom>0){
            bool matches=true;
            foreach(float fraction in new[]{.1f,.5f,.9f}){
                int x=Mathf.RoundToInt(width*fraction);
                var edge=texture.GetPixel(x,bottom);
                var fill=texture.GetPixel(x,0);
                matches&=Mathf.Abs(edge.r-fill.r)+Mathf.Abs(edge.g-fill.g)+Mathf.Abs(edge.b-fill.b)<.08f;
            }
            Check(matches,name+" rendered bottom background continues tab artwork");
        }
        File.WriteAllBytes("Builds/HomePreview/"+name+".png",texture.EncodeToPNG());
        RenderTexture.active=previous;cam.targetTexture=null;canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(target);
    }
    static void Finish(Exception error){
        EditorApplication.update-=Tick;
        report+=error==null?"ALL CHECKS PASSED\n":"FAIL "+error+"\n";
        File.WriteAllText("Builds/HomePreview/validation.txt",report);Debug.Log(report);EditorApplication.Exit(error==null?0:1);
    }
}
