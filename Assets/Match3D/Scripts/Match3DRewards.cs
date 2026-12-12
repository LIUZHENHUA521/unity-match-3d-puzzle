using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
public sealed partial class Match3DRewards : MonoBehaviour {
    [Serializable] public class Voucher {public string id,type,runId,recordId,rewardTier,status;public int money;public long createTime,expiresAt;}
    [Serializable] public class FragmentEntry {public string kind;public int delta;public long createdAt;public Voucher voucher;}
    [Serializable] public class Reply {public int balance,sequence,dailyReward,ledgerCursor,clubGranted;public string date,communityQr,watchToken;public bool canClaim,elementaryClaimed,bachelorClaimed,eliteClaimed,clubJoined,recommended,communityClaimed;public int[] clubTasks,clubLegacyTasks,clubProgress;public int replaysToday,watchReward;public long serverNow,nextRefreshAt;public FragmentEntry[] entries;public Voucher voucher;public bool ok,testToolsEnabled,practiceOffered,practice,potRaceOffered;public string error,code,runId,rewardTier,ruleVersion,elementaryMode,elementaryBill,paymentState,qrUrl,activityId;public Match3DDailyLevel level;public Voucher[] vouchers;public int nextCursor=-1;}
    [Serializable] class StartBody {public string requestId,tier,themeId,potRace;public bool practice,offerPractice;public int levelProtocol=3;public string openingVersion=Match3DDailySnapshot.ResourceVersion;}
    public static Match3DRewards Instance {get;private set;}
    string endpoint;bool starting;
    readonly System.Collections.Generic.HashSet<string> presented=new System.Collections.Generic.HashSet<string>();
    public void NotifyReceivedVoucher(string id,string owner){
        if(string.IsNullOrEmpty(id)||string.IsNullOrEmpty(owner)||!presented.Add(owner+":"+id))return;
        StartCoroutine(PresentVoucher(id,owner,Match3DFlow.Instance?Match3DFlow.Instance.ScreenVersion:-1));
    }
    IEnumerator PresentVoucher(string id,string owner,int screen){
        int cursor=0;Voucher found=null;
        while(cursor>=0){
            var account=Match3DInvitations.Instance;
            if(!account||!account.Ready||account.State.inviteCode!=owner)yield break;
            Reply reply=null;yield return Request("list","{\"cursor\":"+cursor+"}",r=>reply=r);
            if(reply==null||!reply.ok)break;
            found=Array.Find(reply.vouchers??new Voucher[0],v=>v.id==id);
            if(found!=null||reply.nextCursor<=cursor)break;
            cursor=reply.nextCursor;
        }
        var current=Match3DInvitations.Instance;
        if(!current||!current.Ready||current.State.inviteCode!=owner||!Match3DFlow.Instance||Match3DFlow.Instance.ScreenVersion!=screen)yield break;
        // The settlement already confirmed this voucher. Never guess an amount if detail lookup fails.
        decimal? money=found!=null&&found.money>0?(decimal?)found.money:null;
        Match3DFlow.Instance.ShowReceivedRewards(new[]{Match3DRewardItem.RedPacket(money)},
            buttonText:"联系客服兑换",onConfirm:Match3DCustomerService.Open,receivedAt:found!=null?found.createTime:0,valid:()=>{var a=Match3DInvitations.Instance;return a&&a.State!=null&&a.State.inviteCode==owner;});
    }
    public void Initialize(string url){Instance=this;endpoint=url.TrimEnd('/');}
    void OnDestroy(){if(Instance==this)Instance=null;}
    public void Begin(int theme,string tier,string themeId,int startStage=1){if(!starting)StartCoroutine(StartChallenge(theme,tier,themeId,startStage));}
    void OfferPotPractice(string tier,string code,Func<IEnumerator> begin){
        var flow=Match3DFlow.Instance;
        string owner=PotMasterReplayAccess.Account();
        flow.OfferPotPractice(tier,code,dialog=>{
            if(starting)return;
            if(owner!=PotMasterReplayAccess.Account()){flow.ClosePotElementary();flow.Notice("账号已变化，请重新挑战");return;}
            StartCoroutine(StartPotPractice(dialog,begin()));
        });
    }
    IEnumerator StartPotPractice(Match3DCommonDialog dialog,IEnumerator begin,string loading="正在准备练习局…"){
        // Keep the dialog available for retry if the request fails after replacing a result screen.
        dialog.SetBusy(true);
        dialog.status.text=loading;
        try{yield return begin;}
        finally{if(dialog&&dialog.gameObject.activeInHierarchy)dialog.SetBusy(false);}
    }
    IEnumerator StartChallenge(int theme,string tier,string themeId,int startStage,bool practice=false){
        var flow=Match3DFlow.Instance;int screen=flow.ScreenVersion;starting=true;
        try{
            var account=Match3DInvitations.Instance;
            if(account&&!account.Ready){
                flow.Notice("正在登录微信，请稍候…");bool ready=false;
                yield return account.EnsureReady(ok=>ready=ok,()=>!flow||flow.ScreenVersion!=screen);
                if(!flow||flow.ScreenVersion!=screen)yield break;
                if(!ready){flow.Notice(string.IsNullOrEmpty(account.Status)?"登录失败，请重试":account.Status);yield break;}
            }
            if(PotHomeReplayState.WonToday(tier)){flow.Notice("今日已毕业，可回首页查看回放");yield break;}
            string date=Match3DFlow.Today;
            string owner=PotMasterReplayAccess.Account();
            if(!practice)flow.Notice("正在确认奖学金挑战资格…");
            Reply result=null;
            var body=new StartBody{requestId=Guid.NewGuid().ToString("N"),tier=tier,themeId=themeId,practice=practice,offerPractice=!practice};
            yield return Request("runs",JsonUtility.ToJson(body),r=>result=r);
            if(!flow||flow.ScreenVersion!=screen||(owner!=null&&owner!=PotMasterReplayAccess.Account()))yield break;
            if(PotHomeReplayState.WonToday(tier)){flow.Notice("今日已毕业，可回首页查看回放");yield break;}
            if(result!=null&&result.ok){
                if(!practice&&result.practiceOffered){
                    OfferPotPractice(tier,result.code,()=>StartChallenge(theme,tier,themeId,startStage,true));
                    yield break;
                }
                if(result.practice!=practice||result.rewardTier!=tier||string.IsNullOrEmpty(result.runId)){flow.Notice("开局信息无效，请稍后重试");yield break;}
                if(result.level==null||!Match3DModelThemes.TryGet(result.level.modelThemeId,flow.SourceEnvironmentForTheme(theme),out var profile)||result.level.tier!=tier||!result.level.IsValid(profile.prefabs.Length)){flow.Notice("每日关卡配置无效，请更新游戏或稍后重试");yield break;}
                Match3DFlow.Instance.BeginQualified(theme,result.runId,result.rewardTier,result.ruleVersion,result.level,result.testToolsEnabled,startStage,practice);
                yield break;
            }
            if(result?.code=="daily_quota_claimed"){
                PotHomeReplayState.MarkGraduated(owner,date,tier);
                flow.Notice("今日已毕业，可回首页查看回放");yield break;
            }
            Match3DFlow.Instance.Notice(result!=null&&!string.IsNullOrEmpty(result.error)?result.error:"网络暂不可用，请重试");
        }finally{starting=false;}
    }
    public IEnumerator Request(string action,string json,Action<Reply> completed,bool daily=false){
        var account=Match3DInvitations.Instance;
        if(!account){completed(new Reply{error="账号服务尚未就绪，请稍后重试"});yield break;}
        bool ready=false;yield return account.EnsureReady(ok=>ready=ok);
        if(!ready){completed(new Reply{error=string.IsNullOrEmpty(account.Status)?"登录失败，请重试":account.Status});yield break;}
        using(var req=new UnityWebRequest(endpoint+(daily?"/levels/":"/rewards/")+action,"POST")){
            req.uploadHandler=new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));req.downloadHandler=new DownloadHandlerBuffer();req.timeout=action=="elementary-pay"?40:10;
            req.SetRequestHeader("Content-Type","application/json");req.SetRequestHeader("Authorization","Bearer "+account.RecordToken);
            if(!daily&&action=="runs")req.SetRequestHeader("X-Pot-Business-Result","1");
            yield return req.SendWebRequest();Reply result=null;
            try{result=JsonUtility.FromJson<Reply>(req.downloadHandler.text);}catch{}
            if(req.responseCode==401)account.RefreshRecordLogin();
            if(result!=null)result.error=Match3DRewardItem.DisplayText(result.error);
            completed(result??new Reply{error="网络暂不可用，请重试"});
        }
    }
}
