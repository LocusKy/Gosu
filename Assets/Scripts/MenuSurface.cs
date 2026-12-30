using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class MenuSurface : MaskableGraphic
{
    bool primary;

    public void Init(bool isPrimary)
    {
        primary = isPrimary;
        raycastTarget = true;
        SetHighlight(false);
    }

    public void SetHighlight(bool active)
    {
        if (primary)
            color = active ? new Color32(155, 255, 225, 255) : new Color32(127, 255, 212, 255);
        else
            color = active ? new Color32(48, 77, 89, 255) : new Color32(31, 44, 64, 225);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (primary) Capsule(mesh, -6, new Color32(44, 150, 131, 255));
        Capsule(mesh, 0, color);
    }

    void Capsule(VertexHelper mesh, float y, Color32 tint)
    {
        var rect = rectTransform.rect;
        float radius = rect.height / 2;
        float offset = rect.width / 2 - radius;
        int center = mesh.currentVertCount;
        mesh.AddVert(new Vector3(0, y), tint, Vector2.zero);
        const int steps = 32;
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * (side - .5f + i / (float)steps);
                float x = (side == 0 ? offset : -offset) + radius * Mathf.Cos(angle);
                int next = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x, y + radius * Mathf.Sin(angle)), tint, Vector2.zero);
                if (next > center + 1) mesh.AddTriangle(center, next, next - 1);
            }
        }
        mesh.AddTriangle(center, center + 1, mesh.currentVertCount - 1);
    }
}
