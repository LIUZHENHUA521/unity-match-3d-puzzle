using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

public sealed class PotBenefits : MonoBehaviour {
    [Serializable] public class State { public int[] progress,granted; public bool[] claimed; }
    [Serializable] public class Evidence { public int requestId,scene,claim; public bool added,supportsUnknown,clubMembership; public string encryptedData,iv,error,date; }
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotReadBenefits(string target,int club,int requestId);
#endif
    RectTransform overlay,panel;
    readonly Button[] actions=new Button[2];
    readonly Text[] labels=new Text[2];
    readonly bool[] claiming=new bool[2];
    bool busy;
    bool HasTask(int task)=>state?.progress!=null&&state.claimed!=null&&task<state.progress.Length&&task<state.claimed.Length;
    Material claimedMaterial;
    State state;
    string day,account;
    int generation;
    static int sequence;
    Evidence evidence;
    public void Configure(Match3DHomeView home){
        var icon=Picture(home.artwork,"PotWechatEntry",15,551,148,131,"wechat-entry");
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
        Match3DUIView.AddClickListener(icon.gameObject.AddComponent<PotOperatorInbox>(),Open);
#else
        Match3DUIView.AddClickListener(icon.gameObject.AddComponent<Button>(),Open);
#endif
        Match3DUIView.AddClickListener(home.community,()=>Match3DFlow.Instance.ShowPotClubRewards());
    }
    static Image Picture(Transform parent,string name,float x,float y,float w,float h,string asset=null){
        var obj=new GameObject(name,typeof(RectTransform),typeof(Image));
        var r=(RectTransform)obj.transform;r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);
        var image=obj.GetComponent<Image>();
        if(asset!=null)image.sprite=Resources.Load<Sprite>("Match3D/PotBenefits/pot-"+asset);
        return image;
    }
    static Text Caption(Transform parent){
        var obj=new GameObject("Caption",typeof(RectTransform),typeof(Text));
        var r=(RectTransform)obj.transform;r.SetParent(parent,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
        var text=obj.GetComponent<Text>();text.font=Match3DDefaultFont.Current;text.fontSize=29;text.fontStyle=FontStyle.Bold;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
        return text;
    }
    void Open(){
        if(overlay)return;
        state=null;Array.Clear(claiming,0,claiming.Length);
        var shade=Picture(transform,"PotBenefitsOverlay",0,0,0,0);
        overlay=shade.rectTransform;overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
        shade.color=new Color(0,0,0,.67f);
        var art=Picture(overlay,"Panel",0,0,689,776,"wechat");
        panel=art.rectTransform;panel.anchorMin=panel.anchorMax=panel.pivot=Vector2.one*.5f;
        var close=Picture(panel,"Close",608,162,81,81);close.color=Color.clear;
        Match3DUIView.AddClickListener(close.gameObject.AddComponent<Button>(),Close);
        for(int i=0;i<actions.Length;i++){
            int row=i;
            var button=Picture(panel,"Task button",461,366+i*176,164,92,"go");
            actions[i]=button.gameObject.AddComponent<Button>();labels[i]=Caption(button.transform);
            labels[i].rectTransform.anchoredPosition=new Vector2(0,6);
            var outline=labels[i].gameObject.AddComponent<Outline>();
            outline.effectColor=new Color32(62,68,75,255);outline.effectDistance=new Vector2(2,-2);
            Match3DUIView.AddClickListener(actions[i],()=>Act(row));
        }
        Match3DModalMotion.Play(overlay.gameObject);
        Refresh();
    }
    void Close(){generation++;busy=false;Destroy(overlay.gameObject);overlay=null;}
    void Refresh(){if(overlay&&!busy)StartCoroutine(Read(-1));}
    void OnApplicationFocus(bool focus){if(focus)Refresh();}
    void OnApplicationPause(bool paused){if(!paused)Refresh();}
    void Update(){
        if(!overlay)return;
        panel.localScale=Vector3.one*Mathf.Min(overlay.rect.width/720f,overlay.rect.height/(panel.rect.height+24));
        var a=Match3DInvitations.Instance;
        if(day!=Match3DFlow.Today||account!=(a&&a.Ready?a.State.inviteCode:null))Refresh();
    }
    void Act(int row){
        if(claiming[row]||(HasTask(row)&&state.claimed[row]))return;
        if(HasTask(row)&&state.progress[row]>=1){StartCoroutine(Claim(row));return;}
        Match3DFlow.Instance.ShowHomeFeatureNotice(row==0?"点击微信右上角「…」，选择「添加到我的小程序」":"点击微信右上角「…」，选择「添加到桌面」，再从桌面图标进入游戏");
        Refresh();
    }
    IEnumerator Claim(int row){
        var current=overlay;
        claiming[row]=true;
        Render();
        while(current&&overlay==current&&busy)yield return null;
        if(!current||overlay!=current)yield break;
        if(HasTask(row)&&!state.claimed[row]&&state.progress[row]>=1)
            yield return Read(row);
        if(!current||overlay!=current)yield break;
        claiming[row]=false;
        Render();
    }
    void OnDestroy(){if(claimedMaterial)Destroy(claimedMaterial);}
    void Render(){
        for(int row=0;row<actions.Length;row++){
            bool claimed=HasTask(row)&&state.claimed[row],ready=HasTask(row)&&state.progress[row]>=1;
            var b=actions[row];
            var colors=b.colors;
            colors.disabledColor=claimed?Color.white:ColorBlock.defaultColorBlock.disabledColor;
            b.colors=colors;
            b.interactable=!claiming[row]&&!claimed;
            const string prefix="Match3D/PotBenefits/pot-";
            b.image.sprite=Resources.Load<Sprite>(prefix+(ready&&!claimed?"claim":"go"));
            labels[row].text=claimed?"已领取":"";
            if(claimed&&!claimedMaterial)claimedMaterial=new Material(Resources.Load<Shader>("Match3D/PotBenefits/PotClaimedButton"));
            b.image.material=claimed?claimedMaterial:null;
        }
    }
    IEnumerator Read(int claim){
        busy=true;int version=++generation;
        if(account!=Match3DInvitations.Instance?.State?.inviteCode)state=null;
        day=Match3DFlow.Today;
        var a=Match3DInvitations.Instance;account=a&&a.Ready?a.State.inviteCode:null;
        Render();
        bool ready=false;
        if(a)yield return a.EnsureReady(ok=>ready=ok);
        if(version!=generation)yield break;
        if(ready){
            account=a.State.inviteCode;
            int id=++sequence;evidence=null;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
            PotReadBenefits(gameObject.name,0,id);
            float deadline=Time.realtimeSinceStartup+8;
            while(version==generation&&(evidence==null||evidence.requestId!=id)&&Time.realtimeSinceStartup<deadline)yield return null;
#endif
            if(version!=generation)yield break;
            var data=evidence!=null&&evidence.requestId==id?evidence:new Evidence();
            data.supportsUnknown=true;
            data.claim=claim;
            Match3DInvitations.Reply reply=null;
            yield return a.StartCoroutine(a.PotBenefitRequest(data,account,r=>reply=r));
            if(version!=generation)yield break;
            state=reply?.potBenefits;
            if(state==null)Match3DFlow.Instance.ShowHomeFeatureNotice(a.Status);
        }else if(a)Match3DFlow.Instance.ShowHomeFeatureNotice(a.Status);
        busy=false;Render();
    }
    [UnityEngine.Scripting.Preserve] public void OnPotBenefits(string json){
        var result=JsonUtility.FromJson<Evidence>(json);
        if(result!=null&&result.requestId==sequence)evidence=result;
    }
}
public sealed partial class Match3DInvitations {
    public IEnumerator PotBenefitRequest(PotBenefits.Evidence data,string owner,Action<Reply> done){
        while(Busy||logging)yield return null;
        if(!Ready||State.inviteCode!=owner)yield break;
        Busy=true;
        try{
            yield return Request("pot-benefits",JsonUtility.ToJson(data),r=>{
                Apply(r);done(r);
                if(data.claim>=0&&r.potBenefits?.granted!=null&&Match3DFlow.Instance)
                    Match3DFlow.Instance.ShowReceivedTools(r.potBenefits.granted,"开心收下");
            });
        }finally{Busy=false;Changed?.Invoke();}
    }
}
