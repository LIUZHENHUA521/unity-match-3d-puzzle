using UnityEngine;

// Fit a complete dialog/page on shorter displays without rewriting authored controls.
[RequireComponent(typeof(RectTransform))]
public sealed class Match3DUIFitContent : MonoBehaviour {
    public RectTransform content;
    public RectTransform bounds;
    public void Fit(){
        if(!content)return;
        var available=(bounds?bounds:(RectTransform)transform).rect.size;
        var design=content.rect.size;
        if(design.x<=0 || design.y<=0)return;
        float scale=Mathf.Min(1,Mathf.Min(available.x/design.x,available.y/design.y));
        content.localScale=Vector3.one*Mathf.Max(.001f,scale);
    }
    void LateUpdate(){Fit();}
}
