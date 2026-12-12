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
    public void BindPotExit(System.Action exit,bool replay=false){
        support.onClick.RemoveAllListeners();
        Match3DUIView.AddClickListener(support,exit);
        support.image.sprite=Resources.Load<Sprite>(replay?"Match3D/SettingsSkinPS/exit-game":"Match3D/SettingsSkinPS/image_btn_blue02");
        support.image.preserveAspect=true;
        if(!replay){
            var label=new GameObject("Pot Abandon Label",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(support.transform,false);
            label.rectTransform.sizeDelta=new Vector2(246,78);
            label.rectTransform.anchoredPosition=new Vector2(0,10);
            label.font=Match3DDefaultFont.Current;
            label.fontSize=44;
            label.alignment=TextAnchor.MiddleCenter;
            label.raycastTarget=false;
            label.text="放弃对局";
            label.color=Color.white;
            label.fontStyle=FontStyle.Bold;
        }
    }
    public void BindSupport(){
        support.onClick.RemoveAllListeners();
        AddMusicCredit();
        Match3DUIView.AddClickListener(support,Match3DCustomerService.Open);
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
