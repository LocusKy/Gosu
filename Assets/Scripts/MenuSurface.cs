using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class MenuSurface : MaskableGraphic
{
    bool primary, outlined;

    public void Init(bool isPrimary)
    {
        primary = isPrimary;
        raycastTarget = true;
        SetHighlight(false);
    }

    public void SetHighlight(bool active, bool focus = false)
    {
        if (focus != outlined)
        {
            outlined = focus;
            SetVerticesDirty();
        }
        if (primary)
            color = active ? new Color32(235, 217, 255, 255) : GosuPalette.Lilac;
        else
            color = active ? new Color32(85, 59, 114, 255) : new Color32(49, 34, 72, 225);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (outlined) Capsule(mesh, primary ? -3 : 0, GosuPalette.Gold, primary ? 6 : 3);
        if (primary) Capsule(mesh, -6, new Color32(122, 76, 182, 255));
        Capsule(mesh, 0, color);
    }

    void Capsule(VertexHelper mesh, float y, Color32 tint, float border = 0)
    {
        var rect = rectTransform.rect;
        float radius = rect.height / 2 + border;
        float offset = rect.width / 2 + border - radius;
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
