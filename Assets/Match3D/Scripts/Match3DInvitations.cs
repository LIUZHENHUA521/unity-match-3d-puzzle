using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// The server is authoritative. PlayerPrefs stores only an unfinished request, never rewards.
public sealed partial class Match3DInvitations : MonoBehaviour {
    [Serializable] public class Reply {public PotRegion potRegion;public PotProvince[] potRegions;public PotBenefits.State potBenefits;public Match3DRewardAcquisition.PotRemoteConfiguration potAcquisition;public string token,inviteCode,error,requestId;public int invited;public long createdAt;public int[] inventory;public bool refunded,unlimitedMagnet;public Match3DMail[] mails;public int nextCursor;public bool attention;public Match3DSignInState signIn;public Match3DSignInReceipt signInReceipt;}
    [Serializable] class Bridge {public string code,inviter,error,communityCode;public bool refresh;}
    [Serializable] class LoginBody {public bool potRegion=true;public string code,inviter,communityCode;}
    [Serializable] class UseBody {public string requestId;public int type;}
    public static Match3DInvitations Instance {get;private set;}
    public Reply State {get;private set;}
    public string Status {get;private set;}="正在连接账号服务…";
    public bool Busy {get;private set;}
    public string RecordToken=>token;
    public string OperatorEndpoint=>endpoint;
    public void RefreshRecordLogin(){if(!Busy&&!logging){token=null;Refresh();}}
    public bool Ready=>State!=null&&!string.IsNullOrEmpty(token);
    public string PlayerId {
        get {
#if UNITY_EDITOR
            if(!string.IsNullOrEmpty(PotEditorPlayerId))return PotEditorPlayerId;
#endif
            return Ready?State.inviteCode:null;
        }
    }
#if UNITY_EDITOR
    public const string PotEditorPlayerIdPreference="pot.editor.playerId";
    public string PotEditorPlayerId {get;private set;}
#endif
    // Share the startup login instead of treating an in-flight login as a failure.
    public IEnumerator EnsureReady(Action<bool> completed,Func<bool> cancelled=null){
        if(!Ready&&!Busy&&!logging)Refresh();
        float deadline=Time.realtimeSinceStartup+35f;
        while(!Ready&&(Busy||logging)&&Time.realtimeSinceStartup<deadline){
            if(cancelled!=null&&cancelled()){completed(false);yield break;}
            yield return null;
        }
        if(cancelled!=null&&cancelled()){completed(false);yield break;}
        if(!Ready&&(Busy||logging))SetStatus("登录超时，请重试");
        completed(Ready);
    }
    public event Action Changed;
    public event Action MailChanged;
    public readonly System.Collections.Generic.List<Match3DMail> Mails=new System.Collections.Generic.List<Match3DMail>();
    public bool MailAttention {get;private set;}
    public int MailNextCursor {get;private set;}=-1;
    public bool MailLoaded {get;private set;}
    [Serializable] class MailBody {public string id;public int cursor;}
    string endpoint,token;bool logging;float loginDeadline;
    bool communityRefreshPending;
    public static event Action<string> PotCommunityChecked;
    string PendingKey=>"goose.invites.pending."+(State!=null?State.inviteCode:"");
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void GooseInvitesInit(string target);
    [DllImport("__Internal")] static extern void GooseInvitesLogin();
    [DllImport("__Internal")] static extern void GooseInvitesShare(string code);
#endif
    public void Initialize(string url){Instance=this;endpoint=url.TrimEnd('/');Match3DRewardAcquisition.SetEnvironment(endpoint);
#if UNITY_EDITOR
        PotEditorPlayerId=UnityEditor.EditorPrefs.GetString(PotEditorPlayerIdPreference,"").Trim();
#endif
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        GooseInvitesInit(gameObject.name);
#endif
        Refresh();
    }
    void OnDestroy(){if(Instance==this)Instance=null;}
    void Update(){
        if(logging&&Time.realtimeSinceStartup>loginDeadline){logging=false;SetStatus("登录超时，请重试");}
        if(communityRefreshPending&&!Busy&&!logging) Refresh();
        PollSignIn();
    }
    public int Inventory(int type)=>Ready&&State.inventory!=null&&type>=0&&type<State.inventory.Length?State.inventory[type]:0;
    void SetStatus(string value){Status=Match3DRewardItem.DisplayText(value);Changed?.Invoke();}
    public void Refresh(){if(Busy||logging)return;
        communityRefreshPending=false;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        logging=true;loginDeadline=Time.realtimeSinceStartup+25;SetStatus("正在登录微信…");GooseInvitesLogin();
#elif UNITY_EDITOR
        SetStatus(string.IsNullOrEmpty(PotEditorPlayerId)?"请在微信小游戏中登录（编辑器仅预览）":"编辑器模拟登录");
#else
        SetStatus("请在微信小游戏中登录（编辑器仅预览）");
#endif
    }
    [UnityEngine.Scripting.Preserve]
    public void OnInvitationBridge(string json){
        var data=JsonUtility.FromJson<Bridge>(json);
        if(data.refresh){
            // wx.login picks up a scan until it returns. A later scan needs a new login after the inventory lock.
            if(Busy&&!string.IsNullOrEmpty(data.communityCode)) communityRefreshPending=true;
            Refresh();
            return;
        }
        if(!string.IsNullOrEmpty(data.error)){logging=false;SetStatus(data.error);return;}
        if(!string.IsNullOrEmpty(data.code)){logging=false;if(!Busy)StartCoroutine(Login(data));}
    }
    IEnumerator Login(Bridge data){
        Busy=true;
        Reply reply=null;
        yield return Request("login",JsonUtility.ToJson(new LoginBody{code=data.code,inviter=data.inviter,communityCode=data.communityCode}),r=>reply=r,false);
        bool scanned=!string.IsNullOrEmpty(data.communityCode);
        if(reply!=null){
            if(State!=null&&State.inviteCode!=reply.inviteCode){Mails.Clear();MailLoaded=false;MailAttention=false;MailNextCursor=-1;MailChanged?.Invoke();}
            token=reply.token;Match3DRewardAcquisition.ApplyRemote(reply.potAcquisition);Apply(reply);
            if(scanned) StartCoroutine(CheckCommunityGift(reply.inviteCode));
            yield return Recover();
            yield return FetchMail("list",null,0);
        }else if(scanned&&Match3DFlow.Instance){
            Match3DFlow.Instance.Notice("入群礼未确认，请重新扫码");
        }
        Busy=false;Changed?.Invoke();if(Ready)RefreshSignIn();
    }

