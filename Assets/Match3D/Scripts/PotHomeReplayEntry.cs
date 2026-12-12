using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotHomeReplayEntry : MonoBehaviour {
    readonly string[] tiers={"bachelor","elite","elementary"};
    readonly string[] ids=new string[3];
    PotHomeReplayButton[] buttons;
    PotReplayService service;
    string owner,date;
    int generation;
    bool refresh=true,opening;
    float nextCheck;

    public void Configure(Match3DUIView view){
        string[] keys={"Bachelor","Elite","Pot Elementary"};
        buttons=new PotHomeReplayButton[tiers.Length];
        for(int i=0;i<tiers.Length;i++){
            int index=i;
            buttons[i]=new PotHomeReplayButton(view.Get<Button>(keys[i]),tiers[i]);
            view.Bind(keys[i],()=>Click(index));
        }
        service=PotReplayService.Instance;
        if(service)service.Uploaded+=OnUploaded;
        StartCoroutine(Watch());
    }

    void OnUploaded(string account){if(account==owner)refresh=true;}
    void OnDestroy(){if(service)service.Uploaded-=OnUploaded;}
    static string Account()=>PotMasterReplayAccess.Account();
    bool Current(int version)=>this&&isActiveAndEnabled&&version==generation&&owner==Account()&&date==Match3DFlow.Today;

    IEnumerator Watch(){
        while(true){
            string account=Account(),today=Match3DFlow.Today;
            if(account!=owner||today!=date){
                owner=account;date=today;generation++;
                Array.Clear(ids,0,ids.Length);
                if(!string.IsNullOrEmpty(owner)){
                    foreach(var local in PotReplayLocalState.All(owner))
                        if(local.date==date&&local.result=="win")PotHomeReplayState.MarkGraduated(owner,date,local.tier);
                }
                opening=false;refresh=true;Render();
            }
            if(!string.IsNullOrEmpty(owner)&&(refresh||Time.realtimeSinceStartup>=nextCheck)){
                refresh=false;
                yield return Match3DStartupRunner.Run(Refresh(generation),e=>Debug.LogWarning("Pot home replay: "+e.Message));
                nextCheck=Time.realtimeSinceStartup+30;
            }
            Render();
            yield return new WaitForSecondsRealtime(1);
        }
    }

    IEnumerator Refresh(int version){
        if(!service)yield break;
        var found=new string[tiers.Length];
        long dayStart=new DateTimeOffset(DateTime.ParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),TimeSpan.FromHours(8)).ToUnixTimeMilliseconds();
        for(int skip=0;Current(version)&&skip<=10000;){
            PotReplayService.Reply reply=null;
            yield return service.List(false,skip,null,r=>reply=r);
            if(!Current(version)||reply==null||!reply.ok)yield break;
            var rows=reply.list??Array.Empty<PotReplayService.Summary>();
            foreach(var row in rows){
                int index=Array.IndexOf(tiers,row?.tier);
                if(index<0||!PotHomeReplayState.IsWin(row,date,tiers[index]))continue;
                PotHomeReplayState.MarkGraduated(owner,date,tiers[index]);
                if(found[index]==null&&PotHomeReplayState.Matches(row,date,tiers[index]))found[index]=row.id;
            }
            bool older=rows.Length>0&&rows[rows.Length-1].createdAt>0&&rows[rows.Length-1].createdAt<dayStart;
            if(!reply.hasMore||rows.Length==0||older||Array.TrueForAll(found,id=>id!=null))break;
            skip+=rows.Length;
        }
        if(!Current(version))yield break;
        Array.Copy(found,ids,ids.Length);
        Render();
        // Verified graduation can exist before there is a downloadable replay.
        for(int skip=0;Current(version)&&skip<=10000&&!Array.TrueForAll(tiers,tier=>PotHomeReplayState.Won(owner,date,tier));){
            PotReplayService.Reply reply=null;
            yield return service.Honors(skip,r=>reply=r);
            if(!Current(version)||reply==null||!reply.ok)yield break;
            var honors=reply.honors??Array.Empty<PotReplayService.Honor>();
            foreach(var honor in honors){
                var certificate=honor?.certificate;
                if(certificate!=null&&certificate.dateKey==date)PotHomeReplayState.MarkGraduated(owner,date,certificate.rewardTier);
            }
            Render();
            if(!reply.hasMore||honors.Length==0||honors[honors.Length-1].earnedAt<dayStart)break;
            skip+=honors.Length;
        }
    }

    void Render(){
        for(int i=0;i<tiers.Length;i++)buttons[i].Render(PotHomeReplayState.Won(owner,date,tiers[i]));
    }

    void Click(int index){
        if(opening)return;
        var flow=Match3DFlow.Instance;
        int version=generation;
        if(!Current(version)){refresh=true;flow.Notice("正在更新今日回放，请稍候…");return;}
        bool won=PotHomeReplayState.Won(owner,date,tiers[index]);
        if(tiers[index]=="elementary"){
            if(!won){flow.ShowPotElementary();return;}
            if(Match3DRewards.Instance)Match3DRewards.Instance.EnterPotElementary(()=>OpenReplay(index,version));
            return;
        }
        if(won){OpenReplay(index,version);return;}
        flow.BeginReward(0,tiers[index]);
    }

    void OpenReplay(int index,int version){
        if(!Current(version)||opening)return;
        var flow=Match3DFlow.Instance;
        if(string.IsNullOrEmpty(ids[index])){
            refresh=true;
            flow.Notice(PotReplayLocalState.Explanation(owner,date,tiers[index]));
            return;
        }
        opening=true;
        flow.OpenPotReplay(ids[index],()=>Current(version),error=>{opening=false;refresh=true;});
    }
}
