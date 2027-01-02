using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GameplayHud : MonoBehaviour
{
    static readonly Color32 Lilac = GosuPalette.Lilac;
    static readonly Color32 Rose = GosuPalette.Rose;
    static readonly Color32 Quiet = GosuPalette.Muted;
    static readonly Color32 Rail = new Color32(80, 60, 110, 255);
    static readonly Vector2 Left = new Vector2(0, 1);
    static readonly Vector2 Right = Vector2.one;
    static readonly Vector2 Bottom = new Vector2(.5f, 0);
    readonly MenuSurface[] segments = new MenuSurface[10];
    GameManager game;
    SongManager song;
    TMP_FontAsset body, display;
    RectTransform root, timeline, progress, cursor;
    TextMeshProUGUI clock, health, comboCaption, rank;
    MenuSurface cross, stem;
    int lastSecond = -1, lastCombo, healthNumber = -1;
    float shownHp = 1, pulse, duration;
    string totalTime;

    static void Place(RectTransform rect, Vector2 anchor, float x, float y, float w, float h)
    {
        rect.anchorMax = rect.anchorMin = anchor;
        rect.pivot = new Vector2(.5f, .5f);
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
    }

    static RectTransform Box(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        Place(rect, anchor, x, y, w, h);
        return rect;
    }

    static MenuSurface Pill(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h, Color tint)
    {
        var shape = Box(parent, name, anchor, x, y, w, h).gameObject.AddComponent<MenuSurface>();
        shape.raycastTarget = false;
        shape.color = tint;
        return shape;
    }

    TextMeshProUGUI Label(string text, Vector2 anchor, float x, float y, float width, float size,
        Color tint, TextAlignmentOptions alignment, TextMeshProUGUI existing = null, bool headline = false)
    {
        var label = existing ? existing : Box(root, text, anchor, x, y, width, size * 1.5f)
            .gameObject.AddComponent<TextMeshProUGUI>();
        Place(label.rectTransform, anchor, x, y, width, size * 1.5f);
        label.font = headline ? display : body;
        label.fontStyle = FontStyles.Normal;
        label.margin = Vector4.zero;
        label.alignment = alignment;
        label.fontSize = size;
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        label.color = tint;
        label.text = text;
        return label;
    }

    public void Build(GameManager stats, SongManager manager)
    {
        game = stats;
        song = manager;
        root = game.scoreText.canvas.GetComponent<RectTransform>();
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        if (game.hpFill) game.hpFill.transform.parent.gameObject.SetActive(false);
        var catalog = SongCatalog.Load();
        body = game.scoreText.font;
        display = catalog.resultsHeading ? catalog.resultsHeading : body;
        var clip = song.audioSource.clip;
        duration = clip.length;
        totalTime = TimeLabel(Mathf.FloorToInt(duration / song.Rate));
        var track = System.Array.Find(catalog.tracks, t => t.clip == clip);
        Backdrop(Camera.main);

        cross = Pill(root, "Health", Left, 76, -73, 36, 12, Lilac);
        stem = Pill(root, "Health", Left, 76, -73, 36, 12, Lilac);
        stem.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
        for (int i = 0; i < segments.Length; i++)
            segments[i] = Pill(root, "Life", Left, 125 + 36 * i, -73, 31, 17, Lilac);
        health = Label("100%", Left, 527, -73, 95, 27, Lilac, TextAlignmentOptions.Left);
        Label("00000000", Right, -264, -72, 410, 66, Color.white, TextAlignmentOptions.Right, game.scoreText);
        Label("100.00%", Right, -185, -132, 250, 34, Lilac, TextAlignmentOptions.Right, game.accuracyText);

        rank = Label("S", Right, -185, -187, 250, 46, GosuPalette.Gold, TextAlignmentOptions.Right, null, true);
        Label("0x", Bottom, 0, 154, 460, 82, GosuPalette.Gold, TextAlignmentOptions.Center, game.comboText, true);
        comboCaption = Label("C O M B O", Bottom, 0, 96, 330, 22, Quiet, TextAlignmentOptions.Center);
        Label(track?.title ?? clip.name, Vector2.zero, 320, 83, 520, 29, Color.white, TextAlignmentOptions.Left);
        Label(SongCatalog.Level + PlayMods.Suffix + "   /   Esc to pause", Vector2.zero, 320, 120, 520, 22, Quiet, TextAlignmentOptions.Left);
        clock = Label("", Vector2.right, -212, 83, 304, 26, Quiet, TextAlignmentOptions.Right);
        timeline = Pill(root, "Song timeline", Bottom, 0, 43, 100, 8, Rail).rectTransform;
        var start = new Vector2(0, .5f);
        progress = Pill(timeline, "Elapsed", start, 0, 0, 8, 8, Lilac).rectTransform;
        cursor = Pill(timeline, "Playhead", start, 0, 0, 16, 16, Color.white).rectTransform;
    }

    static void Backdrop(Camera camera)
    {
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = GosuPalette.Night;
        // Keep the sky behind the note plane, dimmed for contrast.
        var obj = new GameObject("Playfield", typeof(RectTransform), typeof(Canvas));
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = camera.WorldToViewportPoint(Vector3.zero).z + 2;
        canvas.sortingOrder = -100;
        var scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        var field = Box(obj.transform, "Orbit field", Vector2.zero, 0, 0, 0, 0);
        field.anchorMax = Vector2.one;
        field.gameObject.AddComponent<CanvasGroup>().alpha = .56f;
        field.gameObject.AddComponent<MenuBackdrop>().Style = MenuBackdrop.Sky.Gameplay;
    }

    static string TimeLabel(int s) => $"{s / 60}:{s % 60:00}";

    void LateUpdate()
    {
        if (!root || !song) return;
        string grade = ResultsFlow.Rank(game.CalculateAccuracy());
        if (rank.text != grade)
        {
            rank.text = grade;
            rank.color = grade == "S" ? GosuPalette.Gold : grade == "D" ? Rose : Lilac;
        }
        float target = Mathf.Clamp01(game.currentHP / Mathf.Max(1, game.maxHP));
        shownHp = GosuSettings.Current.reduced ? target : Mathf.MoveTowards(shownHp, target, Time.deltaTime * 1.8f);
        Color tint = Color.Lerp(Rose, Lilac, Mathf.InverseLerp(.25f, .5f, shownHp));
        for (int i = 0; i < segments.Length; i++)
            segments[i].color = Color.Lerp(Rail, tint, Mathf.Clamp01(shownHp * 10 - i));
        cross.color = stem.color = health.color = tint;
        int percent = Mathf.RoundToInt(target * 100);
        if (healthNumber != percent)
        {
            healthNumber = percent;
            health.text = percent + "%";
        }

        if (lastCombo != game.combo)
        {
            pulse = GosuSettings.Current.reduced ? 0 : 1;
            lastCombo = game.combo;
        }
        pulse = GosuSettings.Current.reduced ? 0 : Mathf.MoveTowards(pulse, 0, Time.deltaTime * 4);
        game.comboText.rectTransform.localScale = Vector3.one * (1 + .21f * pulse * pulse);
        game.comboText.color = Color.Lerp(lastCombo == 0 ? Quiet : GosuPalette.Gold, lastCombo == 0 ? Rose : Color.white, pulse);
        comboCaption.color = Color.Lerp(Quiet, Lilac, pulse);

        float width = Mathf.Max(8, root.rect.width - 120);
        timeline.sizeDelta = new Vector2(width, 8);
        float elapsed = Mathf.Clamp(song.songTime, 0, duration);
        float x = width * elapsed / duration;
        progress.sizeDelta = new Vector2(Mathf.Max(8, x), 8);
        progress.anchoredPosition = new Vector2(x * .5f, 0);
        cursor.anchoredPosition = new Vector2(x, 0);
        int second = Mathf.FloorToInt(elapsed / song.Rate);
        if (second == lastSecond) return;
        lastSecond = second;
        clock.text = TimeLabel(second) + "  /  " + totalTime;
    }
}
