using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Draw in the same world coordinates as ChartPlacement. The margin leaves
// room for the hit circle even at the outermost legal position.
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
internal sealed class BeatmapField : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    const float X = 5.55f, Bottom = -2.55f, Top = 2.96f;
    enum Handle { Head, Tail, Rail }

    BeatmapEditor editor;
    readonly List<int> visible = new();
    int index, pointer;
    Handle handle;
    bool pressed, moved;
    Vector2 start;
    SongChart.Item original, draft;

    float Scale => Mathf.Min(rectTransform.rect.width / (2 * X + 2.1f),
                             rectTransform.rect.height / (Top - Bottom + 2.1f));
    Vector2 Origin => rectTransform.rect.center - Vector2.up * ((Top + Bottom) * .5f * Scale);
    float Approach => .8f * Mathf.Lerp(1.07f, .93f, Mathf.InverseLerp(90, 190, editor.Map.bpm));

    public void Bind(BeatmapEditor owner)
    {
        editor = owner;
        raycastTarget = true;
        pressed = false;
        Refresh();
    }

    public void Refresh() => SetVerticesDirty();

    protected override void OnDisable()
    {
        pressed = false;
        base.OnDisable();
    }

    Vector2 Position(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var p);
        p = (p - Origin) / Scale;
        return new Vector2(Mathf.Clamp(p.x, -X, X), Mathf.Clamp(p.y, Bottom, Top));
    }

    void Gather()
    {
        visible.Clear();
        var notes = editor.Map.notes;
        float now = editor.TimeSeconds, until = now + Approach;
        // Bound mesh size even for hand-edited files with hundreds of stacked notes.
        for (int i = 0; i < notes.Count && notes[i].time <= until && visible.Count < 48; i++)
        {
            var n = notes[i];
            if (n.time + n.ReservedTime + Note.LateWindow >= now && i != editor.Selected)
                visible.Add(i);
        }
        int selected = editor.Selected;
        if (selected < 0 || selected >= notes.Count) return;
        var item = notes[selected];
        if (item.time <= until && item.time + item.ReservedTime + Note.LateWindow >= now)
            visible.Insert(0, selected);
    }

    int Pick(Vector2 p)
    {
        Gather();
        float radius = Note.HitRadius;
        int rail = -1;
        foreach (int i in visible)
        {
            var item = editor.Map.notes[i];
            float head = Vector2.Distance(p, item.head), tail = Vector2.Distance(p, item.tail);
            if (item.duration > 0 && tail < head && tail <= radius) { handle = Handle.Tail; return i; }
            if (head <= radius) { handle = Handle.Head; return i; }
            if (rail < 0 && item.duration > 0 &&
                SliderPath.DistanceSquared(item.head, item.tail, p) <= radius * radius * .6f) rail = i;
        }
        handle = Handle.Rail;
        return rail;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (editor == null || editor.Map == null || pressed || e.button == PointerEventData.InputButton.Middle) return;
        start = Position(e);
        index = Pick(start);
        if (e.button == PointerEventData.InputButton.Right)
        {
            if (index >= 0) editor.Delete(index);
            return;
        }
        pressed = true;
        moved = false;
        pointer = e.pointerId;
        if (index >= 0)
        {
            original = draft = editor.Map.notes[index];
            editor.Select(index);
        }
        else
        {
            bool slider = editor.Tool == 1;
            handle = slider ? Handle.Tail : Handle.Head;
            draft = new SongChart.Item {
                time = editor.TimeSeconds, head = start, fake = editor.Tool == 2,
                tail = slider ? start + Vector2.right * (start.x > 0 ? -1.8f : 1.8f) : start,
                duration = slider ? Mathf.Min(60f / editor.Map.bpm, editor.Length - editor.TimeSeconds) : 0
            };
            original = draft;
        }
        Refresh();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!pressed || pointer != e.pointerId) return;
        Vector2 p = Position(e);
        if (handle == Handle.Rail)
        {
            Vector2 min = Vector2.Min(original.head, original.tail), max = Vector2.Max(original.head, original.tail);
            Vector2 delta = p - start;
            delta.x = Mathf.Clamp(delta.x, -X - min.x, X - max.x);
            delta.y = Mathf.Clamp(delta.y, Bottom - min.y, Top - max.y);
            Vector2 Clamp(Vector2 v) => new Vector2(Mathf.Clamp(v.x, -X, X), Mathf.Clamp(v.y, Bottom, Top));
            draft.head = Clamp(original.head + delta);
            draft.tail = Clamp(original.tail + delta);
        }
        else if (draft.duration <= 0) draft.head = draft.tail = p;
        else if (handle == Handle.Tail && Vector2.Distance(p, draft.head) >= 1.1f) draft.tail = p;
        else if (handle == Handle.Head && Vector2.Distance(p, draft.tail) >= 1.1f) draft.head = p;
        moved = draft.head != original.head || draft.tail != original.tail;
        Refresh();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!pressed || pointer != e.pointerId) return;
        pressed = false;
        // A whole drag is one undo operation. Ignore stale indices after Undo.
        if (index < 0 || (moved && index < editor.Map.notes.Count && original.Equals(editor.Map.notes[index])))
            editor.Put(index, draft);
        Refresh();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (editor == null || editor.Map == null) return;
        float s = Scale;
        Vector2 o = Origin;
        Rect box = rectTransform.rect;
        Line(mesh, box.center - Vector2.right * box.width * .5f, box.center + Vector2.right * box.width * .5f,
            box.height, new Color32(15, 9, 26, 220));
        Color32 grid = new Color32(209, 171, 255, 33);
        for (int i = -5; i <= 5; i++)
            Line(mesh, o + new Vector2(i, Bottom) * s, o + new Vector2(i, Top) * s, i == 0 ? 2 : 1, grid);
        for (int i = -2; i <= 2; i++)
            Line(mesh, o + new Vector2(-X, i) * s, o + new Vector2(X, i) * s, i == 0 ? 2 : 1, grid);
        for (int i = -1; i <= 1; i += 2)
        {
            float y = i == 1 ? Top : Bottom;
            Vector2 corner = o + new Vector2(i * X, y) * s;
            Line(mesh, corner, corner - Vector2.right * i * 18, 2, GosuPalette.Gold);
            Line(mesh, corner, corner - Vector2.up * i * 18, 2, GosuPalette.Gold);
        }
        Gather();
        for (int i = visible.Count - 1; i >= 0; i--)
        {
            int id = visible[i];
            if (pressed && id == index) continue;
            DrawNote(mesh, editor.Map.notes[id], !pressed && id == editor.Selected, o, s);
        }
        if (pressed) DrawNote(mesh, draft, true, o, s);
    }

    void DrawNote(VertexHelper mesh, SongChart.Item item, bool selected, Vector2 origin, float scale)
    {
        Vector2 a = origin + item.head * scale, b = origin + item.tail * scale;
        float r = Note.HitRadius * scale;
        Color32 face = item.fake ? GosuPalette.Rose : GosuPalette.Lilac;
        if (item.duration > 0)
        {
            Line(mesh, a, b, 1.46f * r, selected ? GosuPalette.Gold : face);
            Line(mesh, a, b, 1.32f * r, new Color32(91, 48, 147, 255));
            Line(mesh, a, b, 2, GosuPalette.Gold);
            Circle(mesh, b, .75f * r, 0, GosuPalette.Gold);
            Circle(mesh, b, .65f * r, 0, GosuPalette.Ink);
            Circle(mesh, b, .28f * r, .18f * r, GosuPalette.Gold);
        }
        float lead = Mathf.Clamp01((item.time - editor.TimeSeconds) / Approach);
        if (lead > 0) Circle(mesh, a, r + 3 + lead * .52f * r, r + 1 + lead * .52f * r, face);
        if (selected) Circle(mesh, a, r + 7, r + 4, GosuPalette.Gold);
        Circle(mesh, a, r, 0, Color.white);
        Circle(mesh, a, r - 2, 0, GosuPalette.Ink);
        Circle(mesh, a, r - 5, 0, face);
        if (item.fake)
        {
            Vector2 d = new Vector2(.31f, .31f) * r;
            Line(mesh, a - d, a + d, r * .17f, GosuPalette.Ink);
            d.x = -d.x;
            Line(mesh, a - d, a + d, r * .17f, GosuPalette.Ink);
        }
        else
        {
            Star(mesh, a, r * .52f, GosuPalette.Gold);
            Star(mesh, a, r * .42f, GosuPalette.Ink);
        }
        if (item.duration > 0 && item.time <= editor.TimeSeconds)
        {
            float t = Mathf.Clamp01((editor.TimeSeconds - item.time) / item.duration);
            Circle(mesh, Vector2.Lerp(a, b, t), .4f * r, .28f * r, Color.white);
        }
    }

    static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color32 tint)
    {
        Vector2 n = Vector2.Perpendicular((b - a).normalized) * (.5f * width);
        int k = mesh.currentVertCount;
        mesh.AddVert(a - n, tint, Vector2.zero);
        mesh.AddVert(a + n, tint, Vector2.zero);
        mesh.AddVert(b + n, tint, Vector2.zero);
        mesh.AddVert(b - n, tint, Vector2.zero);
        mesh.AddTriangle(k, k + 1, k + 2);
        mesh.AddTriangle(k, k + 2, k + 3);
    }

    static void Star(VertexHelper mesh, Vector2 center, float size, Color32 tint)
    {
        int k = mesh.currentVertCount;
        mesh.AddVert(center, tint, Vector2.zero);
        for (int i = 0; i <= 8; i++)
        {
            mesh.AddVert(center + Unit[i * 5] * (i % 2 == 0 ? size : size * .35f), tint, Vector2.zero);
            if (i > 0) mesh.AddTriangle(k, k + i + 1, k + i);
        }
    }

    static readonly Vector2[] Unit = BuildCircle();
    static Vector2[] BuildCircle()
    {
        const int steps = 40;
        var points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float angle = 2 * Mathf.PI * i / steps;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return points;
    }

    static void Circle(VertexHelper mesh, Vector2 center, float outer, float inner, Color32 tint)
    {
        for (int i = 0; i < Unit.Length; i++)
        {
            Vector2 dir = Unit[i];
            int k = mesh.currentVertCount;
            mesh.AddVert(center + outer * dir, tint, Vector2.zero);
            mesh.AddVert(center + inner * dir, tint, Vector2.zero);
            if (i == 0) continue;
            mesh.AddTriangle(k - 2, k - 1, k);
            if (inner > 0) mesh.AddTriangle(k - 1, k + 1, k);
        }
    }
}
