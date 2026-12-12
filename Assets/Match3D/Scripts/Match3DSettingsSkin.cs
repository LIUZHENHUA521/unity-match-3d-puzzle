using UnityEngine;
using UnityEngine.UI;

// The editable checkmarks reflect the persisted settings, not the PSD's sample state.
public sealed class Match3DSettingsSkin : MonoBehaviour {
    public GameObject musicMark, effectsMark, vibrationMark;
    public Button support;
    public Text supportStatus;
    public void SetState(string key,bool enabled){
        var mark=key=="Music"?musicMark:key=="Effects"?effectsMark:vibrationMark;
        if(mark)mark.SetActive(enabled);
    }
    public void BindSupport(bool ingame=false,System.Action exit=null){
        support.onClick.RemoveAllListeners();
        if(ingame){
            support.image.sprite=Resources.Load<Sprite>("Match3D/SettingsSkinPS/exit-game");
            support.image.preserveAspect=true;
            support.onClick.AddListener(()=>{Match3DFlow.Instance.HomeClick();if(exit!=null)exit();else Match3DFlow.Instance.Home();});
            return;
        }
        AddMusicCredit();
        support.onClick.AddListener(()=>{
            Match3DFlow.Instance.HomeClick();
            Match3DCustomerService.Open();
        });
    }
    void AddMusicCredit(){
        var label=new GameObject("Pot Music Credit",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        var rect=label.rectTransform;
        rect.SetParent(support.transform.parent,false);
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);
        rect.anchoredPosition=new Vector2(0,-1060);
        rect.sizeDelta=new Vector2(660,90);
        label.font=Match3DDefaultFont.Current;
        label.fontSize=20;
        label.alignment=TextAnchor.MiddleCenter;
        label.raycastTarget=false;
        label.text="Carefree · Kevin MacLeod (incompetech.com)\nCC BY 4.0 · https://creativecommons.org/licenses/by/4.0/";
    }
}
