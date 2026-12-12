using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(15000)]
public sealed class PotReplayPlayer : MonoBehaviour {
    public static PotReplayPlayer Instance {get;private set;}
    public static bool Active=>Instance&&Instance.data!=null;
    PotReplayData data;float time,speed=1;bool playing,ready;bool seeking,settingsOpen,scrubbing,resumeAfterScrub;float presentationTime=float.NaN;int currentFrame=-1;
    Dictionary<int,PotReplayPose> state;readonly Dictionary<int,GameObject> objects=new Dictionary<int,GameObject>();
    readonly Dictionary<int,Renderer[]> renderers=new Dictionary<int,Renderer[]>();
    Dictionary<int,PotReplayPose> next;
    readonly List<Behaviour> disabled=new List<Behaviour>();PotReplayProgress slider;
    PotReplayGestures gestures;
    PotReplayBubbles bubbles;
    float bubbleTime=float.NaN;
    Vector2 recordedTray;
    Vector3 lastViewport;
    PotReplayEvent[] toolEvents;
    readonly int[] remainingTools=new int[BoardTools.ToolCount];
    int nextTool;
    PotReplayAudio audio;float audioTail;
    string fragmentToken, fragmentOwner;
    int fragmentSession;
    float watchedThrough;
    bool fragmentSubmitted;
    public float Duration=>data?.duration??0;
    public float CurrentTime=>time;
    public float Speed=>speed;
    public bool SettingsOpen=>settingsOpen;
    public bool ControlsEnabled=>ready&&!settingsOpen;
    public bool IsPlaying=>ready&&playing&&!settingsOpen&&!scrubbing;
    public void Load(PotReplayData value){
        if(Active)throw new InvalidOperationException("请先关闭当前回放");
        if(value==null||!value.Supported||value.frames==null||value.frames.Count==0||value.level==null||!Match3DModelThemes.TryGet(value.level.modelThemeId,Match3DFlow.Instance.SourceEnvironmentForTheme(0),out var profile)||value.opening==null||!value.opening.IsValid(value.stage==1?15:value.level.initialCount,profile.prefabs.Length))throw new InvalidOperationException("录像版本或资源不兼容，请更新游戏");
        Instance=this;data=value;fragmentSession++;fragmentToken=fragmentOwner=null;watchedThrough=0;fragmentSubmitted=false;time=audioTail=0;speed=1;ready=playing=settingsOpen=scrubbing=false;StartCoroutine(Prepare());
    }
    IEnumerator Prepare(){
        Exception failure=null;yield return Match3DStartupRunner.Run(PrepareCore(),e=>failure=e);
        if(failure!=null){Debug.LogWarning("Pot replay load: "+failure.Message);Exit(false);Match3DFlow.Instance.Notice("回放加载失败："+failure.Message);
#if DAILY_WEB_PREVIEW
            if(DailyWebPreview.Instance)DailyWebPreview.Instance.PotReplayError(failure.Message);
#endif
        }
    }
    IEnumerator PrepareCore(){
        var flow=Match3DFlow.Instance;flow.BeginPotReplay(data.level,data.stage,data.opening);
        toolEvents=data.events.Where(e=>e.type=="tool"&&e.value>=0&&e.value<BoardTools.ToolCount&&e.t>=0&&e.t<=Duration).OrderBy(e=>e.t).ToArray();
        Array.Clear(remainingTools,0,remainingTools.Length);
        nextTool=0;
        foreach(var use in toolEvents)remainingTools[use.value]++;
        ApplyTools(0,true);
        float deadline=Time.realtimeSinceStartup+90;
        while(flow.CreationInProgress){if(Time.realtimeSinceStartup>deadline){Exit();flow.Notice("回放加载超时");yield break;}yield return null;}
        flow.LockPotReplay();
        Disable(InputController.Instance);Disable(LayeredItemPile.Instance);Disable(ItemPhysicsController.Instance);Disable(GameManager.Instance);
        foreach(var obj in LevelGenerator.Instance.objectsOnScene){
            if(!obj)continue;int id=obj.GetComponent<Match3DTile>().id;objects.Add(id,obj);renderers.Add(id,obj.GetComponentsInChildren<Renderer>(true));
            foreach(var body in obj.GetComponentsInChildren<Rigidbody>()){body.isKinematic=true;body.detectCollisions=false;}
            foreach(var behaviour in obj.GetComponentsInChildren<MonoBehaviour>())Disable(behaviour);
            foreach(var animator in obj.GetComponentsInChildren<Animator>())Disable(animator);
        }
        recordedTray=PotReplayTray.Measure(data);
        bubbles=new PotReplayBubbles(data,recordedTray);
        audio=new PotReplayAudio(data,objects);
        Time.timeScale=0;ready=true;playing=true;Controls();Apply(0);flow.CompletePotReplayLoading();
#if DAILY_WEB_PREVIEW
        if(DailyWebPreview.Instance)DailyWebPreview.Instance.PotReplayReady();
#endif
    }
    void Disable(Behaviour b){if(b&&b.enabled){b.enabled=false;disabled.Add(b);}}
    void LateUpdate(){
        if(!ready)return;
        if(IsPlaying){
            float before=time;
            time=Mathf.Min(Duration,time+Time.unscaledDeltaTime*speed);
            if(before <= watchedThrough)watchedThrough=Mathf.Max(watchedThrough,time);
            SubmitFragmentWatchIfComplete();
        }else if(time>=Duration&&!settingsOpen&&!scrubbing)audioTail+=Time.unscaledDeltaTime*speed;
        if(time>=Duration&&playing){playing=false;presentationTime=float.NaN;}
        Apply(time);
    }

