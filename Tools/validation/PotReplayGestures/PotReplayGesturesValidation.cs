using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class PotReplayGesturesValidation {
    const string Key="pot.replay.gestures.validation",Output="work/pot-replay-gestures";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static PotReplayGesturesValidation(){EditorApplication.playModeStateChanged+=state=>{
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
            EditorApplication.delayCall+=()=>new GameObject("Pot replay validation").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());
    };}
    public static void Run(){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/checks.txt","");SessionState.SetBool(Key,true);EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
    static void Check(bool value,string message){if(!value)throw new Exception(message);File.AppendAllText(Output+"/checks.txt","PASS "+message+"\n");}
    static IEnumerator Guard(){
        float deadline=Time.realtimeSinceStartup+90;
        while((!Match3DFlow.Instance||!Match3DFlow.Instance.StartupComplete)&&Time.realtimeSinceStartup<deadline)yield return null;
        string error=null;var core=Match3DStartupRunner.Run(Core(),e=>error=e.ToString());
        while(true){bool more=false;try{more=core.MoveNext();}catch(Exception e){error=e.ToString();}if(!more||error!=null)break;yield return core.Current;}
        Time.timeScale=1;SessionState.SetBool(Key,false);File.AppendAllText(Output+"/checks.txt",error==null?"COMPLETE\n":"FAIL "+error+"\n");EditorApplication.Exit(error==null?0:1);
    }
    static IEnumerator Core(){
        foreach(var service in new MonoBehaviour[]{Match3DGameRecords.Instance,Match3DInvitations.Instance,PotReplayService.Instance})if(service){service.StopAllCoroutines();service.enabled=false;}
        var tipCanvas=(Canvas)typeof(Match3DFlow).GetField("canvas",Private).GetValue(Match3DFlow.Instance);
        var downloadTip=Match3DTips.Create(tipCanvas.transform);Time.timeScale=0;
        downloadTip.Show("下载回放中",persistent:true);yield return new WaitForSecondsRealtime(Match3DTips.Duration+.2f);
        Check(downloadTip.gameObject.activeSelf,"download tip remains visible beyond normal duration while game time is paused");
        downloadTip.Hide();Check(!downloadTip.gameObject.activeSelf,"download tip dismisses explicitly on completion or cancellation");
        downloadTip.Show("回放下载失败，请重试");yield return new WaitForSecondsRealtime(Match3DTips.Duration+.2f);
        Check(!downloadTip.gameObject.activeSelf,"ordinary failure tips still expire after persistent use");
        Object.Destroy(downloadTip.gameObject);Time.timeScale=1;
        var data=JsonUtility.FromJson<PotReplayData>(PotReplayTransfer.Unpack(File.ReadAllBytes(Output+"/fixture.json.gz")));
        var player=new GameObject("Pot replay player").AddComponent<PotReplayPlayer>();player.Load(data);
        float deadline=Time.realtimeSinceStartup+90;bool sawPreparation=false,tipStayedVisible=true;
        while(!(bool)typeof(PotReplayPlayer).GetField("ready",Private).GetValue(player)&&Time.realtimeSinceStartup<deadline){
            if(Match3DFlow.Instance.CreationInProgress){
                sawPreparation=true;
                var loadingTip=(Match3DTips)typeof(Match3DFlow).GetField("potReplayDownloadTip",Private).GetValue(Match3DFlow.Instance);
                tipStayedVisible&=loadingTip&&loadingTip.gameObject.activeInHierarchy;
            }
            yield return null;
        }
        Check(sawPreparation&&tipStayedVisible,"loading tip survives HUD replacement and stays visible throughout actual scene preparation");
        var completedTip=(Match3DTips)typeof(Match3DFlow).GetField("potReplayDownloadTip",Private).GetValue(Match3DFlow.Instance);
        Check(completedTip&&!completedTip.gameObject.activeSelf,"loading tip closes only once replay first frame is ready");
        Check((bool)typeof(PotReplayPlayer).GetField("ready",Private).GetValue(player),"actual uploaded v2 replay loads");player.Pause();yield return null;
        var hud=Object.FindObjectOfType<Match3DGameplayHUD>();
        Check(hud&&hud.footer.gameObject.activeInHierarchy&&hud.header.gameObject.activeSelf,"replay header and footer both visible");
        Check(!hud.footer.GetComponent<CanvasGroup>().blocksRaycasts&&!hud.footer.GetComponent<CanvasGroup>().interactable,"replay footer cannot trigger live actions");
        CheckToolBadges(player,hud,data);
        Check(Enumerable.Range(0,4).All(i=>hud.ReplayToolTarget(i).gameObject.activeInHierarchy),"all four tool icons stay visible");
        var tray=(RectTransform)typeof(Match3DTray).GetField("tray",Private).GetValue(Match3DTray.Instance);
        Check(tray.gameObject.activeInHierarchy,"seven-slot tray background visible in replay");
        yield return TrayChecks(player,data);
        var timeline=(PotReplayGestures)typeof(PotReplayPlayer).GetField("gestures",Private).GetValue(player);
        Check(timeline.cues.Count(c=>c.target==PotReplayGestures.Target.Item)==data.events.Count(e=>e.type=="pick"&&e.value==0),"manual picks shown; magnet and probe pickups never duplicate clicks");
        var manual=timeline.cues.First(c=>c.target==PotReplayGestures.Target.Item);player.Seek(manual.time+.06f);yield return null;
        var hand=(RectTransform)typeof(PotReplayGestures).GetField("hand",Private).GetValue(timeline);
        var circle=hand.Find("Pot replay circle").GetComponent<Image>();
        Check(circle.sprite&&circle.rectTransform.sizeDelta==new Vector2(81,84)&&circle.transform.GetSiblingIndex()==0&&!circle.raycastTarget,"original circle is rendered behind the hand without intercepting input");
        Check(hand.gameObject.activeSelf&&Mathf.Abs(hand.localScale.x-.92f)<.001f,"hand uses source 92 percent press scale");
        Vector3 position=hand.position,scale=hand.localScale,haloScale=circle.transform.localScale;yield return null;yield return null;
        Check(hand.position==position&&hand.localScale==scale,"paused replay freezes hand animation");
        Check(circle.transform.localScale==haloScale,"paused replay freezes circle pulse");
        player.SetSpeed(3);player.Seek(manual.time+.06f);Check(hand.position==position&&hand.localScale==scale,"speed changes do not alter an absolute-time gesture");
        player.Seek(Mathf.Min(data.duration,manual.time+5));player.Seek(manual.time+.06f);
        Check(hand.position==position&&hand.localScale==scale,"backward seek reconstructs identical hand state");
        Capture(player,manual.time+.06f,"pot-replay-item",720,1565);
        var tool=timeline.cues.FirstOrDefault(c=>c.target==PotReplayGestures.Target.Tool);
        Check(tool!=null,"real recording contains a tool use");Capture(player,tool.time+.06f,"pot-replay-tool",720,1565);
        Check(hand.localRotation==Quaternion.identity&&hand.localScale.x>0,"tool hand keeps the original upright orientation without mirroring");
        var probe=timeline.cues.FirstOrDefault(c=>c.target==PotReplayGestures.Target.Probe);
        if(probe!=null)Capture(player,probe.time+.06f,"pot-replay-probe",720,1565);
        else{
            var frame=data.frames.First(f=>f.presentation!=null&&f.presentation.columns.Any(c=>c.ids.Length>0));
            int column=Array.FindIndex(frame.presentation.columns,c=>c.ids.Length>0);
            var cue=new PotReplayGestures.Cue{target=PotReplayGestures.Target.Probe,index=column,time=frame.t,end=frame.t};
            timeline.cues.Clear();timeline.cues.Add(cue);Capture(player,frame.t+.06f,"pot-replay-probe",720,1565);
            Check(hand.gameObject.activeSelf,"probe hand resolves the visible recorded probe column");
        }
        TimelineChecks((RectTransform)hud.transform.parent);
        yield return ControlsChecks(player,hud,data,hand);
        Match3DFlow.Instance.ShowPotReplaySettings();
        Object.FindObjectOfType<Match3DSettingsSkin>().support.onClick.Invoke();yield return null;Check(!PotReplayPlayer.Active&&Time.timeScale==1,"exit restores game time and removes replay state");
        Check(GameObject.Find("Pot replay gestures")==null,"exit disposes hand overlay");
    }
    static IEnumerator TrayChecks(PotReplayPlayer player,PotReplayData data){
        // Find an actual landed row, retaining unchanged objects across delta frames.
        var poses=new Dictionary<int,PotReplayPose>();
        PotReplayFrame landed=null,flight=null,merge=null;
        int mergingId=-1;
        var rows=new List<PotReplayFrame>();
        foreach(var frame in data.frames){
            foreach(var item in frame.items)poses[item.id]=item;
            if(!frame.orthographic)continue;
            Vector3 Local(int id)=>Quaternion.Inverse(frame.cameraRotation)*(poses[id].p-frame.cameraPosition);
            if(landed!=null&&merge==null){
                var moving=frame.items.FirstOrDefault(p=>p.visible&&p.zone==3&&Mathf.Abs(Local(p.id).z-1.58f)<.002f);
                if(moving!=null){merge=frame;mergingId=moving.id;}
            }
            if(flight==null&&frame.tray.Length==1&&Local(frame.tray[0]).z>2)flight=frame;
            if(frame.tray.Length<2)continue;
            float step=-Local(frame.tray[0]).x/3;
            if(step>0&&frame.tray.Select((id,i)=>new{p=Local(id),i}).All(x=>
                Mathf.Abs(x.p.z-1.58f)<.002f&&Mathf.Abs(x.p.x-(x.i-3)*step)<.002f&&
                Mathf.Abs(x.p.y-Local(frame.tray[0]).y)<.002f)){
                rows.Add(frame);
                if(landed==null||frame.tray.Length>landed.tray.Length)landed=frame;
            }
        }
        Check(landed!=null,"recording contains a settled tray row");
        var objects=(Dictionary<int,GameObject>)typeof(PotReplayPlayer).GetField("objects",Private).GetValue(player);
        var camera=Camera.main;float originalAspect=camera.aspect;
        var source=PotReplayState.At(data,landed.t,out _);
        int first=landed.tray[0],board=source.Values.First(p=>p.visible&&p.zone==0).id;
        float originalStep=Vector3.Distance(source[first].p,source[landed.tray[1]].p);
        var tray=Match3DTray.Instance;
        void Verify(string label){
            float step=Vector3.Distance(tray.SlotPosition(1),tray.SlotPosition(0));
            float error=0;
            for(int i=0;i<landed.tray.Length;i++){
                var item=objects[landed.tray[i]].transform;
                error=Mathf.Max(error,Vector3.Distance(item.position,tray.SlotPosition(i))/step);
            }
            Check(error<.005f,label+" max tray error (cells) "+error);
            Check(Mathf.Abs(objects[first].transform.localScale.x/source[first].s.x-step/originalStep)<.003f,label+" scale follows slot spacing");
            Check(objects[board].transform.position==source[board].p,label+" board pose unchanged");
        }
        try{
            camera.aspect=9f/16;player.Seek(landed.t);Verify("desktop portrait");
            Capture(player,landed.t,"pot-replay-tray",720,1280);
            float maxError=0;
            for(int n=0;n<rows.Count;n+=Mathf.Max(1,rows.Count/20)){
                var row=rows[n];player.Seek(row.t);
                float step=Vector3.Distance(tray.SlotPosition(1),tray.SlotPosition(0));
                for(int i=0;i<row.tray.Length;i++)
                    maxError=Mathf.Max(maxError,Vector3.Distance(objects[row.tray[i]].transform.position,tray.SlotPosition(i))/step);
            }
            Check(maxError<.005f,"sampled rows throughout replay, max error (cells) "+maxError);
            player.Seek(landed.t);
            foreach(float aspect in new[]{720f/1565,3f/4,16f/9}){
                camera.aspect=aspect;yield return null;yield return null;
                Verify("paused resize "+aspect);
            }
            if(merge!=null){
                player.Seek(merge.t);
                var local=camera.transform.InverseTransformPoint(objects[mergingId].transform.position);
                Check(Mathf.Abs(local.y-camera.transform.InverseTransformPoint(tray.SlotPosition(3)).y)<.01f,"visible merge remains on tray after logical removal");
            }
            if(flight!=null){
                player.Seek(flight.t);
                var item=objects[flight.tray[0]].transform;
                Check(Vector3.Distance(item.position,tray.SlotPosition(0))>.1f,"in-flight pickup is not snapped to its logical cell");
            }
            player.Seek(landed.t);Verify("seek after resize");
        }finally{camera.aspect=originalAspect;player.Seek(0);}
    }
    static IEnumerator ControlsChecks(PotReplayPlayer player,Match3DGameplayHUD hud,PotReplayData data,RectTransform hand){
        var view=hud.GetComponent<Match3DUIView>();var slider=hud.header.GetComponentInChildren<PotReplayProgress>();
        var speed=hud.header.Find("Pot replay speed");var minus=speed.Find("Zoom out").GetComponent<Button>();var plus=speed.Find("Zoom in").GetComponent<Button>();
        Check(slider&&slider.fillRect&&slider.handleRect&&view.Get<Button>("Pause").IsInteractable(),"original pause, speed controls and artist progress bar are available");
        Check(GameObject.Find("Pot replay overlay")==null&&!hud.GetComponentsInChildren<Text>().Any(t=>t.text=="退出回放"||t.text=="暂停 / 继续"),"standalone replay buttons and pale panel removed");
        var centre=speed.Find("Reset camera").GetComponent<Button>();
        bool Bright()=>new[]{minus,centre,plus}.All(b=>b.image.canvasRenderer.GetColor()==Color.white);
        void CheckTip(Button button,string expected){
            float before=player.Speed;
            button.onClick.Invoke();
            var tip=(Match3DTips)typeof(Match3DFlow).GetField("tips",Private).GetValue(Match3DFlow.Instance);
            Check(tip&&tip.gameObject.activeInHierarchy&&tip.GetComponent<Match3DUIView>().Get<Text>("Message").text==expected&&player.Speed==before,expected);
            if(button!=centre)Capture(player,player.CurrentTime,button==minus?"pot-replay-min-speed":"pot-replay-max-speed",720,1565);
            tip.Hide();
        }
        player.SetSpeed(.5f);yield return null;
        Check(minus.IsInteractable()&&centre.IsInteractable()&&plus.IsInteractable()&&Bright(),"all replay controls stay bright at minimum speed");
        CheckTip(minus,"已是最低倍速");
        CheckTip(centre,"点击两侧的加减号调整倍速");
        plus.onClick.Invoke();Check(Mathf.Abs(player.Speed-1)<.001f,"plus adds half speed");
        minus.onClick.Invoke();Check(Mathf.Abs(player.Speed-.5f)<.001f,"minus subtracts half speed");
        player.SetSpeed(3);yield return null;
        Check(minus.IsInteractable()&&centre.IsInteractable()&&plus.IsInteractable()&&Bright(),"all replay controls stay bright at maximum speed");
        CheckTip(plus,"已是最高倍速");
        player.SetSpeed(1);player.Seek(data.duration*.25f);player.Pause();yield return null;
        Check(player.IsPlaying,"replay runs before opening settings");
        view.Get<Button>("Pause").onClick.Invoke();yield return null;
        float stopped=player.CurrentTime;Vector3 handPosition=hand.position;yield return null;yield return null;
        Check(player.SettingsOpen&&!player.IsPlaying&&player.CurrentTime==stopped&&hand.position==handPosition,"original pause button opens settings and freezes replay and gesture");
        player.SetSpeed(3);slider.onValueChanged.Invoke(.9f);yield return null;
        Check(player.Speed==1&&player.CurrentTime==stopped&&!slider.IsInteractable()&&!plus.IsInteractable()&&!minus.IsInteractable()&&!centre.IsInteractable()&&Bright(),"settings blocks changes without dimming speed controls");
        Object.FindObjectOfType<Match3DSettingsSkin>().GetComponent<Match3DUIView>().Get<Button>("Close").onClick.Invoke();yield return null;
        Check(!player.SettingsOpen&&player.IsPlaying&&player.CurrentTime>stopped&&Time.timeScale==0&&Match3DFlow.Instance.BlocksGameplay,"closing settings resumes only replay while live simulation stays locked");
        Canvas.ForceUpdateCanvases();var rect=(RectTransform)slider.transform;
        var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(new Vector3(-120,-40,0)))};
        slider.OnPointerDown(pointer);float dragTime=player.CurrentTime;yield return null;yield return null;
        Check(!player.IsPlaying&&player.CurrentTime==dragTime,"pressing progress pauses playback during scrub");
        slider.value=.4f;slider.OnPointerUp(pointer);yield return null;
        Check(player.IsPlaying&&player.CurrentTime>=data.duration*.4f,"releasing progress resumes from selected position");
        player.Seek(data.duration);yield return null;
        Check(!player.IsPlaying&&player.CurrentTime==data.duration,"replay ends on final frame without restarting");
        slider.OnPointerDown(pointer);slider.value=.2f;slider.OnPointerUp(pointer);yield return null;
        Check(player.IsPlaying&&player.CurrentTime<data.duration*.3f,"scrubbing backward from the end resumes playback");
        player.Pause();
        var sample=data.frames.First(f=>f.remaining>0);player.Seek(sample.t);
        int seconds=Mathf.CeilToInt(sample.remaining);
        Check(view.Get<Text>("Timer").text==$"{seconds/60:00}:{seconds%60:00}","game timer displays recorded remaining time");
        var added=data.frames.Zip(data.frames.Skip(1),(a,b)=>new{a,b}).FirstOrDefault(x=>x.b.remaining>x.a.remaining+.5f);
        if(added!=null){player.Seek(added.b.t);seconds=Mathf.CeilToInt(added.b.remaining);Check(view.Get<Text>("Timer").text==$"{seconds/60:00}:{seconds%60:00}","recorded add-time updates game timer");}
        // Exercise an add-time jump even when this uploaded fixture did not use that tool.
        int jumpIndex=data.frames.Count/2;var jump=data.frames[jumpIndex];float savedRemaining=jump.remaining;
        jump.remaining=data.frames[jumpIndex-1].remaining+60;player.Seek(jump.t);seconds=Mathf.CeilToInt(jump.remaining);
        Check(view.Get<Text>("Timer").text==$"{seconds/60:00}:{seconds%60:00}","remaining timer follows recorded add-time jumps rather than duration minus elapsed");
        jump.remaining=savedRemaining;player.Seek(data.frames[jumpIndex-1].t);seconds=Mathf.CeilToInt(data.frames[jumpIndex-1].remaining);
        Check(view.Get<Text>("Timer").text==$"{seconds/60:00}:{seconds%60:00}","backward seek restores the earlier remaining time");
        Canvas.ForceUpdateCanvases();slider.value=.5f;
        Check(Mathf.Abs(slider.fillRect.rect.width-630)<.1f&&Mathf.Abs(slider.handleRect.anchoredPosition.x)<.1f&&Mathf.Abs(slider.handleRect.rect.height-81)<.1f,"progress fill and thumb use correct track geometry");
        Capture(player,data.duration*.4f,"pot-replay-controls",720,1565);
    }
    static void CheckToolBadges(PotReplayPlayer player,Match3DGameplayHUD hud,PotReplayData data){
        var uses=data.events.Where(e=>e.type=="tool"&&e.value>=0&&e.value<BoardTools.ToolCount&&e.t>0&&e.t<=data.duration).OrderBy(e=>e.t).ToArray();
        var grey=(Sprite)typeof(Match3DGameplayHUD).GetField("usedBackground",Private).GetValue(hud);
        Check(grey,"replay has a grey spent background");
        void At(float time,string label){
            player.Seek(time);
            for(int i=0;i<BoardTools.ToolCount;i++){
                int count=uses.Count(e=>e.value==i&&e.t>time);
                var text=hud.quantities[i];var badge=text.transform.parent.GetComponent<Image>();
                var button=hud.ReplayToolTarget(i).GetComponent<Image>();
                bool correct=count==0?!badge.gameObject.activeSelf&&button.sprite==grey:
                    text.isActiveAndEnabled&&text.text==count.ToString()&&badge.sprite.name!="image_add_circle"&&button.sprite!=grey;
                Check(correct,label+" tool "+i+" remaining "+count);
            }
        }
        At(0,"start");
        if(uses.Length>0){
            At(uses[0].t,"first use");
            At(uses[0].t,"same time");
            At(uses.Last().t,"last use");
            At(uses.Last().t*.99999f,"rewind before last use");
        }
        At(data.duration,"end");
        At(0,"restart");
    }
    static void TimelineChecks(RectTransform parent){
        var pos=Camera.main.ViewportToWorldPoint(new Vector3(.4f,.6f,8));var data=new PotReplayData{duration=10,opening=new Match3DDailyStage{items=new[]{new Match3DDailyItem{id=1,position=pos}}}};
        var p=new PotReplayPresentation{columns=new[]{new PotReplayProbeColumn{ids=new[]{1}},new PotReplayProbeColumn(),new PotReplayProbeColumn(),new PotReplayProbeColumn()}};
        data.frames.Add(new PotReplayFrame{t=0,presentation=p,items=new List<PotReplayPose>{new PotReplayPose{id=1,p=pos}}});
        data.frames.Add(new PotReplayFrame{t=.5f,presentation=p});
        data.events=new List<PotReplayEvent>{new PotReplayEvent{t=1,type="pick",id=1},new PotReplayEvent{t=2,type="pick",id=1,value=1},new PotReplayEvent{t=3,type="probe_preview",id=1,value=1},new PotReplayEvent{t=4,type="probe_preview",id=1,value=0},new PotReplayEvent{t=5,type="probe_preview",id=1,value=1},new PotReplayEvent{t=5.1f,type="probe_preview",id=1,value=0},new PotReplayEvent{t=5.1f,type="pick",id=1,value=2},new PotReplayEvent{t=5.1f,type="probe_use",id=1,value=0}};
        var timeline=new PotReplayGestures(data,parent);
        Check(timeline.cues.Count==3&&timeline.cues[0].position==pos,"delta frames retain pre-pick positions and synthetic pickups are filtered");
        Check(timeline.cues[1].preview&&!timeline.cues[2].preview,"cancelled preview stays a preview; successful probe use merges into one hand action");
        Check(Mathf.Abs(PotReplayGestures.Scale(timeline.cues[1],3.8f)-.92f)<.001f,"long preview holds press scale until recorded preview end");
        Check(timeline.CueAt(2.5f)==0&&timeline.CueAt(10)==2,"idle gaps and replay end retain the last operation");
        var hand=(RectTransform)typeof(PotReplayGestures).GetField("hand",Private).GetValue(timeline);
        timeline.Apply(1.2f);Vector2 held=hand.anchoredPosition;timeline.Apply(2.5f);
        Check(hand.gameObject.activeSelf&&hand.anchoredPosition==held,"hand remains visible at the previous click while waiting");
        timeline.Apply(3);Vector2 target=hand.anchoredPosition;timeline.Apply(2.93f);Vector2 mid=hand.anchoredPosition;
        Check(hand.gameObject.activeSelf&&Vector2.Distance(mid,held)>.01f&&Vector2.Distance(mid,target)>.01f&&Vector2.Distance(mid,target)<Vector2.Distance(held,target),"hand moves continuously between operation targets");
        timeline.Apply(10);Vector2 end=hand.anchoredPosition;timeline.Apply(2.5f);timeline.Apply(10);
        Check(hand.gameObject.activeSelf&&hand.anchoredPosition==end,"seeking reconstructs the retained cursor position");
        Check(Mathf.Abs(PotReplayGestures.CircleScale(0)-1)<.001f&&Mathf.Abs(PotReplayGestures.CircleScale(2f/3)-1.05f)<.001f&&Mathf.Abs(PotReplayGestures.CircleScale(4f/3)-1.1f)<.001f&&Mathf.Abs(PotReplayGestures.CircleScale(8f/3)-1)<.001f,"circle pulse matches source animation timing and keyframes");
        timeline.Dispose();
    }
    static void Capture(PotReplayPlayer player,float time,string name,int width,int height){
        var camera=Camera.main;var previous=camera.targetTexture;float aspect=camera.aspect;
        var overlays=Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var oldCameras=overlays.Select(c=>c.worldCamera).ToArray();var distances=overlays.Select(c=>c.planeDistance).ToArray();
        var rt=new RenderTexture(width,height,24);rt.Create();var active=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
        try{
            camera.targetTexture=rt;camera.aspect=width/(float)height;
            foreach(var c in overlays){c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=camera;c.planeDistance=.5f;}
            Canvas.ForceUpdateCanvases();player.Seek(time);Match3DTray.Instance.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();player.Seek(time);
            Object.FindObjectOfType<Match3DGameplayHUD>().SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();
            camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
        }finally{for(int i=0;i<overlays.Length;i++){overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;overlays[i].worldCamera=oldCameras[i];overlays[i].planeDistance=distances[i];}camera.targetTexture=previous;camera.aspect=aspect;RenderTexture.active=active;Object.DestroyImmediate(texture);rt.Release();Object.DestroyImmediate(rt);}
    }
}