    IEnumerator CheckCommunityGift(string owner){
        var rewards=Match3DRewards.Instance;
        Match3DRewards.Reply wallet=null;
        if(rewards) yield return rewards.Request("pot-fragments/state","{}",r=>wallet=r);
        if(!Ready||State.inviteCode!=owner) yield break;
        PotCommunityChecked?.Invoke(owner);
        // The existing login endpoint grants the gift but doesn't distinguish a repeat scan.
        if(Match3DFlow.Instance) Match3DFlow.Instance.Notice(CommunityGiftStatus(wallet));
    }

    static string CommunityGiftStatus(Match3DRewards.Reply wallet){
        if(wallet?.ok!=true) return "入群礼未确认，请查看碎片明细";
        if(wallet.communityClaimed) return "入群礼已领取，共 10 片，每账号限一次";
        return string.IsNullOrEmpty(wallet.communityQr)?"入群礼暂未开放":"领奖码无效，请使用群内最新领奖码";
    }
    void Apply(Reply reply){if(State==null||State.inviteCode!=reply.inviteCode)ClearSignIn();State=reply;SetStatus("");}
    IEnumerator Request(string route,string body,Action<Reply> callback,bool retry=true){
        string failure="连接账号服务失败，请稍后重试";
        for(int attempt=0;attempt<(retry?2:1);attempt++){
            using(var req=new UnityWebRequest(endpoint+"/invites/"+route,"POST")){
                req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));req.downloadHandler=new DownloadHandlerBuffer();req.timeout=route=="login"?20:8;
                req.SetRequestHeader("Content-Type","application/json");req.SetRequestHeader("X-Goose-Tool-Count",BoardTools.ToolCount.ToString());if(!string.IsNullOrEmpty(token))req.SetRequestHeader("Authorization","Bearer "+token);
                yield return req.SendWebRequest();
                if(req.result==UnityWebRequest.Result.Success){Reply result=null;try{result=JsonUtility.FromJson<Reply>(req.downloadHandler.text);}catch{}if(result!=null&&result.inventory!=null&&(result.inventory.Length==3||result.inventory.Length==BoardTools.ToolCount)){callback(result);yield break;}}
                failure=PotRequestFailure(req.result,req.responseCode,req.error);
                Debug.LogWarning("[PotAccount] route="+route+" status="+req.responseCode+" result="+req.result+" error="+req.error);
                if(req.responseCode>=400&&req.responseCode<500){if(req.responseCode==401){token=null;State=null;ClearSignIn();Mails.Clear();MailLoaded=false;MailAttention=false;MailChanged?.Invoke();}string error=null;if(route.StartsWith("sign-in/")||route=="pot-benefits"||route=="pot-region"){try{error=JsonUtility.FromJson<Reply>(req.downloadHandler.text)?.error;}catch{}}SetStatus(!string.IsNullOrEmpty(error)?error:req.responseCode==401?"登录已失效，请刷新重新登录":req.responseCode==410?"邮件已过期":req.responseCode==409?"道具不足或请求已失效，请刷新后重试":"请求失败，请稍后重试");yield break;}
            }
        }
        SetStatus(failure);
    }
    internal static string PotRequestFailure(UnityWebRequest.Result result,long status,string error){
        if(status>=500)return "账号服务暂时繁忙，请稍后重试";
        if(result==UnityWebRequest.Result.Success||result==UnityWebRequest.Result.DataProcessingError)return "账号服务返回异常，请稍后重试";
        if(!string.IsNullOrEmpty(error)&&error.IndexOf("timeout",StringComparison.OrdinalIgnoreCase)>=0)return "连接账号服务超时，请重试";
        return "连接账号服务失败，请稍后重试";
    }
    // An interrupted debit is settled before permitting another debit, including after restart.
    IEnumerator Recover(){var raw=PlayerPrefs.GetString(PendingKey,"");if(string.IsNullOrEmpty(raw))yield break;
        UseBody pending=null;try{pending=JsonUtility.FromJson<UseBody>(raw);}catch{}
        if(pending==null)yield break;
        Reply refund=null;yield return Request("refund",raw,r=>refund=r);
        if(refund!=null){Apply(refund);ClearPending();}
    }
    void ClearPending(){PlayerPrefs.DeleteKey(PendingKey);PlayerPrefs.Save();}
    public bool HasPending=>PlayerPrefs.HasKey(PendingKey);
    public IEnumerator Use(int type,Func<bool> effect){
        if(Busy||logging||!Ready||HasPending||Inventory(type)<1)yield break;
        Busy=true;var body=JsonUtility.ToJson(new UseBody{type=type,requestId=Guid.NewGuid().ToString("N")});
        PlayerPrefs.SetString(PendingKey,body);PlayerPrefs.Save();Reply reply=null;
        yield return Request("consume",body,r=>reply=r);
        bool applied=false;
        if(reply!=null){Apply(reply);if(!reply.refunded){try{applied=effect();}catch(Exception e){Debug.LogException(e);}}else ClearPending();}
        if(applied){if(Match3DGameRecords.Instance)Match3DGameRecords.Instance.InventoryReceipt(reply.requestId);ClearPending();}
        else if(reply==null||!reply.refunded){Reply refund=null;yield return Request("refund",body,r=>refund=r);if(refund!=null){Apply(refund);ClearPending();}}
        Busy=false;Changed?.Invoke();
    }
    public void RefreshMail(bool more=false){if(Busy||logging)return;if(!Ready){Refresh();return;}StartCoroutine(MailOperation("list",null,more?MailNextCursor:0));}
    public void ReadMail(string id){if(!Busy&&Ready)StartCoroutine(MailOperation("read",id,0));}
    public void ClaimMail(string id,Action<bool> completed){if(Busy||!Ready){completed(false);return;}StartCoroutine(MailOperation("claim",id,0,completed));}
    IEnumerator MailOperation(string action,string id,int cursor,Action<bool> completed=null){
        var claiming=action=="claim"?Mails.Find(mail=>mail.id==id&&!mail.claimed&&!mail.expired):null;
        var received=claiming!=null&&claiming.rewards!=null?(int[])claiming.rewards.Clone():null;
        string claimant=State!=null?State.inviteCode:null;
        if(cursor<0)yield break;Busy=true;Changed?.Invoke();bool success=false;
        yield return FetchMail(action,id,cursor,ok=>success=ok);
        Busy=false;Changed?.Invoke();MailChanged?.Invoke();completed?.Invoke(success);
        if(success&&received!=null&&State!=null&&State.inviteCode==claimant&&Match3DFlow.Instance)
            Match3DFlow.Instance.ShowReceivedTools(received);
    }
    IEnumerator FetchMail(string action,string id,int cursor,Action<bool> completed=null){
        Reply reply=null;yield return Request("mail/"+action,JsonUtility.ToJson(new MailBody{id=id,cursor=cursor}),r=>reply=r);
        if(reply!=null&&reply.mails!=null){
            Apply(reply);if(cursor==0)Mails.Clear();
            foreach(var mail in reply.mails){int index=Mails.FindIndex(m=>m.id==mail.id);if(index>=0)Mails[index]=mail;else Mails.Add(mail);}
            MailNextCursor=reply.nextCursor;MailAttention=reply.attention;MailLoaded=true;MailChanged?.Invoke();
        }
        completed?.Invoke(reply!=null&&reply.mails!=null);
    }
    public void Share(){if(!Ready||HasPending){Refresh();return;}
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        GooseInvitesShare(State.inviteCode);SetStatus("好友首次进入游戏后，奖励会自动到账");
#else
        SetStatus("请在微信小游戏中邀请好友");
#endif
    }
}