    internal void BeginFragmentWatch(string replayId) {
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        if(data?.status!="win" || string.IsNullOrEmpty(replayId))return;
        var rewards=Match3DRewards.Instance;
        var account=Match3DInvitations.Instance;
        if(!rewards||!account||!account.Ready)return;
        int session=fragmentSession;
        string owner=account.State.inviteCode;
        rewards.StartCoroutine(StartFragmentWatch(rewards,owner,replayId,session));
#endif
    }

    IEnumerator StartFragmentWatch(Match3DRewards rewards,string owner,string replayId,int session){
        string json=JsonUtility.ToJson(new WatchInput{id=replayId,requestId=Guid.NewGuid().ToString("N")});
        for(int attempt=0;attempt<3;attempt++){
            if(!CurrentFragmentWatch(owner,session))yield break;
            Match3DRewards.Reply reply=null;
            yield return rewards.Request("pot-fragments/watch-start",json,result=>reply=result);
            if(!CurrentFragmentWatch(owner,session))yield break;
            if(reply?.ok==true){
                fragmentToken=reply.watchToken;
                fragmentOwner=owner;
                SubmitFragmentWatchIfComplete();
                yield break;
            }
            if(attempt<2)yield return new WaitForSecondsRealtime(2<<attempt);
        }
    }

    bool CurrentFragmentWatch(string owner,int session){
        var account=Match3DInvitations.Instance;
        return this&&data!=null&&fragmentSession==session&&account&&account.Ready&&account.State.inviteCode==owner;
    }

    void SubmitFragmentWatchIfComplete() {
        if(fragmentSubmitted || string.IsNullOrEmpty(fragmentToken) || Duration <= 0 || watchedThrough < Duration)return;
        var rewards=Match3DRewards.Instance;
        if(!rewards)return;
        fragmentSubmitted=true;
        rewards.StartCoroutine(FinishFragmentWatch(rewards,fragmentOwner,fragmentToken));
    }

