using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
internal sealed class BeatmapTimeline : MaskableGraphic, IPointerDownHandler, IDragHandler
{
    const float Overview = 26f;
    const float Lane = 67f;
    const float Radius = 10f;
    BeatmapEditor editor;
    float dragStart, dragSpan;

    float Beat => 60f / Mathf.Max(1f, editor.Map.bpm);
    float Span => Beat * 8;

    public void Bind(BeatmapEditor owner)
    {
        editor = owner;
        raycastTarget = true;
        Refresh();
    }

    public void Refresh() => SetVerticesDirty();

    public void OnPointerDown(PointerEventData e)
    {
        if (editor == null || editor.Map == null || e.button != PointerEventData.InputButton.Left ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position,
                e.pressEventCamera, out var point)) return;

        var rect = rectTransform.rect;
        point -= rect.min;
        bool overview = point.y <= Overview;
        // Freeze the scale through the drag, even as the playhead recenters the view.
        dragSpan = overview ? editor.Length : Span;
        dragStart = overview ? 0 : editor.TimeSeconds - dragSpan / 2;
        if (!overview && Mathf.Abs(point.y - Lane) <= Radius + 6)
        {
            int hit = -1;
            float distance = Radius + 6;
            for (int i = 0; i < editor.Map.notes.Count; i++)
            {
                var note = editor.Map.notes[i];
                float x = (note.time - dragStart) * rect.width / dragSpan;
                if (x > point.x + distance) break;
                float end = x + note.ReservedTime * rect.width / dragSpan;
                float dx = Mathf.Abs(point.x - Mathf.Clamp(point.x, x, end));
                if (dx >= distance) continue;
                hit = i;
                distance = dx;
            }
            if (hit >= 0)
            {
                editor.Select(hit);
                return;
            }
        }
        Scrub(point.x);
    }

    public void OnDrag(PointerEventData e)
    {
        if (editor != null && e.button == PointerEventData.InputButton.Left &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position,
                e.pressEventCamera, out var point))
            Scrub(point.x - rectTransform.rect.xMin);
    }

    void Scrub(float x)
    {
        float time = dragStart + dragSpan * Mathf.Clamp01(x / rectTransform.rect.width);
        editor.Seek(Mathf.Clamp(time, 0, editor.Length));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (editor == null || editor.Map == null || editor.Length <= 0) return;
        var rect = rectTransform.rect;
        float w = rect.width, h = rect.height;
        float now = editor.TimeSeconds, span = Span, start = now - span / 2;
        float scale = w / span, overviewScale = w / editor.Length;

        void Box(float left, float bottom, float right, float top, Color32 tint)
        {
            left = Mathf.Max(0, left);
            right = Mathf.Min(w, right);
            if (right <= left) return;
            int v = mesh.currentVertCount;
            mesh.AddVert(new Vector3(rect.xMin + left, rect.yMin + bottom), tint, Vector2.zero);
            mesh.AddVert(new Vector3(rect.xMin + left, rect.yMin + top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(rect.xMin + right, rect.yMin + top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(rect.xMin + right, rect.yMin + bottom), tint, Vector2.zero);
            mesh.AddTriangle(v, v + 1, v + 2);
            mesh.AddTriangle(v, v + 2, v + 3);
        }

        void Dot(float x, float size, Color32 tint, bool diamond = false)
        {
            if (x < size || x > w - size) return;
            int v = mesh.currentVertCount;
            int n = diamond ? 4 : 20;
            for (int i = 0; i < n; i++)
            {
                float a = i * (2 * Mathf.PI / n);
                mesh.AddVert(new Vector3(rect.xMin + x + size * Mathf.Cos(a),
                    rect.yMin + Lane + size * Mathf.Sin(a)), tint, Vector2.zero);
                if (i > 1) mesh.AddTriangle(v, v + i, v + i - 1);
            }
        }

        Box(0, 0, w, h, GosuPalette.Night);
        Box(-start * scale, Overview, (editor.Length - start) * scale, h, GosuPalette.Ink);
        Box(0, Lane - 1, w, Lane + 1, new Color32(72, 49, 98, 255));
        float beat = Beat;
        int subdivisions = editor.Step > 0 ? Mathf.Clamp(Mathf.RoundToInt(beat / editor.Step), 1, 16) : 1;
        float grid = beat / subdivisions;
        float offset = editor.Map.offset;
        int first = Mathf.CeilToInt((Mathf.Max(0, start) - offset) / grid);
        int last = Mathf.FloorToInt((Mathf.Min(editor.Length, start + span) - offset) / grid);
        for (int i = first; i <= last; i++)
        {
            float x = (offset + i * grid - start) * scale;
            bool whole = i % subdivisions == 0;
            bool bar = i % (subdivisions * 4) == 0;
            float length = bar ? 22 : whole ? 14 : 7;
            if (whole) Box(x - 1, Overview, x + 1, h, new Color32(182, 136, 255, 40));
            Box(x - 1, h - length, x + 1, h,
                bar ? GosuPalette.Gold : whole ? GosuPalette.Lilac : new Color32(114, 88, 146, 255));
        }

        Box(0, 4, w, Overview - 4, new Color32(53, 34, 79, 255));
        Box(start * overviewScale, 4, (start + span) * overviewScale, Overview - 4,
            new Color32(127, 89, 169, 255));
        Box(w / 2 - 1, Overview, w / 2 + 1, h, GosuPalette.Gold);
        float previous = -2;
        var notes = editor.Map.notes;
        for (int i = 0; i < notes.Count && mesh.currentVertCount < 64000; i++)
        {
            var note = notes[i];
            bool selected = i == editor.Selected;
            var tint = note.fake ? GosuPalette.Rose : GosuPalette.Lilac;
            float p = note.time * overviewScale;
            // Merge dense markers in the overview to keep the canvas mesh bounded.
            if (p - previous >= 2)
            {
                Box(p, 7, p + 1.5f, Overview - 7, tint);
                previous = p;
            }
            float x = (note.time - start) * scale;
            float end = x + note.ReservedTime * scale;
            if (end < 0 || x > w) continue;
            if (note.duration > 0)
            {
                Box(x, Lane - 4, end, Lane + 4, selected ? GosuPalette.Gold : tint);
                Dot(end, 7, selected ? GosuPalette.Gold : tint);
                Dot(end, 4, GosuPalette.Night);
            }
            if (selected) Dot(x, Radius + 5, GosuPalette.Gold, note.fake);
            Dot(x, Radius + 2, GosuPalette.Night, note.fake);
            Dot(x, Radius, tint, note.fake);
            Dot(x, 4, GosuPalette.Ink, note.fake);
        }
        float cursor = now * overviewScale;
        Box(cursor - 2, 1, cursor + 2, Overview - 1, GosuPalette.Gold);
    }
}
