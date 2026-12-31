using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class JudgmentBurst : MaskableGraphic
{
    float progress;
    bool miss;

    public void Draw(float t, bool missed)
    {
        miss = missed;
        progress = Mathf.Clamp01(t / (miss ? .46f : .72f));
        enabled = progress < 1;
        if (enabled) SetVerticesDirty();
    }

    static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float remaining = 1 - progress;
        float ease = 1 - remaining * remaining;
        float radius = miss ? 47 - 14 * ease : 44 + 32 * ease;
        Color tint = color;
        tint.a = remaining * (miss ? .45f : .9f);
        const int steps = 48;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 dir = Direction(i * (2 * Mathf.PI / steps));
            mesh.AddVert(dir * radius, tint, Vector2.zero);
            mesh.AddVert(dir * (radius - 5 * remaining), tint, Vector2.zero);
            if (i == 0) continue;
            int n = i * 2;
            mesh.AddTriangle(n - 2, n - 1, n);
            mesh.AddTriangle(n, n - 1, n + 1);
        }

        if (miss) return;
        tint = Color.Lerp(color, Color.white, .4f);
        tint.a = Mathf.Min(1, remaining * 1.6f);
        // Leave the upper sector clear for the floating label.
        for (int i = 0; i < 12; i++)
        {
            if (i == 3) continue;
            var dir = Direction(i * Mathf.PI / 6);
            bool star = i % 3 == 1;
            var center = dir * (46 + ease * (star ? 62 : 54));
            if (star)
            {
                Diamond(mesh, center, Vector2.up, 16 * remaining, 4 * remaining, tint);
                Diamond(mesh, center, Vector2.right, 12 * remaining, 4 * remaining, tint);
            }
            else
                Diamond(mesh, center, dir, 18 * remaining, 4 * remaining, tint);
        }
    }

    static void Diamond(VertexHelper mesh, Vector2 center, Vector2 axis, float length,
        float width, Color32 tint)
    {
        var across = new Vector2(-axis.y, axis.x) * width;
        int n = mesh.currentVertCount;
        mesh.AddVert(center + axis * length, tint, Vector2.zero);
        mesh.AddVert(center - across, tint, Vector2.zero);
        mesh.AddVert(center - axis * length, tint, Vector2.zero);
        mesh.AddVert(center + across, tint, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }
}
