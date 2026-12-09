using UnityEngine;

// The diploma fills the available width. Animation owns the child, layout owns its parent.
public sealed class PotCertificateLayout : MonoBehaviour {
    public RectTransform diploma,actions;
    bool collection;
    public void FitCollection(){collection=true;Fit();}
    public void Fit(){
        var size=((RectTransform)transform).rect.size;if(size.x<=0||size.y<=0)return;
        float scale=size.x/590f,height=431*scale;
        if(collection){
            float actionScale=Mathf.Min(1,size.x/620f,size.y/320f);
            scale=Mathf.Min(scale,Mathf.Max(.01f,(size.y-160*actionScale)/431f));
            height=431*scale;
            diploma.localScale=Vector3.one*scale;
            diploma.anchoredPosition=new Vector2(0,72*actionScale);
            actions.localScale=Vector3.one*actionScale;
            actions.anchoredPosition=new Vector2(0,-height*.5f-12*actionScale);
            return;
        }
        const float center=0;
        diploma.localScale=Vector3.one*scale;diploma.anchoredPosition=new Vector2(0,center);
        // Keep the main button on screen without shrinking the diploma on tablets.
        float buttonScale=Mathf.Min(1,size.x/720f);
        actions.localScale=Vector3.one*buttonScale;
        actions.anchoredPosition=new Vector2(0,Mathf.Max(-size.y*.5f+110,center-height*.5f-115));
    }
    void LateUpdate(){Fit();}
}
