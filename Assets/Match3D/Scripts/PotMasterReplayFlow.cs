using System;
using UnityEngine;

public partial class Match3DFlow {
    bool potReplayReturnToMasters,potReplayReturnWithTabs;
    string potReplayReturnTier,potReplayReturnOwner,potReplayReturnDate;
    float potReplayReturnScroll;

    public void ShowPotClearanceReplays(string tier="bachelor",float scroll=1,bool showTabs=true,Match3DResultView failure=null){
        if(PotReplayPlayer.Active)return;
        CancelPotReplayDownloadTip();
        string owner=PotMasterReplayAccess.Account();
        if(failure){failure.gameObject.SetActive(false);modal=null;}else CloseModal();
        BlocksGameplay=true;
        var view=PotMasterReplayView.Create(page,true,showTabs);
        modal=(RectTransform)view.transform;
        view.Connect(this,()=>{
            CancelPotReplayDownloadTip();
            CloseModal();
            if(failure&&(string.IsNullOrEmpty(owner)||owner==PotMasterReplayAccess.Account())){failure.gameObject.SetActive(true);modal=(RectTransform)failure.transform;BlocksGameplay=true;}
            else if(failure){Destroy(failure.gameObject);Home();}
        },tier,scroll);
        Match3DModalMotion.Play(view.gameObject);
    }
    public void ShowPotMasterReplays(){
        if(PotReplayPlayer.Active)return;
        CancelPotReplayDownloadTip();
        CloseModal();
        BlocksGameplay=true;
        var view=PotMasterReplayView.Create(page);modal=(RectTransform)view.transform;
        view.Connect(this,()=>{
            CancelPotReplayDownloadTip();CloseModal();
        });
        Match3DModalMotion.Play(view.gameObject);
    }
    public void OpenPotMasterReplay(string id,string version,Func<bool> current,Action<string> failed,Action started,string tier,bool gallery,float scroll,bool showTabs,PotReplayService.Reply prepared){
        string date=Today,owner=PotMasterReplayAccess.Account();
        OpenPotReplay(id,current,failed,()=>{
            potReplayReturnToGlory=false;
            potReplayReturnToMasters=true;
            potReplayReturnWithTabs=showTabs;
            potReplayReturnTier=gallery?tier:null;
            potReplayReturnOwner=owner;
            potReplayReturnDate=date;
            potReplayReturnScroll=scroll;
            started?.Invoke();
        },data=>data!=null&&data.status=="win"&&data.stage==2&&data.level!=null&&data.level.tier==tier&&data.level.version==version&&data.level.date==date,prepared);
    }
}
