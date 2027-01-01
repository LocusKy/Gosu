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
        var obj = Box(layout, name, x, -374, width, 84).gameObject;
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
    Texture2D clockTexture, sticker;
    RectTransform peek;

    internal void Peek(float t)
    {
        float amount = GosuSettings.Current.reduced ? 1 : Mathf.SmoothStep(0,1,(t-.67f)/.31f);
        peek.anchoredPosition = new Vector2(-81 - 108 * amount, 319 - 8 * amount);
        peek.localRotation = Quaternion.Euler(0,0,19 * amount);
    }

    void OnDestroy()
    {
        if (clockTexture) Destroy(clockTexture);
        if (sticker) Destroy(sticker);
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
        sticker = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        sticker.LoadImage(Resources.Load<TextAsset>("GosuPeek").bytes, true);
        peek = Box(layout, "Peek", -81, 319, 128, 128f*sticker.height/sticker.width);
        var chibi = peek.gameObject.AddComponent<RawImage>();
        chibi.texture = sticker;
        chibi.raycastTarget = false;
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

    public void Build(TMP_FontAsset heading, TMP_FontAsset body, string trackTitle, string artist, GameManager stats,
        string rank, System.Action retry, System.Action songs, System.Action home)
    {
        display = heading;
        regular = body;
        layout = Box(transform, "Results layout", 0, 0, 1600, 940);
        layout.gameObject.AddComponent<ScreenReveal>();
        Resize();
        string map = SongCatalog.SelectedMap?.title;
        var song = FindAnyObjectByType<SongManager>();
        string stars = song ? $"    /    {song.Stars:0.00} STARS" : "";
        string headingText = "RESULTS    /    " + SongCatalog.Level.ToString().ToUpperInvariant() + stars + PlayMods.Suffix;
        if (!string.IsNullOrEmpty(map)) headingText += "    /    " + map;
        Label(layout, "Heading", headingText,
            -405, 380, 680, 24, GosuPalette.Gold).alignment = TextAlignmentOptions.Left;
        Label(layout, "Track", trackTitle, -405, -183, 680, 66, Color.white, true).alignment = TextAlignmentOptions.Left;
        Label(layout, "Artist", artist, -405, -244, 680, 29, Lilac).alignment = TextAlignmentOptions.Left;

        medal = Box(layout, "Medallion", 139, 263, 188, 188);
        Surface(medal, 188, 188, GosuPalette.Gold);
        Surface(medal, 182, 182, Ink);
        Label(medal, "Rank", rank, 0, 5, 151, 129, GosuPalette.Gold, true);
        Label(layout, "Score caption", "SCORE", 500, 324, 400, 23, Muted);
        points = Label(layout, "Score", "", 500, 252, 486, 101, Color.white, true);
        Label(layout, "Accuracy caption", "ACCURACY", 219, 84, 300, 22, Muted);
        Label(layout, "Combo caption", "MAX COMBO", 574, 84, 300, 22, Muted);
        accuracy = Label(layout, "Accuracy", "", 219, 24, 319, 59, Lilac, true);
        combo = Label(layout, "MaxCombo", "", 574, 24, 319, 59, Lilac, true);

        string[] names = { "Perfect", "Great", "Good", "OK", "Miss" };
        int[] counts = { stats.perfectHits, stats.greatHits, stats.goodHits, stats.okHits, stats.misses };
        int total = Mathf.Max(1, stats.perfectHits + stats.greatHits + stats.goodHits + stats.okHits + stats.misses);
        for (int i = 0; i < names.Length; i++)
        {
            float y = -71 - i * 47;
            Color32 tint = i == 0 ? GosuPalette.Gold : i == 4 ? GosuPalette.Rose : Lilac;
            Label(layout, names[i]+" caption", names[i], 125, y, 143, 24, tint).alignment = TextAlignmentOptions.Left;
            var rail = Box(layout, "Distribution", 415, y, 390, 9);
            Surface(rail,390,9,new Color32(68,49,94,255));
            if (counts[i] > 0)
            {
                float width = Mathf.Max(9,390f*counts[i]/total);
                Surface(Box(rail,"Fill",(width-390)/2,0,width,9),width,9,tint);
            }
            Label(layout, names[i], counts[i].ToString(), 686, y, 99, 29, Color.white).alignment = TextAlignmentOptions.Right;
        }

        var first = Control("Retry", 607, 266, true, retry);
        var middle = Control("Song Selection", 272, 350, false, songs);
        var last = Control("Home", -628, 236, false, home);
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

    internal void ShowRecord(bool best)
    {
        if (ProgressStore.SaveFailed)
        {
            Label(layout, "Save warning", "Could not save progress", -405, 318, 680, 27,
                GosuPalette.Rose).alignment = TextAlignmentOptions.Left;
            return;
        }
        if (!best) return;
        var badge = Label(layout, "New Personal Best", "New Personal Best", -405, 313, 680, 44,
            GosuPalette.Gold, true);
        badge.alignment = TextAlignmentOptions.Left;
        if (!GosuSettings.Current.reduced) StartCoroutine(RecordReveal(badge));
    }

    static IEnumerator RecordReveal(TextMeshProUGUI label)
    {
        var end = label.rectTransform.anchoredPosition;
        label.alpha = 0;
        yield return new WaitForSecondsRealtime(.55f);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .55f)
        {
            label.alpha = Mathf.SmoothStep(0, 1, t * 1.8f);
            label.rectTransform.anchoredPosition = end + Vector2.down * (24 * Mathf.Pow(1-t,3) - 5 * Mathf.Sin(t*Mathf.PI));
            yield return null;
        }
        label.rectTransform.anchoredPosition = end;
        label.alpha = 1;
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
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1620, size.y / 960);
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
