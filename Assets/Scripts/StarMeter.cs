using UnityEngine;
using UnityEngine.UI;

// Draw the stars directly so their shape and fill don't depend on a font glyph.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class StarMeter : MaskableGraphic
{
    const int Maximum = ChartRating.Maximum;
    float rating;

    internal void Show(float value)
    {
        raycastTarget = false;
        rating = Mathf.Clamp(value, 0, Maximum);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float pitch = r.width / Maximum;
        float radius = Mathf.Min(pitch * .46f, r.height * .5f);
        for (int i = 0; i < Maximum; i++)
        {
            Vector2 center = new Vector2(r.xMin + (i + .5f) * pitch, r.center.y);
            float fill = Mathf.Clamp01(rating - i);
            int start = mesh.currentVertCount;
            mesh.AddVert(center, Tint(fill, 0), Vector2.zero);
            for (int j = 0; j <= 10; j++)
            {
                float angle = j * Mathf.PI / 5;
                Vector2 dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (j % 2 == 0 ? 1f : .48f);
                mesh.AddVert(center + radius * dir, Tint(fill, dir.x), Vector2.zero);
                if (j > 0) mesh.AddTriangle(start, start + j, start + j + 1);
            }
        }
    }

    static Color32 Tint(float fill, float x)
    {
        var empty = new Color32(98, 76, 126, 255);
        if (fill <= 0) return empty;
        if (fill >= 1) return GosuPalette.Gold;
        return Color.Lerp(empty, GosuPalette.Gold, Mathf.Clamp01(2 * fill - .5f - x));
    }
}
