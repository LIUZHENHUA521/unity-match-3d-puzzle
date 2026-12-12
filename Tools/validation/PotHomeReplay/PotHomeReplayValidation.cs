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
public static class PotHomeReplayValidation {
    const string Key="pot.home.replay.validation",Output="work/pot-home-replay",Owner="pot-home-validation-a",Other="pot-home-validation-b";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static PotHomeReplayValidation(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))EditorApplication.delayCall+=()=>new GameObject("Pot home replay validation").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());};}
    public static void Run(){SessionState.SetBool(Key,true);File.WriteAllText(Output+"/checks.txt","");EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText(Output+"/checks.txt","PASS "+text+"\n");}
    static IEnumerator Guard(){
        string error=null;yield return Match3DStartupRunner.Run(Core(),e=>error=e.ToString());
        foreach(var owner in new[]{Owner,Other})foreach(var tier in new[]{"bachelor","elite","elementary"})PlayerPrefs.DeleteKey("pot.home-replay.win."+owner+"."+tier);
        SessionState.SetBool(Key,false);File.AppendAllText(Output+"/checks.txt",error==null?"COMPLETE\n":"FAIL "+error+"\n");EditorApplication.Exit(error==null?0:1);
    }
    static void Mode(string value)=>File.WriteAllText(Output+"/api-mode",value);
    static void Account(string owner){
        var account=Match3DInvitations.Instance;
        typeof(Match3DInvitations).GetProperty("PotEditorPlayerId").SetValue(account,"");
        typeof(Match3DInvitations).GetProperty("State").SetValue(account,new Match3DInvitations.Reply{inviteCode=owner});
        typeof(Match3DInvitations).GetField("token",Private).SetValue(account,"pot-local-fixture");
    }
    static Match3DUIView Home()=>Object.FindObjectOfType<Match3DHomeView>().GetComponent<Match3DUIView>();
    static Text Caption(string key)=>Home().Get<Button>(key).transform.Find("Pot replay caption").GetComponent<Text>();
    static bool Loading(){var tip=(Match3DTips)typeof(Match3DFlow).GetField("potReplayDownloadTip",Private).GetValue(Match3DFlow.Instance);return tip&&tip.gameObject.activeInHierarchy;}
    static string[] IDs()=> (string[])typeof(PotHomeReplayEntry).GetField("ids",Private).GetValue(Object.FindObjectOfType<PotHomeReplayEntry>());
    static IEnumerator Wait(Func<bool> condition,string message){float end=Time.realtimeSinceStartup+12;while(!condition()&&Time.realtimeSinceStartup<end)yield return null;Check(condition(),message);}
    static IEnumerator Core(){
        yield return Wait(()=>Match3DFlow.Instance&&Match3DFlow.Instance.StartupComplete,"startup completes");
        var flow=Match3DFlow.Instance;
        foreach(var service in flow.GetComponents<MonoBehaviour>())if(service!=flow){
            service.StopAllCoroutines();service.enabled=false;
            service.GetType().GetField("endpoint",Private)?.SetValue(service,File.ReadAllText(Output+"/endpoint"));
        }
        var replay=PotReplayService.Instance;
        // Keep the service enabled for explicit upload calls, while disposing its automatic queue.
        var queueField=typeof(PotReplayService).GetField("queueRoutine",Private);
        (queueField.GetValue(replay) as IDisposable)?.Dispose();queueField.SetValue(replay,null);replay.enabled=true;
        Account(Owner);PlayerPrefs.DeleteKey("pot.replay.state.v1."+Owner);PlayerPrefs.DeleteKey("pot.replay.state.v1."+Other);foreach(var tier in new[]{"bachelor","elite","elementary"})PlayerPrefs.DeleteKey("pot.home-replay.win."+Owner+"."+tier);
        Mode("pending");flow.Home();yield return new WaitForSecondsRealtime(1.2f);
        Check(new[]{"Pot Elementary","Bachelor","Elite"}.All(key=>!Caption(key).gameObject.activeSelf),"all unfinished tiers retain original reward artwork");
        foreach(var key in new[]{"Bachelor","Elite"})Check(Home().Get<Button>(key).GetComponentsInChildren<Image>().Count(x=>x.sprite&&x.sprite.name.StartsWith("PotHome"))==4,key+" background title packet and caption are separate sprites");
        Capture("pot-home-normal",720,1565);
        var win=new Match3DGameRecords.Record{stage=2,status="win",levelSeed=123,challengeTier="bachelor",levelDate=Match3DFlow.Today};
        PotHomeReplayState.MarkWin(Owner,win);flow.Home();yield return new WaitForSecondsRealtime(1.2f);
        const string graduated="今日已毕业 ｜ 查看回放";
        Check(Caption("Bachelor").text==graduated&&Caption("Bachelor").gameObject.activeSelf,"a local win switches the home card immediately");
        Check(PotReplayLocalState.Caption(Owner,Match3DFlow.Today,"bachelor")=="本局回放未保存","a win with no recording must not promise synchronization");
        var localRecord=new Match3DGameRecords.Record{recordId=new string('c',32),status="win",stage=2};
        PotReplayLocalState.Start(Owner,localRecord,new Match3DDailyLevel{date=Match3DFlow.Today,tier="bachelor"});
        PotReplayLocalState.Set(Owner,localRecord.recordId,"queued",result:"win");
        Check(PotReplayLocalState.Caption(Owner,Match3DFlow.Today,"bachelor")=="回放待同步","complete queued win remains pending");
        PotReplayLocalState.Set(Owner,localRecord.recordId,"uploading");
        Check(PotReplayLocalState.Caption(Owner,Match3DFlow.Today,"bachelor")=="回放同步中","in flight shows uploading");
        PotReplayLocalState.Set(Owner,localRecord.recordId,"failed","memory");
        Check(PotReplayLocalState.Caption(Owner,Match3DFlow.Today,"bachelor")=="本局回放未保存","terminal failure reports missing replay");
        PotReplayLocalState.Set(Owner,localRecord.recordId,"queued");
        win.challengeTier="elementary";
        PotHomeReplayState.MarkWin(Owner,win);
        flow.Home();yield return new WaitForSecondsRealtime(1.2f);
        Check(Caption("Pot Elementary").gameObject.activeSelf&&Caption("Pot Elementary").text==graduated&&
            Home().Get<Button>("Pot Elementary").image.sprite.name=="PotHomeElementaryGraduated","elementary win replaces only the reward row");
        Home().Get<Button>("Pot Elementary").onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
        Check(flow.ScreenName=="home"&&!PotReplayPlayer.Active,"graduated elementary with no replay cannot start a game");
        Mode("elementary-bill");Home().Get<Button>("Pot Elementary").onClick.Invoke();
        yield return Wait(()=>Object.FindObjectOfType<Match3DRewardPopup>(),"graduated elementary still offers an unclaimed packet");
        var rewardDialog=Object.FindObjectOfType<Match3DRewardPopup>();
        Check(rewardDialog.buttonLabel.text=="领取奖学金" &&
            rewardDialog.items.GetComponentsInChildren<Match3DRewardItemView>().Single().caption.text=="0.1元" &&
            rewardDialog.GetComponentsInChildren<Button>().Count(b=>b.gameObject!=rewardDialog.gameObject)==1 &&
            !rewardDialog.potScreenshotHint.gameObject.activeSelf,"elementary packet uses the reward artwork with just one visible action");
        var backdrop=rewardDialog.GetComponent<Button>();
        backdrop.onClick.Invoke();yield return null;
        Check(!rewardDialog && flow.ScreenName=="home","dismissing an unclaimed packet lets the existing replay entry continue");

        var certificatePanel=(Match3DUIView)typeof(Match3DFlow).GetMethod("OpenModal",Private).Invoke(flow,new object[]{"PotCertificate"});
        var certificate=certificatePanel.GetComponent<PotCertificateView>();
        typeof(Match3DFlow).GetField("potCertificate",Private).SetValue(flow,certificate);
        typeof(Match3DFlow).GetField("potCertificatePreview",Private).SetValue(flow,true);
        certificate.Configure(new PotCertificateData{rewardTier="elementary",dateKey=Match3DFlow.Today},()=>{});
        Check(certificate.buttonLabel.text=="领取奖学金","certificate uses the same scholarship action as the reward popup");
        certificate.Skip();
        var voucherPopup=Match3DUIView.Load("RewardReceived",certificate.transform).GetComponent<Match3DRewardPopup>();
        voucherPopup.Configure(new[]{Match3DRewardItem.RedPacket(2)});
        Check(voucherPopup.buttonLabel.text=="联系客服" && voucherPopup.potScreenshotHint.gameObject.activeSelf &&
            voucherPopup.GetComponentsInChildren<Button>().Length==2,"voucher receipts keep both original actions and screenshot guidance");
        Object.Destroy(voucherPopup.gameObject);
        yield return null;
        Match3DRewards.Instance.OpenPotElementaryReward("fixture-bill",Owner);
        yield return new WaitForSecondsRealtime(.6f);
        rewardDialog=Object.FindObjectOfType<Match3DRewardPopup>();
        Check(rewardDialog && rewardDialog.transform.parent==certificate.transform && certificate.card.gameObject.activeInHierarchy &&
            !certificate.actions.gameObject.activeSelf,"reward covers the certificate and hides its original action");
        Capture("pot-elementary-reward",720,1565);
        var click=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
        Mode("elementary-pay-fail");rewardDialog.confirm.OnPointerClick(click);
        Check(!rewardDialog.confirm.interactable&&!rewardDialog.GetComponent<Button>().interactable,"payment locks claim and backdrop while pending");
        rewardDialog.confirm.OnPointerClick(click);
        yield return Wait(()=>rewardDialog.confirm.interactable,"unconfirmed payment releases the same claim button for retry");
        Check(!Object.FindObjectOfType<PotElementaryDialog>(),"unconfirmed payment does not show recruitment");
        Mode("elementary-pay-success");rewardDialog.confirm.OnPointerClick(click);
        yield return Wait(()=>Object.FindObjectOfType<PotElementaryDialog>(),"confirmed payment proceeds to volunteer recruitment");
        var invitation=Object.FindObjectOfType<PotElementaryDialog>();
        yield return new WaitForSecondsRealtime(.5f);
        var copy=invitation.GetComponentsInChildren<Text>().Single(t=>t.text.Contains("上不封顶"));
        Check(copy.text.Contains("每满 1 万浏览量") && copy.text.Contains("10 元") &&
            copy.preferredHeight<=copy.GetComponentInParent<ScrollRect>().GetComponent<RectTransform>().rect.height,
            "recruitment copy shows the uncapped rate within the popup");
        var learn=invitation.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>()?.text=="了解一下");
        Check(learn.GetComponentInChildren<Text>().fontSize==44 && ((RectTransform)learn.transform).rect.width==320 &&
            invitation.GetComponentsInChildren<Button>().Length==2 && !invitation.GetComponentsInChildren<Image>().Any(i=>i.name=="Illustration"),
            "invitation has a larger CTA and close control, with no illustration or secondary action");
        Capture("pot-elementary-volunteer",720,1565);
        var qrUrl=File.ReadAllText(Output+"/endpoint")+"/qr.png";
        yield return (IEnumerator)typeof(Match3DRewards).GetMethod("OpenPotVolunteerQr",Private)
            .Invoke(Match3DRewards.Instance,new object[]{qrUrl,"fixture-volunteer",Owner,invitation});
        yield return Wait(()=>Object.FindObjectOfType<PotElementaryDialog>()!=invitation,"volunteer QR download opens the group dialog");
        Check(Object.FindObjectOfType<PotElementaryDialog>().GetComponentsInChildren<Text>().Any(t=>t.text=="加入志愿者群"),
            "group dialog presents the join instructions after loading a QR image");
        Mode("pending");flow.Home();

        Check(!PotHomeReplayState.Won(Other,Match3DFlow.Today,"bachelor")&&!PotHomeReplayState.Won(Owner,"2000-01-01","bachelor"),"win markers isolate account and day");
        var row=new PotReplayService.Summary{id="a",status="win",stage=2,tier="bachelor",date=Match3DFlow.Today,resourceVersion=PotReplayData.Resources};
        Check(PotHomeReplayState.Matches(row,Match3DFlow.Today,"bachelor"),"uploaded matching win is accepted");
        row.status="fail";Check(!PotHomeReplayState.Matches(row,Match3DFlow.Today,"bachelor"),"failed replay is excluded");row.status="incomplete";Check(!PotHomeReplayState.Matches(row,Match3DFlow.Today,"bachelor"),"recovered incomplete replay is excluded");row.status="win";
        Check(!PotHomeReplayState.Matches(row,"2000-01-01","bachelor")&&!PotHomeReplayState.Matches(row,Match3DFlow.Today,"elite"),"other date or tier is excluded");row.resourceVersion="unsupported";Check(!PotHomeReplayState.Matches(row,Match3DFlow.Today,"bachelor"),"unsupported replay resources are excluded");
        Capture("pot-home-pending",720,1565);
        int notifications=0;Action<string> notified=owner=>{if(owner==Owner)notifications++;};replay.Uploaded+=notified;
        foreach(var mode in new[]{"finalized","already-ready"}){
            Mode(mode);string path=PotReplayService.PathFor(Owner,new string('e',32),".pending");PotReplayFiles.Write(path,"{}");
            yield return (IEnumerator)typeof(PotReplayService).GetMethod("UploadOne",Private).Invoke(replay,new object[]{Owner,path});
            Check(!PotReplayFiles.Exists(path),mode+" removes the completed queue entry");
        }
        Mode("upload-fail");string offline=PotReplayService.PathFor(Owner,new string('f',32),".pending");PotReplayFiles.Write(offline,"{}");
        yield return (IEnumerator)typeof(PotReplayService).GetMethod("UploadOne",Private).Invoke(replay,new object[]{Owner,offline});
        Check(PotReplayFiles.Exists(offline)&&PotReplayLocalState.Get(Owner,new string('f',32)).state=="queued","server failure retains payload for retry");
        var persisted=PotReplayLocalState.Get(Owner,new string('f',32));Check(persisted.attempts==1&&persisted.nextAttempt>PotReplayLocalState.Now,"retry delay is persisted");
        Mode("finalized");yield return (IEnumerator)typeof(PotReplayService).GetMethod("UploadOne",Private).Invoke(replay,new object[]{Owner,offline});
        Check(!PotReplayFiles.Exists(offline)&&PotReplayLocalState.Get(Owner,new string('f',32)).state=="synced","retry completes without reupload when server already has file");
        Check(notifications==3,"finalization retry and already-ready upload start both notify the home");
        Mode("ready");string completed=PotReplayService.PathFor(Owner,new string('d',32),".pending");PotReplayFiles.Write(completed,"{}");
        typeof(PotReplayService).GetMethod("CompleteUpload",Private).Invoke(replay,new object[]{Owner,completed});
        yield return Wait(()=>IDs().All(x=>!string.IsNullOrEmpty(x)),"upload completion refresh finds wins beyond the first 20 records");
        Check(new[]{"Pot Elementary","Bachelor","Elite"}.All(key=>Caption(key).text==graduated&&Caption(key).gameObject.activeSelf),"all completed tiers show graduation and replay");
        Check(IDs()[0]==new string('a',64)&&IDs()[1]==new string('b',64)&&IDs()[2]==new string('c',64),"each tier retains its own replay id");
        Check(!Home().Get<Button>("Bachelor").transform.Find("Pot home BachelorPacket").gameObject.activeSelf,"ready state removes red packet artwork from caption row");
        Capture("pot-home-ready",720,1565);
        Mode("download-fail");Home().Get<Button>("Bachelor").onClick.Invoke();Home().Get<Button>("Bachelor").onClick.Invoke();
        yield return new WaitForSecondsRealtime(2);
        Check(Loading(),"home failure path keeps loading tip visible while HTTP response is pending beyond 1.5 seconds");
        yield return new WaitForSecondsRealtime(1.4f);
        Check(!Loading(),"home download failure closes persistent tip");
        Check(!PotReplayPlayer.Active&&flow.ScreenName=="home"&&!(bool)typeof(PotHomeReplayEntry).GetField("opening",Private).GetValue(Object.FindObjectOfType<PotHomeReplayEntry>()),"download failure preserves home and permits retry");
        Mode("pending");Account(Other);yield return new WaitForSecondsRealtime(1.3f);
        Check(IDs().All(string.IsNullOrEmpty)&&!Caption("Bachelor").gameObject.activeSelf,"account switch clears prior replay and win state");
        Account(Owner);Mode("slow");flow.Home();yield return new WaitForSecondsRealtime(.2f);Account(Other);Mode("pending");yield return new WaitForSecondsRealtime(3.2f);
        Check(IDs().All(string.IsNullOrEmpty),"in-flight results from previous account cannot expose its replay");
        Account(Owner);Mode("download-ok");flow.Home();yield return Wait(()=>IDs()[0]!=null,"ready state restores from cloud after reopening home");
        Mode("download-cancel");Home().Get<Button>("Bachelor").onClick.Invoke();yield return new WaitForSecondsRealtime(.2f);
        Check(Loading(),"home click starts the shared persistent loading tip");
        flow.Home();Check(!Loading(),"leaving home during download clears loading tip");yield return new WaitForSecondsRealtime(3.2f);
        Check(!PotReplayPlayer.Active,"cancelled home download cannot open a replay later");
        Mode("download-ok");yield return Wait(()=>IDs()[0]!=null,"replay can be retried after cancelling download");
        Home().Get<Button>("Bachelor").onClick.Invoke();yield return new WaitForSecondsRealtime(2);
        Check(Loading()&&!PotReplayPlayer.Active,"actual home button keeps tip visible through slow download authorization");
        Capture("pot-home-downloading",720,1565);
        bool remained=true;float deadline=Time.realtimeSinceStartup+30;
        while(!(PotReplayPlayer.Active&&PotReplayPlayer.Instance.IsPlaying)&&Time.realtimeSinceStartup<deadline){remained&=Loading();yield return null;}
        Check(remained,"home tip remains visible through file download and scene preparation");
        Check(PotReplayPlayer.Active&&flow.ScreenName=="pot-replay"&&PotReplayPlayer.Instance.IsPlaying,"home entry downloads and opens the existing replay player");
        Check(!Loading(),"home loading tip is dismissed after first frame is ready");
        PotReplayPlayer.Instance.Exit();yield return null;Check(!PotReplayPlayer.Active&&Time.timeScale==1,"replay exit returns cleanly to home");
        Mode("elementary-honor");Account(Other);flow.Home();
        yield return Wait(()=>Caption("Pot Elementary").gameObject.activeSelf,"cloud certificate restores graduation before replay is ready");
        Check(IDs()[2]==null&&!Caption("Bachelor").gameObject.activeSelf,"cloud graduation only affects its own tier");
        replay.Uploaded-=notified;
    }
    static void Capture(string name,int width,int height){
        var camera=Camera.main;var previous=camera.targetTexture;float aspect=camera.aspect;
        var overlays=Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var oldCameras=overlays.Select(c=>c.worldCamera).ToArray();var distances=overlays.Select(c=>c.planeDistance).ToArray();
        var rt=new RenderTexture(width,height,24);rt.Create();var active=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
        try{
            camera.targetTexture=rt;camera.aspect=width/(float)height;
            foreach(var c in overlays){c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=camera;c.planeDistance=.5f;}
            Canvas.ForceUpdateCanvases();Object.FindObjectOfType<Match3DHomeView>().SendMessage("Layout");
            foreach(var fitter in Object.FindObjectsOfType<Match3DUIFitContent>())fitter.Fit();
            Canvas.ForceUpdateCanvases();
            camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
        }finally{for(int i=0;i<overlays.Length;i++){overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;overlays[i].worldCamera=oldCameras[i];overlays[i].planeDistance=distances[i];}camera.targetTexture=previous;camera.aspect=aspect;RenderTexture.active=active;Object.DestroyImmediate(texture);rt.Release();Object.DestroyImmediate(rt);}
    }
}
