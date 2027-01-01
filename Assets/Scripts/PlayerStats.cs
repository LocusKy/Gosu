using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class PlayerStats : MonoBehaviour
{
    RectTransform layout;
    ScrollRect ranks;
    TMP_FontAsset body, display;
    System.Action closed;
    static readonly Color32 Gold = GosuPalette.Gold;
    static readonly Color32 Lilac = GosuPalette.Lilac;
    static readonly Color32 Muted = GosuPalette.Muted;
    static readonly Color32 Rail = new Color32(68, 49, 94, 255);

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    internal static void Open(Transform parent, System.Action closed)
    {
        var catalog = SongCatalog.Load();
        var sample = parent.GetComponentInChildren<TextMeshProUGUI>(true);
        var overlay = Box(parent, "Player statistics", 0, 0, 0, 0);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.gameObject.AddComponent<Image>().color = new Color32(18, 10, 30, 247);
        var page = overlay.gameObject.AddComponent<PlayerStats>();
        page.closed = closed;
        page.display = catalog.resultsHeading;
        page.body = sample ? sample.font : page.display;
        page.Build(catalog);
        page.layout.gameObject.AddComponent<ScreenReveal>();
    }

    void Label(string text, float x, float y, float width, float size, Color tint,
        bool left = false, bool heading = false, Transform parent = null)
    {
        var label = Box(parent ? parent : layout, text, x, y, width, size * 1.4f)
            .gameObject.AddComponent<TextMeshProUGUI>();
        label.font = heading ? display : body;
        label.color = tint;
        label.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .55f;
        label.raycastTarget = false;
        label.text = text;
    }

    void Bar(float x, float y, float width, Color tint)
    {
        var bar = Box(layout, "Line", x, y, width, 6).gameObject.AddComponent<MenuSurface>();
        bar.color = tint;
        bar.raycastTarget = false;
    }

    void Build(SongCatalog catalog)
    {
        layout = Box(transform, "Statistics layout", 0, 0, 1540, 900);
        OnRectTransformDimensionsChange();
        var data = ProgressStore.Data;
        var songs = new HashSet<string>();
        int sRanks = 0;
        foreach (var board in data.boards)
        {
            if (board.clears == 0) continue;
            songs.Add(string.IsNullOrEmpty(board.songId) ? board.id : board.songId);
            if (board.bestRank == "S") sRanks++;
        }
        Label("Player statistics", -268, 366, 890, 72, Lilac, true, true);
        var back = Box(layout, "Close stats", 608, 362, 204, 68).gameObject;
        var surface = back.AddComponent<MenuSurface>();
        surface.Init(true);
        var button = back.AddComponent<Button>();
        button.targetGraphic = surface;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(Close);
        back.AddComponent<MenuFeedback>();
        Label("Back", 0, 0, 160, 28, GosuPalette.Ink, parent: back.transform);
        EventSystem.current?.SetSelectedGameObject(back);

        string[] labels = { "TOTAL PLAYS", "COMPLETIONS", "SONGS CLEARED", "HIGHEST COMBO" };
        string[] values = { data.plays.ToString(), data.clears.ToString(), songs.Count.ToString(), data.highestCombo + "x" };
        for (int i = 0; i < labels.Length; i++)
        {
            float x = -537 + i * 358;
            Label(labels[i], x, 246, 334, 21, Muted);
            Label(values[i], x, 185, 334, 56, i == 3 ? (Color)Gold : Color.white, heading: true);
        }
        Bar(0, 120, 1420, Rail);
        Label("Best ranks", -568, 57, 284, 37, Lilac, true, true);
        for (int i = 0; i < SongChart.LevelCount; i++)
            Label(((Difficulty)i).ToString(), -371 + i * 85, 54, 82, 20, Muted);

        // A growing import library should never shrink the rank labels.
        const float spacing = 65, height = 390;
        var viewport = Box(layout, "Rank list", -350, 16 - height / 2, 730, height);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        ranks = viewport.gameObject.AddComponent<ScrollRect>();
        ranks.horizontal = false;
        ranks.inertia = !GosuSettings.Current.reduced;
        ranks.movementType = ScrollRect.MovementType.Clamped;
        ranks.scrollSensitivity = spacing;
        ranks.viewport = viewport;
        var list = Box(viewport, "Songs", 0, 0, 730, Mathf.Max(height, catalog.tracks.Length * spacing));
        list.anchorMin = list.anchorMax = list.pivot = new Vector2(.5f, 1);
        list.anchoredPosition = Vector2.zero;
        ranks.content = list;
        if (list.sizeDelta.y > height)
            Label("Scroll or use Up / Down for more songs", -350, -405, 730, 20, Muted);
        for (int i = 0; i < catalog.tracks.Length; i++)
        {
            var track = catalog.tracks[i];
            float y = list.sizeDelta.y / 2 - spacing * (i + .5f);
            Label(track.title, -215, y, 285, 25, Color.white, true, parent: list);
            for (int j = 0; j < SongChart.LevelCount; j++)
            {
                string rank = "-";
                const string grades = "SABCD-";
                foreach (var board in data.boards)
                {
                    if (board.clears == 0 || board.level != (Difficulty)j ||
                        (board.id != track.id && board.songId != track.id)) continue;
                    if (!string.IsNullOrEmpty(board.bestRank) && grades.IndexOf(board.bestRank) < grades.IndexOf(rank))
                        rank = board.bestRank;
                }
                Label(rank, -21 + j * 85, y, 80, 31,
                    rank == "S" ? Gold : rank == "-" ? Muted : Lilac, heading: true, parent: list);
            }
        }

        Label("Milestones", 401, 57, 620, 40, Lilac, true, true);
        Milestone(0, "Complete your first song", data.clears, 1);
        Milestone(1, "Reach a 50x combo", data.highestCombo, 50);
        Milestone(2, "Clear 3 different songs", songs.Count, 3);
        Milestone(3, "Earn an S rank", sRanks, 1);
        Milestone(4, "Complete 25 runs", data.clears, 25);
    }

    void Milestone(int row, string goal, int value, int target)
    {
        float y = -14 - row * 82;
        bool earned = value >= target;
        Label(goal, 306, y, 430, 25, Color.white, true);
        Label(earned ? "Unlocked" : $"{value} / {target}", 632, y, 154, 22, earned ? Gold : Muted);
        Bar(400, y - 28, 618, Rail);
        float fill = 618f * Mathf.Clamp01((float)value / target);
        if (fill > 0) Bar(91 + fill / 2, y - 28, fill, earned ? Gold : Lilac);
    }

    void OnRectTransformDimensionsChange()
    {
        if (!layout) return;
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1540, size.y / 900);
    }

    void LateUpdate()
    {
        var key = Keyboard.current;
        if (key == null) return;
        if (key.escapeKey.wasPressedThisFrame) { Close(); return; }
        float extra = ranks.content.rect.height - ranks.viewport.rect.height;
        if (extra <= 0) return;
        int direction = key.downArrowKey.wasPressedThisFrame ? 1 : key.upArrowKey.wasPressedThisFrame ? -1 : 0;
        if (direction == 0) return;
        ranks.StopMovement();
        ranks.verticalNormalizedPosition = Mathf.Clamp01(ranks.verticalNormalizedPosition - direction * ranks.scrollSensitivity / extra);
    }

    void Close()
    {
        if (!gameObject.activeSelf) return;
        gameObject.SetActive(false);
        closed?.Invoke();
        Destroy(gameObject);
    }
}
