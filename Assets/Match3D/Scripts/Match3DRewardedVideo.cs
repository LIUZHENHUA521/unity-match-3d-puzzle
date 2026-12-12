using System;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed class Match3DRewardedVideo : MonoBehaviour {
    [Serializable] public class Configuration {public string clearAdUnitId,toolAdUnitId,declineInterstitialAdUnitId;}
    [Serializable] class Reply {public string requestId,error;public bool completed;}
    Action<bool,string> callback;string requestId;
    Match3DRewardAcquisition.Offer acquisition;
#if UNITY_EDITOR
    public static Action<Action<bool,string>> EditorShowOverride;
    public static Action<Action<bool,string>> EditorShareOverride;
    public static Action<string> EditorInterstitialOverride;
#endif
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotAdDiagnosticMark(string request,string phase,string detail);
    [DllImport("__Internal")] static extern void PotRevivalInterstitial(string id,int show);
    [DllImport("__Internal")] static extern void GooseReviveAdShow(string target,string id,string request,string context);
    [DllImport("__Internal")] static extern void GooseReviveAdCancel(string request);
    [DllImport("__Internal")] static extern void GooseRewardShare(string target,string request,float minAwaySeconds);
    [DllImport("__Internal")] static extern void GooseRewardShareCancel(string request);
#endif
    static Configuration ReadConfig(){
        var asset=Resources.Load<TextAsset>("Match3D/RewardedVideoConfig");
        return asset?JsonUtility.FromJson<Configuration>(asset.text):null;
    }
    public static void RevivalInterstitial(bool show){
#if UNITY_EDITOR || (UNITY_WEBGL && !DAILY_WEB_PREVIEW)
        if(!Match3DRewardAcquisition.Config.adsEnabled)return;
        try{
            string id=ReadConfig()?.declineInterstitialAdUnitId;
            if(string.IsNullOrWhiteSpace(id)||!id.StartsWith("adunit-",StringComparison.Ordinal))return;
#if UNITY_EDITOR
            if(show)EditorInterstitialOverride?.Invoke(id);
#else
            PotRevivalInterstitial(id,show?1:0);
#endif
        }catch(Exception e){Debug.LogWarning("[PotRevivalInterstitial] "+e.Message);}
#endif
    }
    public void Acquire(Match3DRewardAcquisition.Offer offer,Action<bool,string> done,int toolType=0){
        if(callback!=null||!Match3DRewardAcquisition.TryBegin(offer)){done(false,"获取状态已变化或正在获取中，请关闭后重试");return;}
        acquisition=offer;
        var finish=done;done=(ok,error)=>{try{finish(ok,error);}finally{Match3DRewardAcquisition.End(offer);if(acquisition==offer)acquisition=null;}};
        switch(offer.route){
            case Match3DRewardAcquisition.Route.Free:done(true,null);return;
            case Match3DRewardAcquisition.Route.Share:ShowShare(done);return;
            case Match3DRewardAcquisition.Route.Ad:ShowVideo(offer.entry==Match3DRewardAcquisition.Entry.Tool,done,toolType);return;
            default:done(false,"暂时无法获取，请稍后再试");return;
        }
    }
    void ShowShare(Action<bool,string> done){
        if(callback!=null){done(false,"正在获取中，请稍候");return;}
        requestId=Guid.NewGuid().ToString("N");callback=done;
#if UNITY_EDITOR
        if(EditorShareOverride!=null){string request=requestId;EditorShareOverride((ok,error)=>Complete(request,ok,error));return;}
#endif
#if UNITY_EDITOR || DAILY_WEB_PREVIEW
        if(Match3DFlow.Instance&&Match3DFlow.Instance.LocalPreview){Complete(requestId,true,null);return;}
#endif
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        GooseRewardShare(gameObject.name,requestId,Mathf.Max(0,Match3DRewardAcquisition.Config.minShareAwaySeconds));
#else
        Complete(requestId,false,"请在微信小游戏中分享");
#endif
    }
    public void ShowClearRevival(Action<bool,string> done){ShowVideo(false,done);}
    public void ShowTool(Action<bool,string> done){ShowVideo(true,done);}
    public void ShowPotMasterReplay(Action<bool,string> done){ShowVideo(true,done,0,true);}
    public void ShowPotZoom(Action<bool,string> done){ShowVideo(true,done,0,false,true);}
    public void ShowPotProbeSlot(Action<bool,string> done) {
        ShowVideo(true, done, potProbeSlot: true);
    }
    void ShowVideo(bool tool,Action<bool,string> done,int toolType=0,bool masterReplay=false,bool potZoom=false,bool potProbeSlot=false){
        if(callback!=null){done(false,"广告正在播放，请稍候");return;}
        requestId=Guid.NewGuid().ToString("N");callback=done;
#if UNITY_EDITOR
        if(EditorShowOverride!=null){string request=requestId;EditorShowOverride((ok,error)=>Complete(request,ok,error));return;}
#endif
#if UNITY_EDITOR || DAILY_WEB_PREVIEW
        if(!potProbeSlot&&Match3DFlow.Instance&&Match3DFlow.Instance.LocalPreview){Complete(requestId,true,null);return;}
#endif
        var config=ReadConfig();
        string id=config==null?null:tool?config.toolAdUnitId:config.clearAdUnitId;
        if(string.IsNullOrWhiteSpace(id)||!id.StartsWith("adunit-",StringComparison.Ordinal)){Complete(requestId,false,"激励广告尚未配置，请稍后再试");return;}
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        if(tool&&(toolType<0||toolType>3)){Complete(requestId,false,"广告用途无效，请重试");return;}
        string placement=potProbeSlot?"pot_probe_slot":potZoom?"pot_zoom":masterReplay?"pot_master_replay":tool?new[]{"tool_remove","tool_magnet","tool_shuffle","tool_time"}[toolType]:"revive_clear";
        string context="";
        try{
            var telemetry=Match3DAdTelemetry.Instance;
            if(telemetry)context=(masterReplay?telemetry.CapturePotMasterReplay(requestId,id):telemetry.Capture(requestId,id,placement))??"";
        }catch(Exception error){Debug.LogWarning($"[PotAdDiagnostics] Unable to capture ad statistics: {error.GetType().Name}");}
        GooseReviveAdShow(gameObject.name,id,requestId,context);
#else
        Complete(requestId,false,"请在微信小游戏中观看视频");
#endif
    }
    [UnityEngine.Scripting.Preserve] public void OnReviveAdReply(string json){
        Reply reply;try{reply=JsonUtility.FromJson<Reply>(json);}catch{return;}
        if(reply!=null){
            TracePotAd(reply.requestId,"unity_reply",requestId==reply.requestId?"matched":"stale");
            if(callback!=null&&requestId==reply.requestId)StartCoroutine(TracePotAdNextFrame(reply.requestId));
            try{Complete(reply.requestId,reply.completed,reply.error);TracePotAd(reply.requestId,"unity_callback_returned","");}
            catch(Exception){TracePotAd(reply.requestId,"unity_callback_failed","");throw;}
        }
    }
    void TracePotAd(string request,string phase,string detail){
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        try{PotAdDiagnosticMark(request,phase,detail);}catch(Exception){} // Logging is best effort.
#endif
    }
    System.Collections.IEnumerator TracePotAdNextFrame(string request){
        yield return null;
        TracePotAd(request,"unity_next_frame","frame="+Time.frameCount+";timeScale="+Time.timeScale+";focused="+Application.isFocused);
    }
    void Complete(string request,bool completed,string error){
        if(callback==null||request!=requestId)return;
        var done=callback;callback=null;requestId=null;acquisition=null;done(completed,error);
    }
    public void Cancel(){
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        if(requestId!=null){GooseReviveAdCancel(requestId);GooseRewardShareCancel(requestId);}
#endif
        callback=null;requestId=null;
        Match3DRewardAcquisition.End(acquisition);acquisition=null;
    }
    void OnDestroy(){Cancel();}
}
