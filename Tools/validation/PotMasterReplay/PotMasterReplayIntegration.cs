using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class PotMasterReplayIntegration {
 const string Key="pot.master.integration",Out="work/pot-master-replay/",Owner="pot-master-fixture";
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static Match3DFlow flow;static int ads;static Action<bool,string> pending;
 static void Set(object o,string k,object v)=>o.GetType().GetField(k,Flags).SetValue(o,v);
 static object Get(object o,string k)=>o.GetType().GetField(k,Flags).GetValue(o);
 static PotMasterReplayIntegration(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))EditorApplication.delayCall+=()=>new GameObject("Pot validation driver").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());};}
 public static void Run(){SessionState.SetBool(Key,true);File.WriteAllText(Out+"integration.txt","");EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);File.AppendAllText(Out+"integration.txt","PASS "+message+"\n");}
 static IEnumerator Wait(Func<bool> condition,string message,float seconds=15){float until=Time.realtimeSinceStartup+seconds;while(!condition()&&Time.realtimeSinceStartup<until)yield return null;Check(condition(),message);}
 static void Mode(string value)=>File.WriteAllText(Out+"mode",value);
 static PotMasterReplayView View()=>Object.FindObjectOfType<PotMasterReplayView>();
 static Button Watch(int row=0)=>View().content.GetChild(row).GetComponentInChildren<Button>();
 static PotMasterReplayAccess Access()=> (PotMasterReplayAccess)Get(View(),"access");
 static IEnumerator Guard(){string error=null;yield return Match3DStartupRunner.Run(Core(),e=>error=e.ToString());Match3DRewardedVideo.EditorShowOverride=null;SessionState.SetBool(Key,false);File.AppendAllText(Out+"integration.txt",error==null?"COMPLETE\n":"FAIL "+error+"\n");EditorApplication.Exit(error==null?0:1);}
 static IEnumerator Core(){
  yield return Wait(()=>Match3DFlow.Instance&&Match3DFlow.Instance.StartupComplete,"startup",60);flow=Match3DFlow.Instance;
  foreach(var s in flow.GetComponents<MonoBehaviour>())if(s!=flow){s.StopAllCoroutines();s.enabled=false;s.GetType().GetField("endpoint",Flags)?.SetValue(s,File.ReadAllText(Out+"endpoint"));}
  var account=Match3DInvitations.Instance;Set(account,"<State>k__BackingField",new Match3DInvitations.Reply{inviteCode=Owner});Set(account,"token","fixture");
  Match3DRewardedVideo.EditorShowOverride=done=>{ads++;pending=done;};
  Mode("five");flow.Home();yield return new WaitForSecondsRealtime(1);
  var homeEntry=GameObject.Find("Pot Clearance Replay")?.GetComponent<Button>();
  Check(homeEntry&&homeEntry.targetGraphic is Image entryArt&&entryArt.sprite&&entryArt.sprite.name=="pot-clearance-replay","home clearance replay uses the labeled artwork");
  Capture("home",720,1564);
  Mode("fragments-limit");
  flow.ShowPotExchange();
  var exchange=Object.FindObjectOfType<PotExchangeView>();
  var replayTask=(Button)Get(exchange,"replayTask");
  yield return Wait(()=>replayTask.GetComponentInChildren<Text>().text=="今日已领满","replay task shows the daily limit");
  CheckReplayEntrySound(replayTask,false,true,"completed replay task stays silent");
  Check(!View(),"completed replay task keeps the exchange open");
  Mode("five");
  flow.ShowPotExchange();
  exchange=Object.FindObjectOfType<PotExchangeView>();
  replayTask=(Button)Get(exchange,"replayTask");
  yield return Wait(()=>replayTask.interactable,"replay task is available below the limit");
  CheckReplayEntrySound(replayTask,false,false,"replay task respects the effects setting");
  yield return Wait(()=>View()&&View().content.childCount==5,"replay task opens the same clearance gallery as home");
  Check(View().GetComponentsInChildren<Text>().Any(t=>t.text=="今日最快通关 · 前 10 名") &&
        Get(View(),"elementary") is Button && Get(View(),"bachelor") is Button && Get(View(),"elite") is Button,
        "replay task shows the clearance ranking and all three tabs");
  View().GetComponentsInChildren<Button>().Single(b=>b.name=="Close").onClick.Invoke();
  flow.ShowPotExchange();
  replayTask=(Button)Get(Object.FindObjectOfType<PotExchangeView>(),"replayTask");
  yield return Wait(()=>replayTask.interactable,"replay task is available after reopening exchange");
  CheckReplayEntrySound(replayTask,true,true,"replay task plays click audio");
  View().GetComponentsInChildren<Button>().Single(b=>b.name=="Close").onClick.Invoke();
  Mode("error");
  homeEntry.onClick.Invoke();
  yield return Wait(()=>View()&&View().retry.gameObject.activeSelf,"gallery shows a retry when the list fails to load");
  Check(((Image)View().retry.targetGraphic).sprite.name=="pot-gallery-watch","gallery retry uses the replay button artwork");
  yield return new WaitForSecondsRealtime(.5f);
  Capture("gallery-retry-short",720,1280);
  Mode("empty");
  View().retry.onClick.Invoke();
  yield return Wait(()=>View()&&View().status.text=="今天暂时还没有公开通关回放","gallery shows the empty status");
  Check(!View().GetComponentsInChildren<Button>(true).Any(b=>b.name=="My replays"),"gallery has no personal replay button");
  Capture("gallery-empty",720,1564);
  Mode("five");
  typeof(PotMasterReplayView).GetMethod("Fetch",Flags).Invoke(View(),null);
  yield return Wait(()=>View()&&View().content.childCount==5,"home shows five replays without the failure threshold");
  Check(!View().retry.gameObject.activeSelf&&View().content.gameObject.activeInHierarchy,"successful retry restores the gallery list");
  var eliteTab=(Button)Get(View(),"elite");
  eliteTab.onClick.Invoke();
  yield return Wait(()=>View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="清北1"),"elite tab fetches its own real replay rows");
  Check(!eliteTab.interactable,"selected tab suppresses duplicate clicks");
  yield return new WaitForSecondsRealtime(.5f);
  Capture("gallery-elite",720,1564);Capture("gallery-short",720,1280);
  Mode("ready");
  typeof(PotMasterReplayView).GetMethod("Fetch",Flags).Invoke(View(),null);
  yield return Wait(()=>View().content.childCount==10,"gallery shows the top ten");
  var galleryScroll=View().content.GetComponentInParent<ScrollRect>();
  var lastRow=(RectTransform)View().content.GetChild(9);
  galleryScroll.verticalNormalizedPosition=1;
  var initialBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(galleryScroll.viewport,lastRow);
  Check(initialBounds.max.y<galleryScroll.viewport.rect.yMin,"tenth row starts below the viewport");
  Capture("gallery-top-ten",720,1564);
  galleryScroll.verticalNormalizedPosition=0;
  var scrolledBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(galleryScroll.viewport,lastRow);
  Check(scrolledBounds.min.y>=galleryScroll.viewport.rect.yMin-1,"scrolling exposes the full tenth row");
  Capture("gallery-scrolled",720,1280);
  galleryScroll.verticalNormalizedPosition=1;
  Mode("prefetch");
  var watch=Watch();
  Check(watch.targetGraphic is Image watchArt&&watchArt.sprite&&watchArt.sprite.name=="pot-button"&&
        watchArt.GetComponentInChildren<Text>().text=="回放","gallery replay uses the blue framed artwork and replay label");
  watch.interactable=false;
  CheckReplayEntrySound(watch,false,true,"disabled gallery replay stays silent");
  Check(!Object.FindObjectOfType<Match3DCommonDialog>(),"disabled gallery replay stays closed");
  watch.interactable=true;
  CheckReplayEntrySound(watch,true,true,"gallery replay plays click audio");
  var confirm=Object.FindObjectOfType<Match3DCommonDialog>();
  Check(confirm&&ads==0,"home watch confirms before requesting an ad");
  yield return Wait(()=>Get(View(),"prefetchedReplay") is PotReplayService.Reply reply&&reply.ok,"selected replay downloads before the ad");
  Check(!PotReplayPlayer.Active,"prefetched replay stays locked before the ad");
  confirm.right.onClick.Invoke();
  Check(ads==1,"confirmed replay requests exactly one ad");
  Check(!Watch().interactable&&!((Button)Get(View(),"bachelor")).interactable,"watch and other tab are disabled during the ad");
  var elementaryTab=(Button)Get(View(),"elementary");
  Check(!elementaryTab.interactable,"elementary tab is disabled during the ad");
  CheckReplayEntrySound(elementaryTab,false,true,"disabled elementary tab stays silent");
  pending(true,null);
  yield return Wait(()=>PotReplayPlayer.Active&&PotReplayPlayer.Instance.IsPlaying,"elite replay starts",45);
  Mode("success");
  PotReplayPlayer.Instance.Exit();
  yield return Wait(()=>View()&&View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="清北1"),"exit restores the elite tab");
  elementaryTab=(Button)Get(View(),"elementary");
  yield return Wait(()=>elementaryTab&&elementaryTab.IsInteractable(),"elementary tab is clickable after the gallery opens");
  Check(elementaryTab.GetComponentInChildren<Text>().text=="小学局","home shows the elementary tab");
  CheckReplayEntrySound(elementaryTab,true,true,"elementary tab plays click audio");
  yield return Wait(()=>View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="小学1"),"elementary tab fetches its own replay rows");
  Check(!elementaryTab.interactable&&((Image)elementaryTab.targetGraphic).sprite.name=="pot-gallery-tab-on","elementary tab is selected");
  Capture("gallery-elementary",720,1564);
  CheckReplayEntrySound(Watch(),false,false,"gallery replay respects the effects setting");
  confirm=Object.FindObjectOfType<Match3DCommonDialog>();
  Check(confirm&&confirm.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("小学局")),"elementary tab opens the elementary replay confirmation");
  confirm.right.onClick.Invoke();
  Check(ads==2,"elementary tab requests one ad per confirmation");
  pending(true,null);
  yield return Wait(()=>PotReplayPlayer.Active&&PotReplayPlayer.Instance.IsPlaying,"replay from the elementary tab starts",45);
  PotReplayPlayer.Instance.Exit();
  yield return Wait(()=>View()&&View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="小学1"),"exit restores the elementary tab");
  Check(!((Button)Get(View(),"elementary")).interactable,"restored elementary tab stays selected");
  ((Button)Get(View(),"bachelor")).onClick.Invoke();
  yield return Wait(()=>View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="本科1"),"bachelor tab can be selected again");
  View().close.onClick.Invoke();yield return null;
  ads=0;
  foreach(var (tier,name) in new[]{("bachelor","本科"),("elite","清北"),("elementary","小学")}){
   Mode(tier=="bachelor"?"empty":"five");
   Set(flow,"<Stage>k__BackingField",2);
   Set(flow,"dailyLevel",new Match3DDailyLevel{tier=tier,date=Match3DFlow.Today});
   typeof(Match3DFlow).GetMethod("Result",Flags).Invoke(flow,new object[]{false,"失败",0f});
   var entry=Object.FindObjectOfType<PotMasterReplayEntry>();
   Check(entry,tier+" failure entry exists immediately");
   var result=entry.GetComponent<Match3DResultView>();
   var button=result.GetComponentsInChildren<Button>().Single(b=>b.name=="Pot master replay entry");
   var entryRect=(RectTransform)button.transform;
   var continuation=(RectTransform)result.secondary.transform;
   Check(button.interactable&&((Image)button.targetGraphic).sprite.name=="image_btn_red02",tier+" uses the red button");
   Check(entryRect.anchoredPosition.y+entryRect.rect.height*.5f<continuation.anchoredPosition.y-continuation.rect.height*.5f,tier+" replay button fits below continue");
   yield return new WaitForSecondsRealtime(.5f);
   if(tier=="elementary"){Capture("failure",720,1564);Capture("failure-short",720,1280);}
   button.interactable=false;
   CheckReplayEntrySound(button,false,true,tier+" disabled replay entry stays silent");
   Check(!View(),tier+" disabled replay entry stays closed");
   button.interactable=true;
   CheckReplayEntrySound(button,true,true,tier+" replay entry plays click audio");
   yield return Wait(()=>View()&&(tier=="bachelor"?View().status.text=="今天暂时还没有公开通关回放":
    View().content.GetComponentsInChildren<Text>().Any(t=>t.text==name+"1")),tier+" shows its own gallery or empty state");
   Check(!View().GetComponentsInChildren<Button>(true).Any(b=>b.name.EndsWith(" tab")),tier+" gallery has no tabs");
   Check(View().GetComponentsInChildren<Image>().Any(i=>i.name=="Gallery Panel"),tier+" reuses the home gallery");
   View().close.onClick.Invoke();yield return null;
   Check(result.gameObject.activeInHierarchy,tier+" close restores failure");
   if(tier=="elementary"){
    Mode("success");
    CheckReplayEntrySound(button,false,false,"replay entry respects the effects setting");
    yield return Wait(()=>View()&&View().content.childCount==10,"elementary gallery lists the top ten");
    yield return new WaitForSecondsRealtime(.5f);Capture("failure-gallery",720,1564);
    CheckReplayEntrySound(Watch(),false,false,"gallery replay respects the effects setting");
    var unlock=Object.FindObjectOfType<Match3DCommonDialog>();
    Check(unlock&&unlock.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("小学局")),"elementary confirmation has the current tier");
    unlock.right.onClick.Invoke();Check(ads==1,"one confirmation requests one ad");pending(true,null);
    yield return Wait(()=>PotReplayPlayer.Active&&PotReplayPlayer.Instance.IsPlaying,"elementary replay starts",45);
    PotReplayPlayer.Instance.Exit();
    yield return Wait(()=>View()&&View().content.GetComponentsInChildren<Text>().Any(t=>t.text=="小学1"),"playback exit restores elementary gallery");
    Check(!View().GetComponentsInChildren<Button>(true).Any(b=>b.name.EndsWith(" tab")),"playback exit preserves hidden tabs");
    View().close.onClick.Invoke();yield return null;
   }
  }
  Mode("ready");ads=0;
  flow.ShowPotMasterReplays();yield return Wait(()=>View()&&View().content.childCount==10,"reopen list");Watch().onClick.Invoke();pending(true,null);View().close.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);Check(!View()&&!PotReplayPlayer.Active,"closed modal ignores late download");
  flow.ShowPotMasterReplays();yield return Wait(()=>View()&&View().content.childCount==10,"account guard list");Watch().onClick.Invoke();var late=pending;Set(account,"<State>k__BackingField",new Match3DInvitations.Reply{inviteCode="other"});yield return null;late(true,null);yield return null;Check(!View()&&!PotReplayPlayer.Active,"account switch ignores ad callback");
  Set(account,"<State>k__BackingField",new Match3DInvitations.Reply{inviteCode=Owner});Mode("success");flow.ShowPotMasterReplays();yield return Wait(()=>View()&&View().content.childCount==10,"playable fixture list");Watch().onClick.Invoke();pending(true,null);
  yield return Wait(()=>PotReplayPlayer.Active&&PotReplayPlayer.Instance.IsPlaying,"paid replay actually starts",45);Check(flow.ScreenName=="pot-replay","replay screen active");PotReplayPlayer.Instance.Exit();yield return Wait(()=>View()&&View().content.childCount==10,"exit returns to masters list");
  int before=ads;Watch().onClick.Invoke();Check(ads==before+1,"watch again requires new ad");pending(false,"取消");
  Mode("version");Watch().onClick.Invoke();pending(true,null);yield return Wait(()=>View().status.text.Contains("已更新"),"daily version changed during ad cannot play stale replay");Check(!Access().Paid(new string('a',64)),"version change clears retry qualification");
  Mode("error");View().retry.onClick.Invoke();yield return Wait(()=>View().retry.gameObject.activeSelf,"network error exposes retry");
 }
 static void CheckReplayEntrySound(Button button,bool plays,bool effectsEnabled,string message){
  var audio=(AudioSource)Get(flow,"effects");
  const string key="goose.effects";
  bool had=PlayerPrefs.HasKey(key);int previous=PlayerPrefs.GetInt(key,1);
  try{
   PlayerPrefs.SetInt(key,effectsEnabled?1:0);
   audio.Stop();
   button.OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
   Check(audio.isPlaying==plays,message);
  }finally{
   if(had)PlayerPrefs.SetInt(key,previous);else PlayerPrefs.DeleteKey(key);
  }
 }
 static void Capture(string name,int w,int h){
  var canvas=(Canvas)Get(flow,"canvas");var camera=new GameObject("Pot capture").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;
  var rt=new RenderTexture(w,h,24);rt.Create();camera.targetTexture=rt;var old=RenderTexture.active;var mode=canvas.renderMode;
  canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();var home=Object.FindObjectOfType<Match3DHomeView>();if(home)typeof(Match3DHomeView).GetMethod("Layout",Flags).Invoke(home,null);foreach(var fit in Object.FindObjectsOfType<Match3DUIFitContent>())fit.Fit();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
  var texture=new Texture2D(w,h,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,w,h),0,0);texture.Apply();File.WriteAllBytes(Out+name+".png",texture.EncodeToPNG());canvas.renderMode=mode;canvas.worldCamera=null;RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);
 }
}
