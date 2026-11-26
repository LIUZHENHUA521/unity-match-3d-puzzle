using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class PotOperatorInbox : MonoBehaviour {
    [System.Serializable] class Visibility { public bool eligible; }
    Button entry;
    Match3DUIView home;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
    [DllImport("__Internal")] static extern void PotOperatorPanelOpen(string endpoint,string token);
#endif
    public void Configure(Match3DUIView view){home=view;StartCoroutine(Watch());}
    IEnumerator Watch(){
        while(true){
            var service=Match3DInvitations.Instance;
            if(!service || !service.Ready){if(entry)entry.gameObject.SetActive(false);yield return new WaitForSecondsRealtime(1);continue;}
            string token=service.RecordToken;
            using(var req=new UnityWebRequest(service.OperatorEndpoint+"/invites/operator-transfer","POST")){
                req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"operation\":\"visible\"}"));
                req.downloadHandler=new DownloadHandlerBuffer();req.timeout=10;
                req.SetRequestHeader("Content-Type","application/json");req.SetRequestHeader("Authorization","Bearer "+token);
                yield return req.SendWebRequest();
                bool eligible=false;
                if(req.responseCode==200 && service && token==service.RecordToken){
                    try{eligible=JsonUtility.FromJson<Visibility>(req.downloadHandler.text).eligible;}catch{}
                }
                if(req.responseCode==200 && service && token==service.RecordToken && !eligible && !entry)yield break;
                if(eligible && !entry)CreateEntry();
                if(entry)entry.gameObject.SetActive(eligible);
            }
            yield return new WaitForSecondsRealtime(30);
        }
    }
    void CreateEntry(){
        var panel=new GameObject("PotOperatorInboxButton",typeof(RectTransform),typeof(Image),typeof(Button));
        var rect=(RectTransform)panel.transform;rect.SetParent(home.Get<RectTransform>("Safe content"),false);
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(16,-190);rect.sizeDelta=new Vector2(146,46);
        panel.GetComponent<Image>().color=new Color(.11f,.34f,.25f,.94f);
        var label=new GameObject("Label",typeof(RectTransform),typeof(Text));var child=(RectTransform)label.transform;
        child.SetParent(rect,false);child.anchorMin=Vector2.zero;child.anchorMax=Vector2.one;child.offsetMin=child.offsetMax=Vector2.zero;
        var text=label.GetComponent<Text>();text.font=home.GetComponentInChildren<Text>(true).font;text.fontSize=22;text.text="我的待收款";text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
        entry=panel.GetComponent<Button>();Match3DUIView.AddClickListener(entry,()=>{
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
            var service=Match3DInvitations.Instance;if(service && service.Ready)PotOperatorPanelOpen(service.OperatorEndpoint,service.RecordToken);
#endif
        });
    }
}
