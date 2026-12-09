using UnityEngine;
using UnityEngine.UI;

// Align visible glyphs using the rendered mesh so system font metrics do not shift the caption.
public sealed class PotButtonCaptionCenter : BaseMeshEffect {
    public override void ModifyMesh(VertexHelper vertices) {
        if (!IsActive() || vertices.currentVertCount == 0) return;
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        var vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++) {
            vertices.PopulateUIVertex(ref vertex, i);
            min = Mathf.Min(min, vertex.position.y);
            max = Mathf.Max(max, vertex.position.y);
        }
        float offset = graphic.rectTransform.rect.center.y - (min + max) * .5f;
        for (int i = 0; i < vertices.currentVertCount; i++) {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.position.y += offset;
            vertices.SetUIVertex(vertex, i);
        }
    }
}
