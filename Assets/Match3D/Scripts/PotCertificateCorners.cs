using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class PotCertificateCorners : BaseMeshEffect {
    const float CornerRadius = 28;
    const int CornerSegments = 8;

    // The diploma artwork is a simple Image quad. Shape it directly so the corners
    // also render on targets that do not provide a stencil buffer.
    public override void ModifyMesh(VertexHelper mesh) {
        if (!IsActive() || mesh.currentVertCount != 4) return;

        var bottomLeft = new UIVertex();
        var topRight = new UIVertex();
        mesh.PopulateUIVertex(ref bottomLeft, 0);
        mesh.PopulateUIVertex(ref topRight, 2);
        var bounds = Rect.MinMaxRect(bottomLeft.position.x, bottomLeft.position.y,
            topRight.position.x, topRight.position.y);
        float radius = Mathf.Min(CornerRadius, Mathf.Min(bounds.width, bounds.height) * .5f);
        if (radius <= 0) return;

        mesh.Clear();
        AddVertex(bounds.center);
        AddCorner(new Vector2(bounds.xMax - radius, bounds.yMin + radius), -90);
        AddCorner(new Vector2(bounds.xMax - radius, bounds.yMax - radius), 0);
        AddCorner(new Vector2(bounds.xMin + radius, bounds.yMax - radius), 90);
        AddCorner(new Vector2(bounds.xMin + radius, bounds.yMin + radius), 180);
        for (int vertex = 1; vertex < mesh.currentVertCount - 1; vertex++) {
            mesh.AddTriangle(0, vertex + 1, vertex);
        }
        mesh.AddTriangle(0, 1, mesh.currentVertCount - 1);

        void AddCorner(Vector2 center, float startDegrees) {
            for (int segment = 0; segment <= CornerSegments; segment++) {
                float angle = (startDegrees + 90f * segment / CornerSegments) * Mathf.Deg2Rad;
                AddVertex(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        void AddVertex(Vector2 position) {
            float x = (position.x - bounds.xMin) / bounds.width;
            float y = (position.y - bounds.yMin) / bounds.height;
            var vertex = bottomLeft;
            vertex.position = new Vector3(position.x, position.y, bottomLeft.position.z);
            vertex.uv0.x = Mathf.Lerp(bottomLeft.uv0.x, topRight.uv0.x, x);
            vertex.uv0.y = Mathf.Lerp(bottomLeft.uv0.y, topRight.uv0.y, y);
            mesh.AddVert(vertex);
        }
    }
}
