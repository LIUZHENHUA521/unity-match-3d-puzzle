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
public static class PotReplayAudioValidation {
    const string Key="pot.replay.audio.validation",Output="work/pot-replay-audio";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static PotReplayAudioValidation(){EditorApplication.playModeStateChanged+=state=>{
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
        var data=JsonUtility.FromJson<PotReplayData>(PotReplayTransfer.Unpack(File.ReadAllBytes(Output+"/fixture.json.gz")));
        var player=new GameObject("Pot replay player").AddComponent<PotReplayPlayer>();player.Load(data);
        float deadline=Time.realtimeSinceStartup+90;
        while(!(bool)typeof(PotReplayPlayer).GetField("ready",Private).GetValue(player)&&Time.realtimeSinceStartup<deadline)yield return null;
        Check((bool)typeof(PotReplayPlayer).GetField("ready",Private).GetValue(player),"actual uploaded v2 replay loads");player.Pause();yield return null;
        yield return BubbleChecks(player,data);
        yield return AudioChecks(player,data);
        var hud=Object.FindObjectOfType<Match3DGameplayHUD>();
        Check(hud&&hud.footer.gameObject.activeInHierarchy&&hud.header.gameObject.activeSelf,"replay header and footer both visible");
        Check(!hud.footer.GetComponent<CanvasGroup>().blocksRaycasts&&!hud.footer.GetComponent<CanvasGroup>().interactable,"replay footer cannot trigger live actions");
        for(int i=0;i<BoardTools.ToolCount;i++){
            int count=data.events.Count(e=>e.type=="tool"&&e.value==i&&e.t>player.CurrentTime&&e.t<=data.duration);
            var text=hud.quantities[i];
            Check(count==0?!text.transform.parent.gameObject.activeSelf:text.isActiveAndEnabled&&text.text==count.ToString(),"replay badge follows recorded uses for tool "+i);
        }
        Check(Enumerable.Range(0,4).All(i=>hud.ReplayToolTarget(i).gameObject.activeInHierarchy),"all four tool icons stay visible");
        var tray=(RectTransform)typeof(Match3DTray).GetField("tray",Private).GetValue(Match3DTray.Instance);
        Check(tray.gameObject.activeInHierarchy,"seven-slot tray background visible in replay");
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
        Check(!Object.FindObjectOfType<PotBubbleEffect>(),"exit removes bubble overlay");
        yield return SparseBubbleChecks(player,data);
    }
    static IEnumerator SparseBubbleChecks(PotReplayPlayer player,PotReplayData data){
        // Simulate the earlier 10 Hz recorder missing every zero-scale frame.
        // Keep all the other original deltas, including rapid consecutive matches.
        data.version="pot-replay-v1";data.resourceVersion="pot-replay-resources-1";
        foreach(var frame in data.frames){
            frame.presentation=null;
            // A checkpoint without one pose must become a delta so its previous pose survives.
            if(frame.items.RemoveAll(p=>p.zone==3&&p.visible&&p.s.sqrMagnitude<.000001f)>0)
                frame.full=false;
        }
        player.Load(data);
        float deadline=Time.realtimeSinceStartup+60;
        while(!player.ControlsEnabled&&Time.realtimeSinceStartup<deadline)yield return null;
        Check(player.ControlsEnabled,"v1 without presentation snapshots loads");
        player.Pause();
        var fx=Object.FindObjectOfType<PotBubbleEffect>();
        var hits=data.events.Where(e=>e.type=="match").Select(e=>e.t).ToArray();
        foreach(float t in hits){
            player.Seek(t);
            if(fx.PoppedCount!=hits.Count(h=>h<=t&&t-h<=.49f))
                throw new Exception("sparse recording lost a burst at "+t);
        }
        Check(true,"sparse v1 reconstructs "+hits.Length+" hits using disappearance poses");
        player.Seek(player.Duration-.04f);player.Pause();
        yield return new WaitForSecondsRealtime(.8f);
        Check(fx.ActiveCount==0,"last burst expires after playback finishes");
        player.Exit();
    }
    static IEnumerator BubbleChecks(PotReplayPlayer player,PotReplayData data){
        var fx=Object.FindObjectOfType<PotBubbleEffect>();
        var hits=data.events.Where(e=>e.type=="match").Select(e=>e.t).ToArray();
        Check(fx && hits.Length>0,"recorded matches and bubble layer available");
        foreach(float hit in hits){
            player.Seek(hit);
            if(fx.PoppedCount!=hits.Count(t=>t<=hit&&hit-t<=.49f))
                throw new Exception("missing or duplicate burst at "+hit);
        }
        Check(true,"exact pop counts at all "+hits.Length+" historical match times");
        float first=hits[0];
        player.Seek(first-.1f);
        Check(fx.ActiveCount==1&&fx.PoppedCount==0,"old recording forms film before the first match");
        Capture(player,first-.1f,"pot-replay-film",720,1565);
        Capture(player,first+.08f,"pot-replay-burst",720,1565);
        // Restore the editor viewport after the portrait render targets.
        yield return null;
        Canvas.ForceUpdateCanvases();
        Vector3[] Read(){
            Canvas.ForceUpdateCanvases();
            return fx.canvasRenderer.GetMesh().vertices;
        }
        player.Seek(first+.08f);
        var burst=Read();
        yield return null;yield return null;
        Check(burst.Length>20&&burst.SequenceEqual(Read()),"paused burst mesh stays still");
        player.SetSpeed(3);player.BeginScrub();player.Seek(0);
        Check(fx.ActiveCount==0,"scrubbing outside the interval clears bubbles");
        player.Seek(first+.08f);player.EndScrub();
        var rewound=Read();
        Check(burst.SequenceEqual(rewound),"rewind at 3x reconstructs the same burst");
        player.SetSpeed(.5f);player.Seek(first-.1f);
        Check(fx.ActiveCount==1&&fx.PoppedCount==0,"reverse seek restores film at half speed");
        player.SetSpeed(1);player.Seek(0);
    }
    static IEnumerator AudioChecks(PotReplayPlayer player,PotReplayData data){
        int setting=PlayerPrefs.GetInt("goose.effects",1);PlayerPrefs.SetInt("goose.effects",1);
        var actual=(PotReplayAudio)typeof(PotReplayPlayer).GetField("audio",Private).GetValue(player);
        var first=data.events.First(e=>e.type=="pick"&&e.value==0);int before=actual.PlayedCount;
        player.Seek(first.t-.03f);Check(actual.PlayedCount==before,"seeking is silent");player.Pause();
        float deadline=Time.realtimeSinceStartup+3;
        while(player.CurrentTime<first.t+.04f&&Time.realtimeSinceStartup<deadline)yield return null;
        player.Pause();
        Check(actual.PlayedCount>before&&actual.LastClip.name=="DM-CGS-32"&&Time.timeScale==0,"real uploaded recording plays selection audio with live simulation frozen");
        var objects=(Dictionary<int,GameObject>)typeof(PotReplayPlayer).GetField("objects",Private).GetValue(player);
        var pair=objects.First(p=>p.Value&&GameAudioCatalog.TryBoundProfile(p.Value,out var profile)&&profile.select>0&&profile.usePitch);
        var sample=new PotReplayData{duration=8,status="win",events=new List<PotReplayEvent>{
            new PotReplayEvent{t=1,type="pick",id=pair.Key},new PotReplayEvent{t=1.01f,type="pick",id=pair.Key},
            new PotReplayEvent{t=2,type="pick",id=pair.Key},new PotReplayEvent{t=3,type="pick",id=pair.Key},
            new PotReplayEvent{t=3.1f,type="match"},new PotReplayEvent{t=4,type="pick",id=pair.Key,value=1},
            new PotReplayEvent{t=5,type="pick",id=pair.Key,value=2},new PotReplayEvent{t=6,type="tool"}}};
        using(var audio=new PotReplayAudio(sample,objects)){
            var root=(GameObject)typeof(PotReplayAudio).GetField("root",Private).GetValue(audio);
            audio.Apply(1.001f,true,1);Check(audio.PlayedCount==1&&audio.LastPitch==1,"first selection sound uses normal pitch");
            audio.Apply(1.02f,true,1);Check(audio.PlayedCount==1,"50 ms same-sound gate uses recording time");
            audio.Apply(2.001f,true,1);Check(audio.PlayedCount==2&&Mathf.Abs(audio.LastPitch-1.15f)<.001f,"same item second pick preserves pitch sequence despite frozen Time.time");
            audio.Apply(3.001f,true,2);Check(audio.PlayedCount==3&&Mathf.Abs(audio.LastPitch-2.6f)<.001f,"playback speed scales the original third-pick pitch");
            audio.Apply(3.101f,true,1);Check(audio.PlayedCount==4&&audio.LastClip.name=="unfa_cartoon_pop","recorded match triggers current combine clip");
            audio.Seek(3.9f);audio.Apply(4.01f,true,1);Check(audio.PlayedCount==4,"magnet pickups remain silent as in live gameplay");
            audio.Seek(4.9f);audio.Apply(5.001f,true,1);Check(audio.PlayedCount==5,"probe pickup retains its selection sound");
            audio.Apply(5.02f,false,1);Check(root.GetComponents<AudioSource>().All(x=>!x.isPlaying),"pause stops replay voices immediately");
            yield return new WaitForSecondsRealtime(.08f);audio.Apply(5.03f,true,1);
            Check(audio.PlayedCount==5&&root.GetComponents<AudioSource>().Any(x=>x.isPlaying),"resume continues paused voice without retriggering the event");
            audio.Seek(.9f);audio.Apply(1.001f,true,1);Check(audio.PlayedCount==6&&audio.LastPitch==1,"rewinding reconstructs original pitch sequence");
            audio.Seek(4.9f);PlayerPrefs.SetInt("goose.effects",0);audio.Apply(5.001f,true,1);PlayerPrefs.SetInt("goose.effects",1);audio.Apply(5.02f,true,1);
            Check(audio.PlayedCount==6,"muting suppresses audio and unmuting does not backfill muted events");
            audio.Seek(0);audio.Apply(5.8f,true,1);Check(audio.PlayedCount==6,"large time advance does not burst-play expired sounds");
            var click=Match3DFlow.Instance.library.clickSound;audio.Apply(6.001f,true,1);
            Check(click&&audio.PlayedCount==7&&audio.LastClip==click,"recorded tool use plays the configured button sound");
            audio.Seek(7);Check(root.GetComponents<AudioSource>().All(x=>!x.isPlaying),"scrubbing clears active sound tails");
        }
        PlayerPrefs.SetInt("goose.effects",setting);
    }
    static IEnumerator ControlsChecks(PotReplayPlayer player,Match3DGameplayHUD hud,PotReplayData data,RectTransform hand){
        var view=hud.GetComponent<Match3DUIView>();var slider=hud.header.GetComponentInChildren<PotReplayProgress>();
        var speed=hud.header.Find("Pot replay speed");var minus=speed.Find("Zoom out").GetComponent<Button>();var plus=speed.Find("Zoom in").GetComponent<Button>();
        Check(slider&&slider.fillRect&&slider.handleRect&&view.Get<Button>("Pause").IsInteractable(),"original pause, speed controls and artist progress bar are available");
        Check(GameObject.Find("Pot replay overlay")==null&&!hud.GetComponentsInChildren<Text>().Any(t=>t.text=="退出回放"||t.text=="暂停 / 继续"),"standalone replay buttons and pale panel removed");
        var centre=speed.Find("Reset camera").GetComponent<Button>();
        var effects=(AudioSource)typeof(Match3DFlow).GetField("effects",Private).GetValue(Match3DFlow.Instance);
        void Press(Button button,float expected,bool audible){
            effects.Stop();
            Check(button.IsInteractable(),button.name+" accepts replay taps");
            button.onClick.Invoke();
            Check(player.Speed==expected&&effects.isPlaying==audible,button.name+" speed "+expected+" audible "+audible);
        }
        player.SetSpeed(.5f);yield return null;
        bool hadEffects=PlayerPrefs.HasKey("goose.effects");
        int oldEffects=PlayerPrefs.GetInt("goose.effects",1);
        try{
            PlayerPrefs.SetInt("goose.effects",1);
            Press(minus,.5f,false);Press(centre,.5f,false);
            Press(plus,1,true);Press(minus,.5f,true);
            player.SetSpeed(3);yield return null;
            Press(plus,3,false);
            PlayerPrefs.SetInt("goose.effects",0);
            Press(minus,2.5f,false);Press(plus,3,false);
        }finally{
            if(hadEffects)PlayerPrefs.SetInt("goose.effects",oldEffects);else PlayerPrefs.DeleteKey("goose.effects");
        }
        player.SetSpeed(1);player.Seek(data.duration*.25f);player.Pause();yield return null;
        Check(player.IsPlaying,"replay runs before opening settings");
        view.Get<Button>("Pause").onClick.Invoke();yield return null;
        float stopped=player.CurrentTime;Vector3 handPosition=hand.position;yield return null;yield return null;
        Check(player.SettingsOpen&&!player.IsPlaying&&player.CurrentTime==stopped&&hand.position==handPosition,"original pause button opens settings and freezes replay and gesture");
        player.SetSpeed(3);slider.onValueChanged.Invoke(.9f);yield return null;
        Check(player.Speed==1&&player.CurrentTime==stopped&&!slider.IsInteractable()&&!plus.IsInteractable()&&!minus.IsInteractable(),"settings blocks speed and progress changes");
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
            camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
        }finally{for(int i=0;i<overlays.Length;i++){overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;overlays[i].worldCamera=oldCameras[i];overlays[i].planeDistance=distances[i];}camera.targetTexture=previous;camera.aspect=aspect;RenderTexture.active=active;Object.DestroyImmediate(texture);rt.Release();Object.DestroyImmediate(rt);}
    }
}
