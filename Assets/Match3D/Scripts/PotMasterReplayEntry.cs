using UnityEngine;
using UnityEngine.UI;

public sealed class PotMasterReplayEntry : MonoBehaviour {
    // Retry and Continue have extra shadow padding on the right. Their visible
    // frames are centered six pixels left of the 282px sprite midpoint.
    const float ResultButtonFaceOffsetX=-6;

    public void Configure(Match3DFlow flow, Match3DResultView result, string tier){
        var continuation=(RectTransform)result.secondary.transform;
        var button=Instantiate(result.secondary,continuation.parent,false);
        button.name="Pot master replay entry";
        button.onClick=new Button.ButtonClickedEvent();

        var image=(Image)button.targetGraphic;
        image.sprite=Resources.Load<Sprite>("Match3D/SignInSkinPS/image_btn_red02");
        image.preserveAspect=false;
        var rect=(RectTransform)button.transform;
        rect.sizeDelta=new Vector2(image.sprite.rect.width,continuation.sizeDelta.y);
        rect.anchoredPosition=continuation.anchoredPosition+new Vector2(ResultButtonFaceOffsetX,-130);

        var size=rect.sizeDelta;
        PotMasterReplayView.Art(rect,"大神回放","pot-failure-replay-label",0,0,size.x,size.y);

        // Let the fitted region include the new bottom button on short screens.
        var layout=result.GetComponent<Match3DUIFitContent>().content;
        layout.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,2*(-rect.anchoredPosition.y+size.y*.5f+8));
        Match3DUIView.AddClickListener(button,()=>flow.ShowPotClearanceReplays(tier,showTabs:false,failure:result));
    }
}