    static IEnumerator FinishFragmentWatch(Match3DRewards rewards,string owner,string token) {
        string json=JsonUtility.ToJson(new WatchInput{watchToken=token});
        for(int attempt=0;attempt<3;attempt++){
            var account=Match3DInvitations.Instance;
            if(!account||!account.Ready||account.State.inviteCode!=owner)yield break;
            Match3DRewards.Reply result=null;
            yield return rewards.Request("pot-fragments/watch-finish",json,reply=>result=reply);
            if(result?.ok==true){
                if(Match3DFlow.Instance&&account.Ready&&account.State.inviteCode==owner&&result.watchReward>0)
                    Match3DFlow.Instance.Notice("完整观看回放 · 碎片 +1");
                yield break;
            }
            if(attempt<2)yield return new WaitForSecondsRealtime(2<<attempt);
        }
    }

    [Serializable] sealed class WatchInput { public string id,watchToken,requestId; }
    public void Seek(float value){seeking=true;presentationTime=float.NaN;time=Mathf.Clamp(value,0,Duration);audioTail=0;audio?.Seek(time);currentFrame=-1;if(ready)Apply(time);seeking=false;}
    public void SetSpeed(float value){if(ControlsEnabled)speed=Mathf.Clamp(value,.5f,3);}
    public void SetSettingsOpen(bool value){
        if(!ready)return;
        if(value&&scrubbing)EndScrub();
        settingsOpen=value;presentationTime=float.NaN;
        if(slider)slider.interactable=!value;
        Apply(time);
    }
    public void BeginScrub(){
        if(!ControlsEnabled||scrubbing)return;
        resumeAfterScrub=playing||time>=Duration;scrubbing=true;presentationTime=float.NaN;Apply(time);
    }
    public void EndScrub(){
        if(!scrubbing)return;
        scrubbing=false;playing=resumeAfterScrub&&time<Duration;presentationTime=float.NaN;
        if(ready)Apply(time);
    }
    public void Pause(){if(!ControlsEnabled)return;playing=!playing;presentationTime=float.NaN;if(playing&&time>=Duration)Seek(0);if(ready)Apply(time);}
    void ApplyTools(float value,bool initial=false){
        // Only events strictly after the playhead remain, including after a backward seek.
        int previous=nextTool;
        while(nextTool<toolEvents.Length&&toolEvents[nextTool].t<=value){
            remainingTools[toolEvents[nextTool].value]--;
            nextTool++;
        }
        while(nextTool>0&&toolEvents[nextTool-1].t>value){
            nextTool--;
            remainingTools[toolEvents[nextTool].value]++;
        }
        if(initial||previous!=nextTool)Match3DFlow.Instance.UpdatePotReplayTools(remainingTools);
    }
    void Apply(float value){
        int frame=0;for(int i=1;i<data.frames.Count&&data.frames[i].t<=value;i++)frame=i;
        bool changed=frame!=currentFrame;
        if(changed){state=PotReplayState.At(data,value,out currentFrame);next=data.frames[Mathf.Min(frame+1,data.frames.Count-1)].items.ToDictionary(x=>x.id);}
        var a=data.frames[frame];var b=data.frames[Mathf.Min(frame+1,data.frames.Count-1)];float blend=b.t>a.t?Mathf.Clamp01((value-a.t)/(b.t-a.t)):0;
        var camera=Camera.main;
        camera.transform.SetPositionAndRotation(Vector3.Lerp(a.cameraPosition,b.cameraPosition,blend),Quaternion.Slerp(a.cameraRotation,b.cameraRotation,blend));
        camera.fieldOfView=Mathf.Lerp(a.fov,b.fov,blend);camera.orthographic=a.orthographic;
        camera.orthographicSize=Mathf.Max(.01f,Mathf.Lerp(a.cameraSize,b.cameraSize,blend));

        // A paused replay can resize without a new delta for any of the landed items.
        var viewport=new Vector3(camera.aspect,GameplayBoardLayout.RegionScale(camera),GameplayBoardLayout.SafeBottom);
        bool resized=viewport!=lastViewport;
        lastViewport=viewport;
        var tray=PotReplayTray.Project(recordedTray,camera);
        foreach(var pair in changed||resized?state:next){
            if(!objects.TryGetValue(pair.Key,out var obj)||!obj)continue;var p=state[pair.Key];
            bool interpolate=next.TryGetValue(pair.Key,out var q)&&q.visible&&p.visible&&p.zone==q.zone;
            var position=interpolate?Vector3.Lerp(p.p,q.p,blend):p.p;
            var scale=interpolate?Vector3.Lerp(p.s,q.s,blend):p.s;
            if(p.visible&&p.zone!=0)tray.Apply(ref position,ref scale,p.zone==2);
            obj.transform.SetPositionAndRotation(position,interpolate?Quaternion.Slerp(p.r,q.r,blend):p.r);
            obj.transform.localScale=scale;
            if(changed){var list=renderers[pair.Key];for(int i=0;i<list.Length;i++)if(list[i])list[i].enabled=p.visible&&(p.render==null||p.render.Length==0||i<p.render.Length&&p.render[i]);}
        }
        // V1 has no presentation snapshots. Like the final sound, the last
        // burst may finish after the recording stops on its winning frame.
        float visualTime=value+Mathf.Min(audioTail,PotBubbleEffect.BurstSeconds+.01f);
        if(changed||resized||bubbleTime!=visualTime){
            bubbles?.Apply(visualTime,camera,tray);
            bubbleTime=visualTime;
        }
        if(a.presentation!=null&&(presentationTime!=value||resized)){
            float offset=Mathf.Max(0,value-a.t);var probe=ComboProbeController.Instance;
            BoardToolVisual.ApplyReplay(a.presentation,offset);ItemHighlight.For(camera).ApplyReplay(a.presentation,objects,offset);
            if(probe)probe.ApplyReplay(a.presentation,objects,offset);
            PotProbeActivation.ApplyReplay(a.presentation.activations,objects,offset,IsPlaying&&!seeking,speed);
            if(probe&&probe.View&&a.presentation.probe&&b.presentation!=null&&b.presentation.probe&&a.presentation.combo==b.presentation.combo&&a.presentation.stars==b.presentation.stars){
                var chances=new float[13];for(int i=0;i<13;i++)chances[i]=Mathf.Lerp(a.presentation.chance[i],b.presentation.chance[i],blend);probe.View.Chances.ApplyReplay(chances,a.presentation.combo);
            }
            presentationTime=value;
        }
        GameManager.Instance.currentLevelTime=a.remaining;
        Match3DFlow.Instance.UpdatePotReplayTime(a.remaining);
        ApplyTools(value);
        if(slider)slider.SetValueWithoutNotify(Duration>0?value/Duration:0);
        gestures?.Apply(value);
        // The final frame stays still while the short completion sound finishes.
        audio?.Apply(value+audioTail,!seeking&&!settingsOpen&&!scrubbing&&(IsPlaying||value>=Duration),speed);
    }
    void Controls(){
        var flow=Match3DFlow.Instance;
        slider=PotReplayUI.Progress(flow.PotReplayHeader,new Vector2(0,-172));
        slider.Connect(this);slider.onValueChanged.AddListener(v=>{if(ControlsEnabled)Seek(v*Duration);});
        gestures=new PotReplayGestures(data,(RectTransform)flow.PotReplayHeader.parent.parent);
    }
    public void Exit(){Exit(true);}
    void Exit(bool notify){
        gestures?.Dispose();gestures=null;
        bubbles=null;bubbleTime=float.NaN;PotBubbleEffect.ClearAll();
        toolEvents=null;
        audio?.Dispose();audio=null;
        if(Camera.main)ItemHighlight.For(Camera.main).ClearAll();PotProbeActivation.Clear();BoardToolVisual.Reset();ComboProbeController.End();presentationTime=float.NaN;
        StopAllCoroutines();ready=playing=settingsOpen=scrubbing=false;foreach(var b in disabled)if(b)b.enabled=true;disabled.Clear();objects.Clear();renderers.Clear();state=null;next=null;data=null;currentFrame=-1;Time.timeScale=1;
        Match3DFlow.Instance.EndPotReplay();
#if DAILY_WEB_PREVIEW
        if(notify&&DailyWebPreview.Instance)DailyWebPreview.Instance.PotReplayClosed();
#endif
    }
    void OnDestroy(){if(Instance==this)Instance=null;}
}

