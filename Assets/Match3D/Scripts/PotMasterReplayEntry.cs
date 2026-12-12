using UnityEngine;
using UnityEngine.UI;

public sealed class PotMasterReplayEntry : MonoBehaviour {
    public void Configure(Match3DFlow flow, Match3DResultView result, string tier){
        var continuation=(RectTransform)result.secondary.transform;
        var button=Instantiate(result.secondary,continuation.parent,false);
        button.name="Pot master replay entry";
        button.onClick=new Button.ButtonClickedEvent();

        var image=(Image)button.targetGraphic;
        image.sprite=Resources.Load<Sprite>("Match3D/SignInSkinPS/image_btn_red02");
        image.preserveAspect=true;
        var rect=(RectTransform)button.transform;
        rect.anchoredPosition=continuation.anchoredPosition-new Vector2(0,130);

        var size=rect.sizeDelta;
        PotMasterReplayView.Art(rect,"大神回放","pot-failure-replay-label",0,0,size.x,size.y);

        // Let the fitted region include the new bottom button on short screens.
        var layout=result.GetComponent<Match3DUIFitContent>().content;
        layout.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,2*(-rect.anchoredPosition.y+size.y*.5f+8));
        Match3DUIView.AddClickListener(button,()=>flow.ShowPotClearanceReplays(tier,showTabs:false,failure:result));
    }
}
