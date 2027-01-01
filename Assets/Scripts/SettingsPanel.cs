using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SettingsPanel : MonoBehaviour
{
    internal static bool Visible => current || closedFrame == Time.frameCount;
    static SettingsPanel current;
    static int closedFrame = -1;
    GameObject owner, previous;
    TMP_FontAsset font;
    RectTransform layout;
    GosuSettings draft;
    readonly List<Vector2Int> sizes = new();
    readonly TextMeshProUGUI[] values = new TextMeshProUGUI[10];
    TextMeshProUGUI hint;
    int capture = -1, captureFrame;
    AudioSource click;
    readonly List<double> samples = new();
    bool measuring;
    double nextTick, lastTick;
    int beats;

    internal static void Open(GameObject owner, TMP_FontAsset font)
    {
        if (Visible) return;
        var root = new GameObject("Settings panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.layer = owner.layer;
        var rect = (RectTransform)root.transform;
        rect.SetParent(owner.transform.parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        root.GetComponent<Image>().color = new Color32(19, 11, 33, 248);
        current = root.AddComponent<SettingsPanel>();
        current.owner = owner;
        current.font = font;
        current.previous = EventSystem.current.currentSelectedGameObject;
        owner.SetActive(false);
        current.Build();
    }

    RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        rect.gameObject.layer = gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    TextMeshProUGUI Text(Transform parent, string text, float x, float y, float width, int size, Color tint)
    {
        var label = Box(parent, "Label", x, y, width, size * 1.6f).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .72f;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.color = tint;
        label.alignment = TextAlignmentOptions.Center;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    Button Action(string title, float x, float y, float width, UnityEngine.Events.UnityAction run, bool main = false)
    {
        var obj = Box(layout, title, x, y, width, 54).gameObject;
        var face = obj.AddComponent<MenuSurface>();
        face.Init(main);
        var button = obj.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => { StopInput(); run(); });
        obj.AddComponent<MenuFeedback>();
        Text(obj.transform, title, 0, 0, width, 24, main ? (Color)GosuPalette.Ink : Color.white);
        return button;
    }

    void Build()
    {
        draft = JsonUtility.FromJson<GosuSettings>(JsonUtility.ToJson(GosuSettings.Current));
        foreach (var r in Screen.resolutions)
        {
            var size = new Vector2Int(r.width, r.height);
            if (r.width >= 800 && !sizes.Contains(size)) sizes.Add(size);
        }
        foreach (var size in new[] {new Vector2Int(1280,720), new Vector2Int(1920,1080),
            new Vector2Int(draft.width,draft.height)})
            if (!sizes.Contains(size)) sizes.Add(size);
        sizes.Sort((a,b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        click = gameObject.AddComponent<AudioSource>();
        click.ignoreListenerPause = true;
        click.clip = Resources.Load<AudioClip>("GosuHit");
        click.playOnAwake = false;
        layout = Box(transform, "Options", 0, 0, 900, 920);
        Text(layout, "Settings", 0, 395, 800, 72, GosuPalette.Lilac).font = SongCatalog.Load().resultsHeading;
        string[] names = { "Master volume", "Music volume", "Sound effects", "Audio offset", "First key", "Second key",
            "Resolution", "Fullscreen", "Reduced motion", "Hit sound" };
        for (int i = 0; i < names.Length; i++)
        {
            int row = i;
            float y = 301 - 62 * i;
            Text(layout, names[i], -220, y, 310, 29, Color.white).alignment = TextAlignmentOptions.Left;
            bool binding = i == 4 || i == 5;
            values[i] = Text(layout, "", binding ? 115 : 174, y, binding ? 250 : 265, 26, GosuPalette.Gold);
            if (binding)
                Action("Rebind", 337, y, 132, () => { capture = row; captureFrame = Time.frameCount; EventSystem.current.SetSelectedGameObject(null); Refresh(); });
            else
            {
                Action("-", 4, y, 66, () => Change(row, -1));
                Action("+", 344, y, 66, () => Change(row, 1));
            }
        }
        hint = Text(layout, "", 0, -316, 930, 22, GosuPalette.Lilac);
        Action("Defaults", -280, -388, 200, () => { draft = GosuSettings.Defaults(); Refresh(); });
        Action("Calibrate", 0, -388, 230, BeginCalibration);
        var done = Action("Save & back", 280, -388, 220, Close, true);
        EventSystem.current.SetSelectedGameObject(done.gameObject);
        Refresh();
        Fit();
        layout.gameObject.AddComponent<ScreenReveal>();
    }

    void Refresh()
    {
        AudioListener.volume = draft.master / 100f;
        MenuSounds.PreviewGain = draft.EffectsGain;
        click.volume = .45f * draft.EffectsGain;
        string[] items = { draft.master + "%", draft.music + "%", draft.effects + "%", draft.latency.ToString("+0;-0;0") + " ms",
            draft.first.ToString(), draft.second.ToString(), $"{draft.width} x {draft.height}",
            draft.fullscreen ? "On" : "Off", draft.reduced ? "On" : "Off", "Skin / " + draft.hitSound };
        for (int i = 0; i < items.Length; i++) values[i].text = i == capture ? "Press a key" : items[i];
        hint.text = capture >= 0 ? "Choose a different key for each hand. Esc cancels." :
            "Positive offset delays notes from the next start. Display changes apply in builds.";
    }

    void Change(int row, int delta)
    {
        switch (row)
        {
            case 0: draft.master = Mathf.Clamp(draft.master + delta * 5, 0, 100); break;
            case 1: draft.music = Mathf.Clamp(draft.music + delta * 5, 0, 100); break;
            case 2: draft.effects = Mathf.Clamp(draft.effects + delta * 5, 0, 100); break;
            case 3: draft.latency = Mathf.Clamp(draft.latency + delta * 5, -250, 250); break;
            case 6:
                int index = sizes.IndexOf(new Vector2Int(draft.width, draft.height));
                var size = sizes[(index + delta + sizes.Count) % sizes.Count];
                draft.width = size.x;
                draft.height = size.y;
                break;
            case 7: draft.fullscreen = !draft.fullscreen; break;
            case 8: draft.reduced = !draft.reduced; break;
            case 9:
                draft.hitSound = (GosuSettings.Sample)(((int)draft.hitSound + delta + 3) % 3);
                break;
        }
        Refresh();
        if (row == 2 || row == 9) click.PlayOneShot(draft.HitClip());
    }

    void BeginCalibration()
    {
        if (draft.master == 0 || draft.effects == 0) { hint.text = "Raise master and sound effects volume to hear the clicks."; return; }
        samples.Clear();
        measuring = true;
        beats = 0;
        nextTick = Time.realtimeSinceStartupAsDouble + .45;
        hint.text = "Listen for two clicks, then tap F with six clicks. Esc cancels.";
    }

    void StopInput()
    {
        capture = -1;
        measuring = false;
        click.Stop();
        Refresh();
    }

    void Fit()
    {
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(1, size.x / 960, size.y / 930);
    }

    void Update()
    {
        Fit();
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (capture >= 0 || measuring) StopInput();
            else Close();
            return;
        }
        if (capture >= 0 && Time.frameCount != captureFrame)
        {
            foreach (var key in kb.allKeys)
            {
                if (!key.wasPressedThisFrame || key.keyCode == Key.None) continue;
                if (key.keyCode == (capture == 4 ? draft.second : draft.first))
                {
                    hint.text = "Already assigned. Choose another key.";
                    return;
                }
                if (capture == 4) draft.first = key.keyCode;
                else draft.second = key.keyCode;
                StopInput();
                break;
            }
        }
        if (!measuring) return;
        // The DSP clock is frozen in pause. Measure against actual unscaled click requests.
        double now = Time.realtimeSinceStartupAsDouble;
        if (now >= nextTick)
        {
            click.Play();
            lastTick = now;
            nextTick += .65;
            beats++;
            if (beats > 20) { StopInput(); hint.text = "Calibration timed out. Try again."; return; }
        }
        if (beats < 2 || !kb.fKey.wasPressedThisFrame) return;
        double error = now - lastTick;
        if (error > .325) error = now - nextTick;
        if (System.Math.Abs(error) > .25 || (beats == 2 && error >= 0)) return;
        samples.Add(error);
        hint.text = $"Tap F with each click     {samples.Count} / 6";
        if (samples.Count < 6) return;
        samples.Sort();
        draft.latency = Mathf.RoundToInt((float)((samples[2] + samples[3]) * 500));
        StopInput();
        hint.text = "Offset measured. Save to use it on your next start.";
    }

    void OnDisable() => MenuSounds.PreviewGain = null;

    void Close()
    {
        GosuSettings.Save(draft);
        closedFrame = Time.frameCount;
        gameObject.SetActive(false);
        owner.SetActive(true);
        EventSystem.current.SetSelectedGameObject(previous);
        Destroy(gameObject);
    }
}