// Replay files store world poses and the logical queue, but no screen dimensions.
// Express the original row in units of camera height so zoom and pan cancel out.
internal struct PotReplayTray {
    Vector3 center,shift,up,forward;
    float step,ratio;

    public static Vector2 Measure(PotReplayData data){
        var poses=new Dictionary<int,PotReplayPose>();
        Vector2 previous=default,fallback=default;
        foreach(var frame in data.frames){
            foreach(var pose in frame.items)poses[pose.id]=pose;
            if(!frame.orthographic||frame.cameraSize<=0)continue;
            // A fast triple can leave the queue before even one landed sample.
            // Retain the leftmost merging item in case no stable row is available.
            foreach(var pose in frame.items){
                if(pose.zone!=3||!pose.visible)continue;
                var merging=MeasureLeft(frame,pose);
                if(merging.x>fallback.x)fallback=merging;
            }
            if(frame.tray==null||frame.tray.Length==0||
                !poses.TryGetValue(frame.tray[0],out var first)||first.zone!=1||!first.visible)continue;
            var sample=MeasureLeft(frame,first);
            if(sample.x>fallback.x)fallback=sample;
            // Require a repeat so a nearly landed or sliding pose cannot set
            // the scale for the entire recording. Allow for v2 millimetre rounding.
            if(sample.x>0&&previous.x>0&&(sample-previous).sqrMagnitude<1e-8f)return sample;
            previous=sample;
        }
        return fallback;
    }

