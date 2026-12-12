using UnityEngine;

public partial class Match3DFlow {
    bool revivePending,reviveClearUsed;
    int reviveVersion;
    Match3DRewardedVideo reviveAds;
    public bool RevivePending=>revivePending;
    // Keep the legacy record field compatible; new games never grant timed revival.
    public bool TimeReviveUsed=>false;
    public bool ClearReviveUsed=>reviveClearUsed;
    public Match3DGameRecords.ReviveUse ReviveUsage {get;private set;}=new Match3DGameRecords.ReviveUse();
    void ResetRevival(){if(reviveAds)reviveAds.Cancel();reviveVersion++;revivePending=false;reviveClearUsed=false;ReviveUsage=new Match3DGameRecords.ReviveUse();}
    bool TryOfferRevival(){
        if(IsPvp||!InputController.Instance||!InputController.Instance.UsesSourceFlight)return false;
        // Timeout wins even when the tray fills in the same frame.
        if(Stage!=1&&GameManager.Instance.currentLevelTime<=0)return false;
        if(reviveClearUsed||InputController.Instance.objectsOnStack.Count<7)return false;
        revivePending=true;BlocksGameplay=true;GameManager.Instance.gameStatus=GameManager.GameStatus.FAIL;
        InputController.Instance.CancelSelection();Time.timeScale=0;
        int version=++reviveVersion;
        float progress=DisplayProgress();
        var view=OpenModal("ReviveClear").GetComponent<Match3DReviveView>();
        var offer=Match3DRewardAcquisition.Next(Match3DRewardAcquisition.Entry.Revive);
        bool canRevive=offer.route!=Match3DRewardAcquisition.Route.Unavailable;
        view.Configure(progress,()=>WatchRevivalVideo(version,view,offer),()=>FinishRevivalFailure(version,declined:canRevive));
        view.DescribeReturnRevival();
        view.SetAcquisitionRoute(offer.route);
        if(canRevive)Match3DRewardedVideo.RevivalInterstitial(show:false);
        return true;
    }
    void WatchRevivalVideo(int version,Match3DReviveView view,Match3DRewardAcquisition.Offer offer){
        if(!revivePending||version!=reviveVersion||!view)return;
        if(!reviveAds){var host=new GameObject("Pot Revival Ads");host.transform.SetParent(transform,false);reviveAds=host.AddComponent<Match3DRewardedVideo>();}
        view.ShowAcquisitionStatus(offer.route);
        reviveAds.Acquire(offer,(completed,error)=>{
            if(!revivePending||version!=reviveVersion||!view)return;
            if(completed&&Match3DRewardAcquisition.IsCurrent(offer))AcceptRevival(version,offer);
            else view.AllowRetry(string.IsNullOrEmpty(error)?"获取未完成，请重试":error);
        });
    }
    void AcceptRevival(int version,Match3DRewardAcquisition.Offer offer){
        if(!revivePending||version!=reviveVersion||ScreenName!="game")return;
        if(reviveClearUsed)return;
        if(Stage!=1&&GameManager.Instance.currentLevelTime<=0){FinishRevivalFailure(version,declined:false);return;}
        if(!InputController.Instance.ReviveSourceTray())return;
        reviveClearUsed=true;
        Match3DRewardAcquisition.Commit(offer);
        PotReplayRecorder.Event("revive",-1,0);
        var usage=ReviveUsage.clear;
        if(offer.route==Match3DRewardAcquisition.Route.Share)usage.share++;
        else if(offer.route==Match3DRewardAcquisition.Route.Ad)usage.ad++;
        else if(offer.route==Match3DRewardAcquisition.Route.Free)usage.free++;
        revivePending=false;reviveVersion++;
        CloseModal(true);GameManager.Instance.gameStatus=GameManager.GameStatus.PLAY;
        BoosterManager.Instance.BoostersInteractibility(true);BoosterManager.Instance.CheckHintInteractibility();
        // If the tray could not be cleared completely, settle the remaining failure.
        if(InputController.Instance.objectsOnStack.Count>=7)HandleResult(false);
    }
    void FinishRevivalFailure(int version,bool declined){
        if(!revivePending||version!=reviveVersion||ScreenName!="game")return;
        revivePending=false;reviveVersion++;Time.timeScale=1;
        FinishSoloResult(false);
        if(declined)Match3DRewardedVideo.RevivalInterstitial(show:true);
    }
}
