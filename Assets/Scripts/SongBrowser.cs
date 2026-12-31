using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SongBrowser : MonoBehaviour
{
    static readonly Color32 Mint = new Color32(127, 255, 212, 255);
    static readonly Color32 Navy = new Color32(16, 21, 34, 255);
    static readonly Color32 Muted = new Color32(173, 194, 215, 255);
    readonly Color32[] inks = { Mint, new Color32(255, 148, 183, 255), new Color32(159, 181, 255, 255) };
    TMP_FontAsset font;
    RectTransform layout, record;
    MenuSurface[] rows;
    readonly MenuSurface[] levels = new MenuSurface[3];
    MenuSurface label, rim;
    TextMeshProUGUI title, artist;
    SongCatalog library;
    System.Action goBack;
    System.Action<int> startSong, listen;
    int current = -1, opened;
    float age;

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    TextMeshProUGUI Text(Transform parent, string value, float x, float y, float width, float size,
        Color color, bool left = false, TMP_FontAsset face = null)
    {
        var t = Box(parent, "Label", x, y, width, size * 1.45f).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = face ? face : font;
        t.text = value;
        t.color = color;
        t.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size * .5f;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    MenuSurface Control(string name, float x, float y, float width, float height, bool primary, System.Action action)
    {
        var obj = Box(layout, name, x, y, width, height).gameObject;
        var surface = obj.AddComponent<MenuSurface>();
        surface.Init(primary);
        var b = obj.AddComponent<Button>();
        b.targetGraphic = surface;
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => action());
        obj.AddComponent<MenuFeedback>();
        return surface;
    }

    static MenuSurface Disc(Transform parent, float diameter, Color color, float x = 0, float y = 0)
    {
        var circle = Box(parent, "Groove", x, y, diameter, diameter).gameObject.AddComponent<MenuSurface>();
        circle.color = color;
        circle.raycastTarget = false;
        return circle;
    }

    public void Build(TMP_FontAsset heading, TMP_FontAsset body, SongCatalog catalog,
        System.Action back, System.Action<int> play, System.Action<int> preview, int initialTrack = 0)
    {
        font = body;
        library = catalog;
        goBack = back;
        startSong = play;
        listen = preview;
        layout = Box(transform, "Library", 0, 0, 1440, 860);
        var exit = Control("Back", -575, 325, 170, 64, false, back);
        Text(exit.transform, "Back", 0, 0, 140, 27, Color.white);
        Text(layout, "Song select", 0, 325, 620, 76, Mint, false, heading);
        Text(layout, "TRACKS   /   " + catalog.tracks.Length.ToString("00"), 293, 229, 688, 22, Muted, true);

        record = Box(layout, "Vinyl", -395, 44, 360, 360);
        rim = Disc(record, 360, Mint);
        Disc(record, 354, Navy);
        for (int i = 0; i < 9; i++)
        {
            Disc(record, 330 - i * 19, new Color32(42, 59, 83, 255));
            Disc(record, 327 - i * 19, Navy);
        }
        label = Disc(record, 150, Mint);
        Disc(record, 36, Navy);
        Disc(record, 13, Color.white);
        Disc(record, 14, Navy, 0, 53);
        Disc(record, 16, Color.white, 0, 156);
        title = Text(layout, "", -395, -201, 546, 44, Color.white, false, heading);
        artist = Text(layout, "", -395, -256, 530, 26, Muted);
        Text(layout, "Q / W or click    •    Hold and follow sliders", -395, -315, 605, 23, Mint);

        rows = new MenuSurface[catalog.tracks.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            var track = catalog.tracks[i];
            var row = rows[i] = Control(track.title, 290, 166 - i * 90, 720, 77, false, () => Select(index));
            Text(row.transform, (i + 1).ToString("00"), -301, 0, 60, 25, Mint);
            Text(row.transform, track.title, -20, 13, 449, 30, Color.white, true);
            Text(row.transform, track.artist, -20, -17, 449, 21, Muted, true);
            int seconds = track.clip ? Mathf.RoundToInt(track.clip.length) : 0;
            Text(row.transform, $"{seconds / 60}:{seconds % 60:00}", 279, 0, 99, 24, Muted);
        }
        for (int i = 0; i < levels.Length; i++)
        {
            int choice = i;
            var tab = levels[i] = Control(((Difficulty)i).ToString(), -4 + 149 * i, -298, 139, 66, false, () => SetLevel(choice));
            Text(tab.transform, tab.name, 0, 0, 125, 25, Color.white);
        }
        SetLevel((int)SongCatalog.Level);
        var launch = Control("Play", 521, -298, 245, 76, true, () => startSong(current));
        Text(launch.transform, "Play", 0, 0, 210, 37, Navy);
        Text(layout, "Up / Down    Song        Left / Right    Difficulty        Enter    Play        Esc    Back", 0, -389, 1290, 22, Muted);
        Select(Mathf.Clamp(initialTrack, 0, rows.Length - 1));
    }

    void OnEnable() => opened = Time.frameCount;

    void SetLevel(int index)
    {
        SongCatalog.Level = (Difficulty)index;
        for (int i = 0; i < levels.Length; i++)
        {
            levels[i].Init(i == index);
            levels[i].GetComponentInChildren<TextMeshProUGUI>().color = i == index ? (Color)Navy : Color.white;
        }
    }

    void Select(int index)
    {
        if (current == index) return;
        current = index;
        var track = library.tracks[index];
        title.text = track.title;
        artist.text = track.artist;
        label.color = rim.color = inks[index % inks.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = i == index;
            rows[i].Init(selected);
            foreach (var t in rows[i].GetComponentsInChildren<TextMeshProUGUI>())
                t.color = selected ? Navy : t.fontSizeMax > 28 ? Color.white : Muted;
        }
        age = 0;
        listen(index);
    }

    void Update()
    {
        if (!layout) return;
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(1, Mathf.Min(size.x / 1440, size.y / 900));
        age += Time.unscaledDeltaTime;
        record.localScale = Vector3.one * (1 - .11f * Mathf.Exp(-10 * age));
        record.Rotate(0, 0, -22 * Time.unscaledDeltaTime);
        var key = Keyboard.current;
        if (key == null || opened == Time.frameCount) return;
        if (key.escapeKey.wasPressedThisFrame) goBack();
        else if (key.leftArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 2) % 3);
        else if (key.rightArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 1) % 3);
        else if (key.upArrowKey.wasPressedThisFrame) Select((current + rows.Length - 1) % rows.Length);
        else if (key.downArrowKey.wasPressedThisFrame) Select((current + 1) % rows.Length);
        else if (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame) startSong(current);
    }
}
