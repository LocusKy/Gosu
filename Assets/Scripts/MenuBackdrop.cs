using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared sky behind menus, gameplay and results.</summary>
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class MenuBackdrop : MaskableGraphic
{
    private static readonly Color Lilac = GosuPalette.Lilac;
    private static readonly Color Orchid = new Color32(181, 81, 209, 255);
    private static readonly Color Violet = new Color32(126, 91, 250, 255);
    private const float Tau = Mathf.PI * 2f;
    internal enum Sky { Menu, Failure, Gameplay }
    internal Sky Style { get; set; }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    bool wasStatic;
    private void Update()
    {
        bool reduced = GosuSettings.Current.reduced;
        if (Application.isPlaying && (!reduced || !wasStatic)) SetVerticesDirty();
        wasStatic = reduced;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float unit = Mathf.Min(r.width / 1400f, r.height / 1080f);
        if (unit <= 0f) return;

        bool playing = Style == Sky.Gameplay;
        bool failed = Style == Sky.Failure;
        Color bottom = GosuPalette.Night;
        Color top = Style == Sky.Menu ? new Color32(38, 23, 58, 255) : new Color32(14, 17, 49, 255);
        mesh.AddVert(new Vector2(r.xMin, r.yMin), bottom, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax), top, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMax), top, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin), bottom, Vector2.zero);
        mesh.AddTriangle(0, 1, 2);
        mesh.AddTriangle(0, 2, 3);

        float time = GosuSettings.Current.reduced ? 0 : Time.unscaledTime;
        if (failed) time *= .55f;
        if (playing) time *= .28f;
        Vector2 left = r.min + new Vector2(102, 235) * unit;
        Vector2 right = r.max - new Vector2(118, 212) * unit;
        Glow(mesh, left, 775 * unit, Violet, .21f);
        Glow(mesh, right, 815 * unit, Orchid, .18f);
        if (playing)
        {
            // Only partial, stationary orbits so they never read as approach rings.
            CornerArcs(mesh, r.min + new Vector2(-85, 140) * unit, unit);
            CornerArcs(mesh, r.max - new Vector2(-85, 140) * unit, unit);
        }
        else
        {
            Glow(mesh, r.center, 530 * unit, Orchid, .055f);
            Target(mesh, left, 288 * unit, unit, time, Violet);
            Target(mesh, right, 245 * unit, unit, time + 2.4f, Orchid);
        }

        // Deterministic placements keep menu decoration independent of gameplay RNG.
        // The translucent clock darkens the sky, so give its margins more starlight.
        int stars = playing ? 94 : failed ? 116 : 36;
        for (int i = 1; i <= stars; i++)
        {
            float inset = Mathf.Repeat(i * .618034f, 1f) * (playing ? .29f : .32f);
            float x = i % 2 == 0 ? inset : 1f - inset;
            float y = Mathf.Repeat(i * .367f, 1f);
            float phase = time * .65f + i * 2.7f;
            Vector2 point = r.min + new Vector2(x * r.width, y * r.height);
            point.y += Mathf.Sin(phase * .5f) * 9 * unit;
            float opacity = .34f + .18f * Mathf.Cos(phase);
            float size = (i % 5 == 0 ? 5 : 2) * unit;
            if (playing)
            {
                float fade = 1 - Mathf.SmoothStep(0, 1, inset / .29f);
                opacity = (.53f + .09f * Mathf.Cos(phase)) * fade;
                size = (i % 5 == 0 ? 4.5f : 2.8f) * unit;
                if (i % 7 == 0)
                    Glint(mesh, point, unit * 11, Lilac, opacity);
            }
            else if (failed)
            {
                opacity += .38f;
                size *= 1.35f;
                if (i % 9 == 0)
                    Glint(mesh, point, unit * (9 + 7 * opacity), i % 2 == 0 ? (Color)GosuPalette.Gold : Lilac, opacity);
            }
            Glow(mesh, point, size * 3, Lilac, opacity * .24f, 8);
            Glow(mesh, point, size, i % 3 == 0 ? (Color)GosuPalette.Gold : Lilac, opacity, 8);
        }
    }

    static void CornerArcs(VertexHelper mesh, Vector2 center, float unit)
    {
        Ring(mesh, center, 322 * unit, unit, .17f);
        Ring(mesh, center, 304 * unit, unit, .08f);
        Ring(mesh, center, 195 * unit, unit, .065f);
    }

    static void Glint(VertexHelper mesh, Vector2 center, float radius, Color tint, float opacity)
    {
        int start = mesh.currentVertCount;
        tint.a = opacity;
        mesh.AddVert(center, tint, Vector2.zero);
        tint.a = 0;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Tau / 8;
            float length = i % 2 == 0 ? radius : radius * .18f;
            mesh.AddVert(center + new Vector2(.75f * Mathf.Cos(angle), Mathf.Sin(angle)) * length, tint, Vector2.zero);
        }
        for (int i = 0; i < 8; i++)
            mesh.AddTriangle(start, start + 1 + (i + 1) % 8, start + 1 + i);
    }

    private static void Target(VertexHelper mesh, Vector2 center, float radius,
        float unit, float time, Color accent)
    {
        float pulse = Mathf.Repeat(time / 5f, 1f);
        float strength = Mathf.Sin(pulse * Mathf.PI);
        Ring(mesh, center, radius * (1.62f - pulse * .62f), unit, .17f * strength);
        Ring(mesh, center, radius, unit, .24f);
        Ring(mesh, center, radius * .94f, unit, .085f);
        Ring(mesh, center, radius * .55f, unit, .065f);

        float angle = time * .105f;
        Vector2 dot = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        Glow(mesh, dot, unit * 34, accent, .5f);
        Glow(mesh, dot, unit * 8, GosuPalette.Gold, .9f);
    }

    private static void Glow(VertexHelper mesh, Vector2 center, float radius,
        Color tint, float opacity, int segments = 48)
    {
        int start = mesh.currentVertCount;
        tint.a = opacity;
        mesh.AddVert(center, tint, Vector2.zero);
        tint.a = 0;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Tau / segments;
            mesh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                tint, Vector2.zero);
        }
        for (int i = 0; i < segments; i++)
            mesh.AddTriangle(start, start + 1 + (i + 1) % segments, start + 1 + i);
    }

    private static void Ring(VertexHelper mesh, Vector2 center, float radius,
        float unit, float opacity)
    {
        const int segments = 160;
        Color clear = Lilac;
        clear.a = 0;
        Color line = Lilac;
        line.a = opacity;
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Tau / segments;
            Vector2 direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 p = center + direction * radius;
            Vector2 feather = direction * (2f * unit);
            int n = mesh.currentVertCount;
            mesh.AddVert(p - feather, clear, Vector2.zero);
            mesh.AddVert(p, line, Vector2.zero);
            mesh.AddVert(p + feather, clear, Vector2.zero);
            if (i == 0) continue;
            mesh.AddTriangle(n - 3, n, n - 2);
            mesh.AddTriangle(n - 2, n, n + 1);
            mesh.AddTriangle(n - 2, n + 1, n - 1);
            mesh.AddTriangle(n - 1, n + 1, n + 2);
        }
    }
}
