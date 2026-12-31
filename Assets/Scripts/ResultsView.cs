using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ResultsView : MonoBehaviour
{
    static readonly Color32 Lilac = GosuPalette.Lilac;
    static readonly Color32 Ink = GosuPalette.Ink;
    static readonly Color32 Muted = GosuPalette.Muted;
    TMP_FontAsset display, regular;
    RectTransform layout, medal;
    TextMeshProUGUI points, accuracy, combo;

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    TextMeshProUGUI Label(Transform parent, string name, string value, float x, float y,
        float width, float size, Color tint, bool large = false)
    {
        var t = Box(parent, name, x, y, width, size * 1.4f).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = large ? display : regular;
        t.text = value;
        t.color = tint;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size * .5f;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    static void Surface(Transform parent, float w, float h, Color tint)
    {
        var surface = Box(parent, "Inset", 0, 0, w, h).gameObject.AddComponent<MenuSurface>();
        surface.color = tint;
        surface.raycastTarget = false;
    }

    Button Control(string name, float x, float width, bool primary, System.Action action)
    {
        var obj = Box(layout, name, x, -332, width, 84).gameObject;
        var surface = obj.AddComponent<MenuSurface>();
        surface.Init(primary);
        var button = obj.AddComponent<Button>();
        button.targetGraphic = surface;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => action());
        obj.AddComponent<MenuFeedback>();
        Label(obj.transform, "Label", name, 0, 0, width - 48, 30, primary ? (Color)Ink : Color.white);
        return button;
    }

    bool failed;
    Texture2D clockTexture;

    void OnDestroy()
    {
        if (clockTexture) Destroy(clockTexture);
    }

    internal void BuildFailure(TMP_FontAsset heading, TMP_FontAsset body, System.Action retry, System.Action back)
    {
        failed = true;
        display = heading;
        regular = body;
        layout = Box(transform, "Clock", 0, 0, 1366, 768);
        Resize();
        var art = Box(layout, "Clock artwork", 0, 0, 1366, 768).gameObject.AddComponent<RawImage>();
        clockTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        clockTexture.wrapMode = TextureWrapMode.Clamp;
        clockTexture.LoadImage(Resources.Load<TextAsset>("GosuClock").bytes, true);
        art.texture = clockTexture;
        art.raycastTarget = false;
        var crest = Box(layout, "Title plaque", 0, 319, 320, 104);
        Surface(crest, 320, 104, GosuPalette.Gold);
        Surface(crest, 316, 100, Ink);
        Label(crest, "Heading", "Failed", 0, 3, 280, 76, Lilac, true);
        var first = Control("Retry", 0, 222, true, retry);
        var second = Control("Back", 0, 202, false, back);
        first.GetComponent<RectTransform>().anchoredPosition = Vector2.up * 18;
        second.GetComponent<RectTransform>().anchoredPosition = Vector2.down * 91;
        Link(first, second, second);
        Link(second, first, first);
    }

    public void Build(TMP_FontAsset heading, TMP_FontAsset body, string trackTitle, GameManager stats,
        string rank, System.Action retry, System.Action songs, System.Action home)
    {
        display = heading;
        regular = body;
        layout = Box(transform, "Results layout", 0, 0, 1260, 890);
        Resize();
        Label(layout, "Heading", "Results", 0, 353, 900, 81, Lilac, true);
        Label(layout, "Track", trackTitle, 0, 275, 1040, 32, Color.white);

        medal = Box(layout, "Medallion", -326, 77, 302, 302);
        Surface(medal, 302, 302, new Color32(111, 77, 139, 255));
        Surface(medal, 297, 297, Ink);
        Surface(medal, 274, 274, GosuPalette.Gold);
        Surface(medal, 262, 262, new Color32(42, 24, 66, 255));
        Label(medal, "Rank", rank, 0, 4, 225, 175, GosuPalette.Gold, true);

        Label(layout, "Score caption", "SCORE", 192, 189, 360, 24, Muted);
        points = Label(layout, "Score", "", 192, 111, 640, 105, Color.white, true);
        Label(layout, "Accuracy caption", "ACCURACY", 43, 13, 270, 22, Muted);
        Label(layout, "Combo caption", "MAX COMBO", 341, 13, 270, 22, Muted);
        accuracy = Label(layout, "Accuracy", "", 43, -32, 270, 44, Lilac);
        combo = Label(layout, "MaxCombo", "", 341, -32, 270, 44, Lilac);

        var strip = Box(layout, "Judgments", 0, -172, 1110, 140);
        Surface(strip, 1110, 140, new Color32(49, 34, 72, 230));
        string[] names = { "Perfect", "Great", "Good", "OK", "Miss" };
        int[] counts = { stats.perfectHits, stats.greatHits, stats.goodHits, stats.okHits, stats.misses };
        for (int i = 0; i < names.Length; i++)
        {
            float x = (i - 2) * 207;
            Color32 tint = i == 0 ? GosuPalette.Gold : i == 4 ? GosuPalette.Rose : Muted;
            Label(strip, names[i] + " caption", names[i], x, 26, 188, 24, tint);
            Label(strip, names[i], counts[i].ToString(), x, -19, 188, 42, Color.white);
        }

        var first = Control("Retry", -329, 286, true, retry);
        var middle = Control("Song Selection", 0, 350, false, songs);
        var last = Control("Home", 329, 286, false, home);
        Link(first, last, middle);
        Link(middle, first, last);
        Link(last, middle, first);
        var events = EventSystem.current;
        if (events)
        {
            events.firstSelectedGameObject = first.gameObject;
            events.SetSelectedGameObject(first.gameObject);
        }
        StartCoroutine(Reveal(stats.score, stats.CalculateAccuracy(), stats.maxCombo));
    }

    static void Link(Button button, Button previous, Button next)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = previous, selectOnUp = previous,
            selectOnRight = next, selectOnDown = next
        };
    }

    void OnRectTransformDimensionsChange()
    {
        if (layout) Resize();
    }

    void Resize()
    {
        var size = ((RectTransform)transform).rect.size;
        if (failed)
        {
            layout.localScale = Vector3.one * Mathf.Min(size.x / 900, size.y / 768);
            return;
        }
        layout.localScale = Vector3.one * Mathf.Min(1, Mathf.Min(size.x / 1260, size.y / 890));
    }

    IEnumerator Reveal(int score, float percent, int maxCombo)
    {
        for (float t = GosuSettings.Current.reduced ? 1 : 0; t < 1; t += Time.unscaledDeltaTime / .75f)
        {
            float ease = 1 - Mathf.Pow(1 - t, 3);
            points.text = Mathf.RoundToInt(score * ease).ToString("D8");
            accuracy.text = (percent * ease).ToString("F2") + "%";
            combo.text = Mathf.RoundToInt(maxCombo * ease) + "x";
            medal.localScale = Vector3.one * (1 - .25f * Mathf.Cos(t * 10) * (1 - ease));
            yield return null;
        }
        medal.localScale = Vector3.one;
        points.text = score.ToString("D8");
        accuracy.text = percent.ToString("F2") + "%";
        combo.text = maxCombo + "x";
    }
}
