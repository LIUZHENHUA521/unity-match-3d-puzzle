using UnityEngine;
using UnityEngine.UI;

// Keep the button artwork and replace its reward row after graduation.
public sealed class PotHomeReplayButton {
    const string ArtRoot="Match3D/PotHomeReplaySkin/PotHome";
    readonly Image elementaryCard,packet,reward;
    readonly Sprite elementaryNormal,elementaryGraduated;
    readonly Text caption;

    public PotHomeReplayButton(Button target,string tier){
        var root=(RectTransform)target.transform;
        bool elementary=tier=="elementary",elite=tier=="elite";
        if(elementary){
            elementaryCard=target.image;
            elementaryNormal=elementaryCard.sprite;
            elementaryGraduated=Resources.Load<Sprite>(ArtRoot+"ElementaryGraduated");
            if(!elementaryGraduated)throw new System.InvalidOperationException("Missing graduated elementary home art");
        }else{
            foreach(Transform child in root)child.gameObject.SetActive(false);
            target.image.color=Color.clear;
            string art=elite?"Elite":"Bachelor";
            target.targetGraphic=Layer(root,art+"Base",0,elite?2:0);
            Layer(root,art+"Title",elite?97:94,elite?0:2);
            packet=Layer(root,art+"Packet",elite?30:31,elite?90:87);
            reward=Layer(root,art+"Reward",elite?75:76,elite?91:90);
        }

        var rect=new GameObject("Pot replay caption",typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(root,false);
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);
        rect.anchoredPosition=new Vector2(-5,elementary?-84:-83);
        rect.sizeDelta=new Vector2(root.rect.width-60,62);
        caption=rect.gameObject.AddComponent<Text>();
        caption.font=Match3DDefaultFont.Current;
        caption.fontStyle=FontStyle.Bold;
        caption.fontSize=27;
        caption.alignment=TextAnchor.MiddleCenter;
        caption.raycastTarget=false;
        caption.color=new Color32(255,251,150,255);
        caption.text="今日已毕业 ｜ 查看回放";
        var stroke=rect.gameObject.AddComponent<Match3DTextStroke>();
        stroke.radius=3;
        stroke.color=elementary?new Color32(5,108,56,255):elite?new Color32(181,61,45,255):new Color32(7,92,171,255);
        Render(false);
    }

    static Image Layer(RectTransform parent,string part,float x,float y){
        var sprite=Resources.Load<Sprite>(ArtRoot+part);
        if(!sprite)throw new System.InvalidOperationException("Missing pot home art: "+part);
        var rect=new GameObject("Pot home "+part,typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=new Vector2(x,-y);
        rect.sizeDelta=sprite.rect.size;
        var image=rect.GetComponent<Image>();
        image.sprite=sprite;
        image.raycastTarget=false;
        return image;
    }

    public void Render(bool won){
        if(elementaryCard)elementaryCard.sprite=won?elementaryGraduated:elementaryNormal;
        else{
            packet.gameObject.SetActive(!won);
            reward.gameObject.SetActive(!won);
        }
        caption.gameObject.SetActive(won);
    }
}
