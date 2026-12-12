using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class Match3DReviveValidation {
    const string Output="work/revive-ui";
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    [InitializeOnLoadMethod]static void Init(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){Match3DReviveBuilder.Build();Directory.CreateDirectory(Output);File.WriteAllText(Output+"/validation.txt","");SessionState.SetBool("revive-validation",true);EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
    static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("revive-validation",false))EditorApplication.delayCall+=()=>new GameObject("Revive tests").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());}
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);File.AppendAllText(Output+"/validation.txt","PASS "+message+"\n");}
    static object Field(object target,string name)=>target.GetType().GetField(name,Flags).GetValue(target);
    static IEnumerator Guard(){var steps=Check();while(true){object current;try{if(!steps.MoveNext())break;current=steps.Current;}catch(Exception e){File.AppendAllText(Output+"/validation.txt","FAIL "+e);Debug.LogException(e);(steps as IDisposable)?.Dispose();SessionState.SetBool("revive-validation",false);EditorApplication.Exit(1);yield break;}yield return current;}SessionState.SetBool("revive-validation",false);EditorApplication.Exit(0);}
    static IEnumerator Check(){
        Match3DRewardAcquisition.Configure(new Match3DRewardAcquisition.Configuration{sharesEnabled=false});
        yield return new WaitUntil(()=>Match3DFlow.Instance&&Match3DGameRecords.Instance&&Match3DInvitations.Instance&&UnityEngine.Object.FindObjectOfType<Match3DHomeView>());
        var flow=Match3DFlow.Instance;var records=Match3DGameRecords.Instance;
        records.StopAllCoroutines();Match3DInvitations.Instance.StopAllCoroutines();
        string[] keys={"goose.result.date","goose.result.attempts","goose.records.queue.v1","goose.result.best."+flow.library.themes[0].id+".2"};
        string date=PlayerPrefs.GetString(keys[0],"");int attempts=PlayerPrefs.GetInt(keys[1],0);string queue=PlayerPrefs.GetString(keys[2],"");float best=PlayerPrefs.GetFloat(keys[3],0);
        Match3DRewardedVideo.EditorShowOverride=done=>done(true,null);
        int interstitials=0;string interstitialId=null;bool settledBeforeAd=false;
        Match3DRewardedVideo.EditorInterstitialOverride=id=>{
            interstitials++;interstitialId=id;
            settledBeforeAd=!flow.RevivePending&&Field(records,"active")==null&&UnityEngine.Object.FindObjectOfType<Match3DResultView>();
        };
        try{
            flow.Begin(0);BoardCreationTestSupport.FinishPending(flow);flow.NextStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            var input=InputController.Instance;var board=LevelGenerator.Instance.objectsOnScene;
            var record=Field(records,"active");int attempt=PlayerPrefs.GetInt(keys[1]);
            var seven=board.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray();Assert(seven.Length==7,"fixture has seven nonmatching objects");
            GameManager.Instance.currentLevelTime=100;
            Assert(BoardTools.RunPaid(3,()=>BoardTools.AddTime())&&GameManager.Instance.currentLevelTime==280,"independent add-time tool still grants 180 seconds");
            GameManager.Instance.currentLevelTime=123;
            foreach(var obj in seven)input.AddObjectOnStack(obj,false);
            Assert(flow.RevivePending&&flow.BlocksGameplay&&Time.timeScale==0,"full tray opens revive and pauses gameplay");
            Assert(ReferenceEquals(record,Field(records,"active")),"offer does not finish the active game record");
            flow.HandleResult(false);var popup=UnityEngine.Object.FindObjectOfType<Match3DReviveView>();Assert(UnityEngine.Object.FindObjectsOfType<Match3DReviveView>().Length==1,"duplicate failure does not create duplicate popup");
            yield return new WaitForSecondsRealtime(.6f);Capture("clear");float time=GameManager.Instance.currentLevelTime;
            Action<bool,string> adReply=null;int adRequests=0;
            Match3DRewardedVideo.EditorShowOverride=done=>{adRequests++;adReply=done;};
            popup.revive.onClick.Invoke();popup.revive.onClick.Invoke();
            Assert(adRequests==1&&flow.RevivePending&&!flow.ClearReviveUsed&&input.objectsOnStack.Count==7,"ad pending blocks duplicate clicks and grants nothing");
            adReply(false,"未完整观看");Assert(popup.group.interactable&&flow.RevivePending&&!flow.ClearReviveUsed,"early close preserves allowance and allows retry");
            popup.revive.onClick.Invoke();adReply(false,"广告加载失败");Assert(popup.group.interactable&&!flow.ClearReviveUsed,"ad failure grants nothing and allows retry");
            popup.revive.onClick.Invoke();adReply(true,null);adReply(true,null);
            Match3DRewardedVideo.EditorShowOverride=done=>done(true,null);
            Assert(!flow.RevivePending&&!flow.BlocksGameplay&&flow.ClearReviveUsed&&GameManager.Instance.GameIsPlaying(),"clear revival resumes same board once");
            Assert(input.objectsOnStack.Count==0&&BoardTools.StoredCount==7&&seven.All(x=>x&&board.Contains(x)&&BoardTools.IsStored(x)),"all seven objects remain collectible in storage");
            Assert(BoardTools.UsedCount(0)==0&&Mathf.Abs(time-GameManager.Instance.currentLevelTime)<.01f,"clear revival does not spend move tool or change timer");
            Assert(ReferenceEquals(record,Field(records,"active"))&&PlayerPrefs.GetInt(keys[1])==attempt,"revival preserves record and challenge count");
            yield return new WaitForSeconds(.5f);
            // Seven stored objects form columns of 3, 2, 2; only the last in each is emphasized.
            foreach(var obj in seven){
                int index=Array.IndexOf(seven,obj);bool top=index>=4;
                var expected=ItemFlightMotion.StoreScale(obj,obj.transform.localScale)*BoardToolVisual.StoreSize*(top?1.25f:1f);
                Assert(Vector3.Distance(obj.transform.localScale,expected)<.001f,"stored scale "+index+" top="+top);
            }
            Capture("pot-store-top-125");
            var promoted=seven[3];
            input.AddObjectOnStack(seven[6],false);yield return new WaitForSeconds(.5f);
            var promotedScale=ItemFlightMotion.StoreScale(promoted,promoted.transform.localScale)*BoardToolVisual.StoreSize*1.25f;
            Assert(Vector3.Distance(promoted.transform.localScale,promotedScale)<.001f,"taking top smoothly promotes next item to 125 percent");
            Assert(!BoardTools.IsStored(seven[6])&&input.objectsOnStack.Contains(seven[6]),"enlarged top returns to tray");
            Capture("pot-store-top-promoted");
            string kind=seven[0].name;var triple=board.Where(x=>x.name==kind).Take(3).ToArray();int before=board.Count;
            foreach(var obj in triple)input.AddObjectOnStack(obj,false);yield return new WaitForSeconds(1);
            Assert(board.Count==before-3,"stored objects can be picked and matched after revival");
            GameManager.Instance.currentLevelTime=0;flow.HandleResult(false);
            Assert(!flow.RevivePending&&!flow.TimeReviveUsed&&GameManager.Instance.currentLevelTime==0&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL&&UnityEngine.Object.FindObjectOfType<Match3DResultView>(),"timeout after clear revival directly fails without adding time");
            Assert(Field(records,"active")==null,"terminal timeout finishes record");
            Assert(flow.ReviveUsage.time.ad==0&&flow.ReviveUsage.time.share==0&&flow.ReviveUsage.time.free==0,"legacy time revival counters remain zero");
            UnityEngine.Object.FindObjectOfType<Match3DResultView>().primary.onClick.Invoke();BoardCreationTestSupport.FinishPending(flow);yield return null;
            Assert(!flow.ClearReviveUsed&&!flow.TimeReviveUsed,"retry resets both revive allowances");
            board=LevelGenerator.Instance.objectsOnScene;
            foreach(var obj in board.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            yield return new WaitForSecondsRealtime(.5f);UnityEngine.Object.FindObjectOfType<Match3DReviveView>().revive.onClick.Invoke();yield return new WaitForSeconds(.5f);
            foreach(var obj in board.Where(x=>!BoardTools.IsStored(x)).GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            Assert(!flow.RevivePending&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL,"second full tray cannot reuse clear revival");
            flow.RestartStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            foreach(var obj in LevelGenerator.Instance.objectsOnScene.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            yield return new WaitForSecondsRealtime(.5f);
            Assert(interstitials==0,"offers, video retries, completed revival and automatic losses never show an interstitial");
            popup=UnityEngine.Object.FindObjectOfType<Match3DReviveView>();popup.close.onClick.Invoke();popup.close.onClick.Invoke();
            flow.HandleResult(false);
            Assert(!flow.RevivePending&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL&&Field(records,"active")==null,"closing revive settles failure without restart");
            Assert(interstitials==1&&interstitialId=="adunit-66d0b8a9dabbda90"&&settledBeforeAd,"explicit decline requests the configured interstitial once after settlement");
            Assert(flow.ReviveUsage.clear.ad==0,"interstitial does not grant or count a revival");
            flow.RestartStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            foreach(var obj in LevelGenerator.Instance.objectsOnScene.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            yield return new WaitForSecondsRealtime(.5f);
            GameManager.Instance.currentLevelTime=0;
            UnityEngine.Object.FindObjectOfType<Match3DReviveView>().revive.onClick.Invoke();
            Assert(!flow.RevivePending&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL&&interstitials==1,"timeout while accepting revival is not a decline");
            flow.RestartStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            GameManager.Instance.currentLevelTime=0;
            foreach(var obj in LevelGenerator.Instance.objectsOnScene.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            flow.HandleResult(false);
            Assert(!flow.RevivePending&&!flow.ClearReviveUsed&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL,"simultaneous timeout and full tray cannot offer revival");
            flow.RestartStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            foreach(var obj in LevelGenerator.Instance.objectsOnScene.GroupBy(x=>x.name).SelectMany(g=>g.Take(2)).Take(7).ToArray())input.AddObjectOnStack(obj,false);
            yield return new WaitForSecondsRealtime(.5f);
            Match3DRewardedVideo.EditorShowOverride=done=>adReply=done;
            UnityEngine.Object.FindObjectOfType<Match3DReviveView>().revive.onClick.Invoke();
            flow.RestartStage();BoardCreationTestSupport.FinishPending(flow);yield return null;
            adReply(true,null);
            Assert(!flow.RevivePending&&!flow.ClearReviveUsed&&flow.ReviveUsage.clear.ad==0,"stale revival callback cannot revive or consume allowance on restarted board");
            var timeoutRecord=(Match3DGameRecords.Record)Field(records,"active");
            GameManager.Instance.currentLevelTime=0;flow.HandleResult(false);
            Assert(!flow.RevivePending&&!flow.TimeReviveUsed&&GameManager.Instance.currentLevelTime==0&&GameManager.Instance.gameStatus==GameManager.GameStatus.FAIL,"empty tray timeout directly fails");
            Assert(timeoutRecord!=null&&timeoutRecord.status=="fail"&&timeoutRecord.endReason=="timeout"&&!timeoutRecord.timeReviveUsed,"timeout record contains no time revival");
            Assert(interstitials==1,"timeouts and stale callbacks do not request another interstitial");
        }finally{Match3DRewardedVideo.EditorInterstitialOverride=null;Match3DRewardedVideo.EditorShowOverride=null;Match3DRewardAcquisition.Configure(null);flow.Home();PlayerPrefs.SetString(keys[0],date);PlayerPrefs.SetInt(keys[1],attempts);PlayerPrefs.SetString(keys[2],queue);PlayerPrefs.SetFloat(keys[3],best);PlayerPrefs.Save();}
    }
    static void Capture(string name){
        var c=Camera.main;var canvases=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(x=>x.isRootCanvas&&x.gameObject.activeInHierarchy).ToArray();var modes=canvases.Select(x=>x.renderMode).ToArray();var cameras=canvases.Select(x=>x.worldCamera).ToArray();var distances=canvases.Select(x=>x.planeDistance).ToArray();var rt=new RenderTexture(720,1280,24);rt.Create();var old=c.targetTexture;var oldAspect=c.aspect;var active=RenderTexture.active;c.targetTexture=rt;c.aspect=720f/1280;
        for(int i=0;i<canvases.Length;i++){canvases[i].renderMode=RenderMode.ScreenSpaceCamera;canvases[i].worldCamera=c;canvases[i].planeDistance=1;}
        foreach(var presentation in UnityEngine.Object.FindObjectsOfType<Match3DThemePresentation>())if(presentation.Active)presentation.Fit();
        Match3DTray.Instance.SendMessage("LateUpdate");
        foreach(var visual in UnityEngine.Object.FindObjectsOfType<BoardToolVisual>())visual.SendMessage("LateUpdate");
        var tools=UnityEngine.Object.FindObjectOfType<BoardTools>();
        if(tools){
            var columns=(System.Collections.Generic.List<GameObject>[])Field(tools,"columns");
            for(int col=0;col<columns.Length;col++)for(int i=0;i<columns[col].Count;i++){
                var obj=columns[col][i];var rotation=BoardTools.StoreRotation(obj);
                obj.transform.SetPositionAndRotation(BoardTools.StoreItemPosition(obj,BoardTools.StorePosition(col,i,columns[col].Count),rotation,obj.transform.localScale),rotation);
            }
        }
        if(ComboProbeController.Instance)ComboProbeController.Instance.View.SendMessage("LateUpdate");
        Canvas.ForceUpdateCanvases();foreach(var fit in UnityEngine.Object.FindObjectsOfType<Match3DUIFitContent>())fit.Fit();Canvas.ForceUpdateCanvases();c.Render();RenderTexture.active=rt;var tex=new Texture2D(720,1280,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,720,1280),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+"-720x1280.png",tex.EncodeToPNG());c.targetTexture=old;c.aspect=oldAspect;RenderTexture.active=active;
        for(int i=0;i<canvases.Length;i++){canvases[i].renderMode=modes[i];canvases[i].worldCamera=cameras[i];canvases[i].planeDistance=distances[i];}UnityEngine.Object.Destroy(tex);rt.Release();UnityEngine.Object.Destroy(rt);
    }
}
