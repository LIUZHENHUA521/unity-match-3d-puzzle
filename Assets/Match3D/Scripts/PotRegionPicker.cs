using System;
using UnityEngine;
using UnityEngine.UI;

// Keeps the region dialog inside the card so closing the card also removes the picker.
public sealed class PotRegionPicker : MonoBehaviour {
    const float RowHeight=66, ListHeight=330;
    static readonly Color Ink=new Color32(29,100,169,255);
    static readonly Color Accent=new Color32(12,143,225,255);
    Match3DInvitations account;
    Action closed;
    Text preview;
    Button save,close;
    CanvasGroup options;
    ScrollRect provinces,cities;
    PotProvince selected;
    string city="",mode;

    public static PotRegionPicker Open(Transform parent,Match3DInvitations service,Action closed){
        var root=Rect(parent,"Pot Region",0,0,0,0);
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
        root.gameObject.AddComponent<Image>().color=Color.clear;
        var view=root.gameObject.AddComponent<PotRegionPicker>();
        view.account=service;view.closed=closed;
        view.Build();
        return view;
    }

    static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h){
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
        return r;
    }

    static Text Label(Transform parent,string value,float y,float width,int size,Color color){
        var label=Rect(parent,"Caption",0,y,width,size+12).gameObject.AddComponent<Text>();
        label.text=value;label.font=Match3DDefaultFont.Current;label.fontSize=size;
        label.fontStyle=FontStyle.Bold;label.color=color;label.alignment=TextAnchor.MiddleCenter;
        label.supportRichText=false;label.raycastTarget=false;
        label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=size;
        return label;
    }

    static Button Bind(RectTransform rect,Action action,string art=null){
        var image=rect.gameObject.AddComponent<Image>();
        if(art!=null)image.sprite=Resources.Load<Sprite>("Match3D/"+art);
        var button=rect.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        Match3DUIView.AddClickListener(button,action);
        return button;
    }

    static void Emphasize(Text text){
        Match3DDefaultFont.ApplyPotLabelStyle(text);
        text.GetComponent<Outline>().effectDistance=new Vector2(1.5f,-1.5f);
    }

    Button ActionButton(Transform parent,string title,float x,Action action,bool primary=false){
        var r=Rect(parent,title,x,-284,184,82);
        var button=Bind(r,action,"RewardSkinPS/image_btn_blue02");
        if(primary)Emphasize(Label(r,title,4,160,30,Color.white));
        else {
            button.image.color=new Color32(195,227,249,255);
            Label(r,title,4,160,25,Color.white);
        }
        return button;
    }

    void Build(){
        var design=Rect(transform,"Fit",0,0,720,850);
        gameObject.AddComponent<Match3DUIFitContent>().content=design;
        var panel=Rect(design,"Region panel",0,0,655,780);
        panel.gameObject.AddComponent<Image>().sprite=Resources.Load<Sprite>("Match3D/ProfileSkinPS/image_User_bg");
        Emphasize(Label(panel,"选择地区",310,380,42,Color.white));
        close=Bind(Rect(panel,"Cancel",303,310,81,81),Dismiss,"MailSkinPS/img_exit_x");
        preview=Label(panel,"正在加载地区…",225,540,28,Ink);
        options=Rect(panel,"Choices",0,0,600,720).gameObject.AddComponent<CanvasGroup>();
        provinces=Column(-146,265);cities=Column(136,285);
        Label(panel,"自动模式根据 IP 估算省市，可能有偏差。",-184,548,22,Ink);
        Label(panel,"仅保存地区和设置，不另存 IP。选“不显示”可清除地区。",-218,550,20,Ink);
        ActionButton(options.transform,"恢复自动",-190,()=>Choose("ip"));
        ActionButton(options.transform,"不显示",0,()=>Choose("hidden"));
        save=ActionButton(options.transform,"保存",190,Save,true);
        options.interactable=false;
        save.interactable=false;
    }

    ScrollRect Column(float x,float width){
        var viewport=Rect(options.transform,"Regions",x,18,width,ListHeight);
        viewport.gameObject.AddComponent<Image>().color=new Color(.97f,.99f,1);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport=viewport;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=RowHeight;
        scroll.content=Rect(viewport,"Rows",0,0,width,0);
        scroll.content.anchorMin=scroll.content.anchorMax=scroll.content.pivot=new Vector2(.5f,1);
        return scroll;
    }

    static void Row(ScrollRect scroll,string title,Action action){
        var content=scroll.content;
        var y=content.sizeDelta.y;
        var row=Rect(content,title,0,-y-RowHeight/2,content.sizeDelta.x,RowHeight-2);
        row.anchorMin=row.anchorMax=new Vector2(.5f,1);
        Bind(row,action);
        Label(row,title,0,content.sizeDelta.x-12,26,Ink);
        content.sizeDelta+=Vector2.up*RowHeight;
    }

    static void Highlight(ScrollRect scroll,string title,bool focus){
        foreach(RectTransform row in scroll.content){
            bool active=row.name==title;
            row.GetComponent<Image>().color=active?Accent:Color.white;
            row.GetComponentInChildren<Text>().color=active?Color.white:Ink;
            if(active&&focus){
                float max=Mathf.Max(0,scroll.content.sizeDelta.y-ListHeight);
                scroll.content.anchoredPosition=Vector2.up*Mathf.Clamp(-row.anchoredPosition.y-ListHeight/2,0,max);
            }
        }
    }

    void Start()=>account.LoadPotRegions(Populate);

    void Populate(PotProvince[] rows){
        if(!this||!isActiveAndEnabled)return;
        if(rows==null){preview.text="地区加载失败，请关闭后重试";return;}
        var current=account.State.potRegion;
        foreach(var row in rows){
            Row(provinces,row.province,()=>SelectProvince(row,""));
            if(row.province==current.province)selected=row;
        }
        options.interactable=true;
        if(selected==null)Label(cities.transform,"请先选择省份",0,256,24,Ink).name="Empty";
        if(selected!=null)SelectProvince(selected,current.city);
        Choose(current.source,true);
    }

    void SelectProvince(PotProvince province,string value){
        selected=province;city=value??"";
        provinces.StopMovement();
        var empty=cities.transform.Find("Empty");
        if(empty)empty.gameObject.SetActive(false);
        cities.StopMovement();
        var list=cities.content;
        for(int i=list.childCount-1;i>=0;i--){
            var old=list.GetChild(i);old.gameObject.SetActive(false);old.SetParent(transform,false);Destroy(old.gameObject);
        }
        list.anchoredPosition=Vector2.zero;list.sizeDelta=new Vector2(list.sizeDelta.x,0);
        Row(cities,ProvinceOnly(),()=>{city="";Choose("manual");});
        foreach(string name in province.cities)Row(cities,name,()=>{city=name;Choose("manual");});
        Choose("manual",true);
    }

    string ProvinceOnly()=>selected.cities.Length==0?selected.province:"仅显示省份";

    void Choose(string source,bool focus=false){
        mode=source;
        var current=account.State.potRegion;
        bool manual=mode=="manual";
        bool showSelection=manual||(focus&&mode=="ip"&&selected!=null);
        Highlight(provinces,showSelection?selected.province:null,focus);
        Highlight(cities,showSelection?(city==""?ProvinceOnly():city):null,focus);
        preview.text=manual?"已选  "+new PotRegion{province=selected.province,city=city}.Display:
            mode=="hidden"?"不显示地区，保存后清除已存地区":
            current.source=="ip"?"自动识别  "+current.Display:"保存后将根据 IP 自动识别";
        save.interactable=mode!=current.source||(manual&&(selected.province!=current.province||city!=current.city));
    }

    void Save(){
        options.interactable=close.interactable=false;
        preview.text="正在保存…";
        account.SavePotRegion(mode,mode=="manual"?selected.province:"",mode=="manual"?city:"",ok=>{
            if(!this||!isActiveAndEnabled)return;
            if(ok){Dismiss();return;}
            options.interactable=close.interactable=true;
            preview.text="保存失败，请稍后重试";
        });
    }
    void Dismiss(){
        gameObject.SetActive(false);Destroy(gameObject);
        closed();
    }
}