    static Vector2 MeasureLeft(PotReplayFrame frame,PotReplayPose pose){
        var local=Quaternion.Inverse(frame.cameraRotation)*(pose.p-frame.cameraPosition);
        // In both recording formats SlotPosition uses camera depth 1.58.
        // The first cell is three spacings to the left of the camera axis.
        if(Mathf.Abs(local.z-1.58f)>.002f||local.x>=-.01f||local.y>=0)return default;
        return new Vector2(-local.x/3,local.y)/(2*frame.cameraSize);
    }

    public static PotReplayTray Project(Vector2 recorded,Camera camera){
        var tray=Match3DTray.Instance;
        if(!camera.orthographic||!tray||recorded.x<=0)return default;
        var target=tray.SlotPosition(3);
        var step=recorded.x*2*camera.orthographicSize;
        var axis=camera.transform;
        var center=axis.position+axis.up*(recorded.y*2*camera.orthographicSize);
        return new PotReplayTray{
            step=step,center=center,up=axis.up,forward=axis.forward,
            shift=Vector3.ProjectOnPlane(target-center,axis.forward),
            ratio=Vector3.Distance(target,tray.SlotPosition(4))/step
        };
    }

    public void Apply(ref Vector3 position,ref Vector3 scale,bool stored){
        if(step<=0)return;
        // Queue membership starts before flight and ends before a triple merges.
        // Transform the recorded motion relative to the row, keeping its depth.
        // Blend in across the gap from the bowl to the storage row.
        var delta=position-center;
        float weight=stored?1:Mathf.InverseLerp(3.5f,1.5f,Mathf.Abs(Vector3.Dot(delta,up))/step);
        float resize=(ratio-1)*weight;
        position+=shift*weight+Vector3.ProjectOnPlane(delta,forward)*resize;
        scale*=1+resize;
    }
}
