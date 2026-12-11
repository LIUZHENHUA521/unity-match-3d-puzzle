using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class PotCertificateMask : MaskableGraphic {
    const float CornerRadius = 28;
    const int CornerSegments = 8;

    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        var bounds = rectTransform.rect;
        float radius = Mathf.Min(CornerRadius, bounds.width * .5f, bounds.height * .5f);
        mesh.AddVert(bounds.center, color, Vector2.zero);
        AddCorner(mesh, new Vector2(bounds.xMax - radius, bounds.yMin + radius), radius, -90);
        AddCorner(mesh, new Vector2(bounds.xMax - radius, bounds.yMax - radius), radius, 0);
        AddCorner(mesh, new Vector2(bounds.xMin + radius, bounds.yMax - radius), radius, 90);
        AddCorner(mesh, new Vector2(bounds.xMin + radius, bounds.yMin + radius), radius, 180);
        for (int vertex = 1; vertex < mesh.currentVertCount - 1; vertex++) {
            mesh.AddTriangle(0, vertex + 1, vertex);
        }
        mesh.AddTriangle(0, 1, mesh.currentVertCount - 1);
    }

    void AddCorner(VertexHelper mesh, Vector2 center, float radius, float startDegrees) {
        for (int segment = 0; segment <= CornerSegments; segment++) {
            float angle = (startDegrees + 90f * segment / CornerSegments) * Mathf.Deg2Rad;
            var position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            mesh.AddVert(position, color, Vector2.zero);
        }
    }
}
