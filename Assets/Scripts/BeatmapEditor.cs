using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static GosuPalette;
using static SongBrowser;

internal sealed class BeatmapEditor : MonoBehaviour
{
    public Beatmap Map { get; private set; }
    public float TimeSeconds { get; private set; }
    public float Length => audioTrack.clip.length;
    public int Selected { get; private set; } = -1;
    public int Tool { get; private set; }
    public float Step => divisions[grid] == 0 ? 0 : 60f / Map.bpm / divisions[grid];
    float Increment => Step > 0 ? Step : .01f;
    readonly int[] divisions = { 1, 2, 3, 4, 6, 8, 0 };
    int grid = 3;
    Action<bool> close;
    AudioSource audioTrack;
    SongBrowser ui;
    BeatmapTimeline timeline;
    BeatmapField field;
    TMP_InputField nameBox;
    TextMeshProUGUI difficultyRating;
    TextMeshProUGUI clock, play, snap, selected, timing, duration, location, message, count, type;
    readonly MenuSurface[] tools = new MenuSurface[3];
    readonly string[] kinds = { "Circle", "Slider", "Fake" };
    bool playing;
    int lastEditFrame = -1;
    float discardUntil;

    TextMeshProUGUI Label(string text, float x, float y, float width, float size, Color tint) =>
        ui.Text(transform, text, x, y, width, size, tint);

    TextMeshProUGUI Button(string text, float x, float y, float w, Action click, bool primary = false)
    {
        var surface = ui.Control(text, x, y, w, 51, primary, click, transform);
        return ui.Text(surface.transform, text, 0, 0, w - 18, 22, primary ? (Color)Ink : Color.white);
    }

    void Scale()
    {
        var size = ((RectTransform)transform.parent).rect.size;
        transform.localScale = Vector3.one * Mathf.Min(size.x / 1620, size.y / 960);
    }

    public void Build(SongBrowser browser, SongCatalog.Track track, Beatmap map, Action<bool> onClose)
    {
        ui = browser;
        Map = map;
        close = onClose;
        Scale();
        gameObject.AddComponent<ScreenReveal>();
        audioTrack = gameObject.AddComponent<AudioSource>();
        audioTrack.playOnAwake = false;
        audioTrack.clip = track.clip;
        audioTrack.volume = GosuSettings.Current.music / 100f * .7f;
        Box(transform, "Veil", 0, 0, 6000, 6000).gameObject.AddComponent<Image>().color = new Color32(15,9,26,202);
        Button("Library", -684, 409, 152, Back);
        Label("BEATMAP", -515, 409, 158, 21, Gold);
        nameBox = ui.InputBox(transform, "Map name", map.title, -213, 409, 428, 58);
        nameBox.characterLimit = 44;
        nameBox.onEndEdit.AddListener(_ => CommitTitle());
        Button("Undo", 94, 409, 132, () => History(false));
        Button("Redo", 246, 409, 132, () => History(true));
        Button("Save", 406, 409, 147, () => Save(false));
        Button("Save & play", 631, 409, 254, () => Save(true), true);
        Label(track.title, -587, 308, 318, 31, Color.white).richText = false;
        Label($"{map.level}     /     {map.bpm:0.#} BPM", -587, 264, 314, 22, Lilac);
        difficultyRating = Label("", -587, 225, 300, 21, Gold);
        Label("PLACE", -587, 182, 295, 18, Muted);
        for (int i = 0; i < tools.Length; i++)
        {
            int k = i;
            var caption = Button($"{i+1}     {kinds[i]}", -587, 139-i*68, 267, () => SetTool(k));
            tools[i] = caption.transform.parent.GetComponent<MenuSurface>();
        }
        snap = Button("Snap", -587, -97, 267, CycleSnap);
        field = Box(transform, "Playfield", 0, 94, 800, 500).gameObject.AddComponent<BeatmapField>();
        field.Bind(this);
        selected = Label("", 587, 309, 320, 21, Gold);
        type = Button("Change type", 587, 253, 275, ConvertNote);
        Label("HIT TIME", 587, 188, 240, 18, Muted);
        timing = Stepper(143, d => Adjust(d, false));
        Label("SLIDER LENGTH", 587, 78, 260, 18, Muted);
        duration = Stepper(33, d => Adjust(d, true));
        location = Label("", 587, -32, 320, 21, Lilac);
        Button("Delete", 587, -100, 235, () => Delete(Selected)).color = Rose;
        Button("Start", -689, -210, 135, () => Seek(0));
        Button("<", -567, -210, 76, () => Seek(TimeSeconds - Increment));
        play = Button("Listen", -427, -210, 173, Toggle, true);
        Button(">", -285, -210, 76, () => Seek(TimeSeconds + Increment));
        clock = Label("", 0, -210, 456, 30, Color.white);
        count = Label("", 375, -210, 254, 21, Lilac);
        Label("SPACE   Play / pause", 631, -210, 264, 19, Muted);
        timeline = Box(transform, "Timeline", 0, -319, 1500, 116).gameObject.AddComponent<BeatmapTimeline>();
        timeline.Bind(this);
        message = Label("", 0, -425, 1510, 22, Gold);
        SetTool(0);
        Seek(map.offset);
        Hint();
    }

    TextMeshProUGUI Stepper(float y, Action<int> adjust)
    {
        Button("-", 467, y, 61, () => adjust(-1));
        Button("+", 707, y, 61, () => adjust(1));
        return Label("", 587, y, 170, 23, Color.white);
    }

    void Hint()
    {
        discardUntil = 0;
        message.text = "Click to place   /   Drag to move or draw a slider   /   Right click to delete   /   Scrub the lower strip to jump";
    }

    void CommitTitle()
    {
        lastEditFrame = Time.frameCount;
        Map.Rename(nameBox.text.Replace("<","").Replace(">",""));
        nameBox.SetTextWithoutNotify(Map.title);
        Refresh();
    }

    void SetTool(int k)
    {
        Tool = k;
        for (int i = 0; i < tools.Length; i++)
        {
            tools[i].Init(i == k);
            tools[i].GetComponentInChildren<TextMeshProUGUI>().color = i == k ? (Color)Ink : i == 2 ? (Color)Rose : Color.white;
        }
    }

    static string Stamp(float seconds) => TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss\.fff");
    void Draw()
    {
        clock.text = Stamp(TimeSeconds) + "   /   " + Stamp(Length);
        timeline.Refresh();
        field.Refresh();
    }

    void Refresh()
    {
        Draw();
        difficultyRating.text = $"Base   {ChartRating.Calculate(Map.notes, Map.level, 1, true):0.00} / 15 stars";
        count.text = $"{Map.notes.Count} notes" + (Map.Dirty ? "    /    Unsaved" : "");
        snap.text = Step > 0 ? $"Snap    1 / {divisions[grid]} beat" : "Snap    Off";
        bool has = Selected >= 0;
        var note = has ? Map.notes[Selected] : default;
        selected.text = has ? $"NOTE   {Selected+1:000}" : "SELECT A NOTE";
        type.text = has ? kinds[note.fake ? 2 : note.duration > 0 ? 1 : 0] + "    >" : "Change type";
        timing.text = has ? Stamp(note.time) : "-";
        duration.text = note.duration > 0 ? $"{note.duration:0.000} s" : "-";
        location.text = has ? $"X   {note.head.x:0.00}      Y   {note.head.y:0.00}" : "";
    }

    float Snap(float t)
    {
        if (t <= 0) return 0;
        if (Step > 0) t = Map.offset + Mathf.Round((t - Map.offset) / Step) * Step;
        return Mathf.Clamp(t, 0, Length);
    }

    void Pause()
    {
        audioTrack.Pause();
        playing = false;
        play.text = "Listen";
    }

    void Toggle()
    {
        if (playing) { Seek(TimeSeconds); return; }
        if (TimeSeconds >= Length - .001f) TimeSeconds = 0;
        audioTrack.timeSamples = Mathf.Clamp(Mathf.RoundToInt(TimeSeconds * audioTrack.clip.frequency), 0, audioTrack.clip.samples - 1);
        audioTrack.Play();
        playing = true;
        play.text = "Pause";
        Selected = -1;
        Refresh();
    }

    void CycleSnap()
    {
        grid = (grid + 1) % divisions.Length;
        if (Selected >= 0) Refresh();
        else Seek(TimeSeconds);
    }

    public void Seek(float seconds)
    {
        Pause();
        TimeSeconds = Snap(seconds);
        Selected = -1;
        Refresh();
    }

    public void Select(int index)
    {
        Pause();
        Selected = index;
        TimeSeconds = Map.notes[index].time;
        Refresh();
    }

    public void Put(int index, SongChart.Item item)
    {
        if (index < 0)
        {
            item.time = Snap(item.time);
            if (item.duration > 0) item.duration = Mathf.Min(item.duration, Length - item.time);
        }
        if (item.time >= Length || (item.duration > 0 && item.time + item.duration > Length))
        {
            message.text = "Move the note earlier so it fits inside the recording.";
            return;
        }
        for (int i = 0; i < Map.notes.Count; i++)
            if (i != index && Mathf.Abs(Map.notes[i].time - item.time) < .001f)
            {
                message.text = "This beat already has a note. Step forward or change snap.";
                return;
            }
        Hint();
        Select(Map.Put(index, item));
        MenuSounds.Play(MenuSounds.Cue.Place);
    }

    void Adjust(int direction, bool length)
    {
        if (Selected < 0) return;
        var note = Map.notes[Selected];
        if (length)
        {
            if (note.duration <= 0) return;
            note.duration = Mathf.Max(.01f, note.duration + direction * Increment);
        }
        else note.time = Snap(note.time + direction * Increment);
        Put(Selected, note);
    }

    void ConvertNote()
    {
        if (Selected < 0) return;
        var note = Map.notes[Selected];
        if (!note.fake && note.duration == 0)
        {
            note.duration = 60f / Map.bpm;
            note.tail = note.head + Vector2.right * (note.head.x > 0 ? -1.8f : 1.8f);
        }
        else
        {
            note.fake = note.duration > 0;
            note.duration = 0;
        }
        Put(Selected, note);
    }

    public void Delete(int index)
    {
        if (index < 0) return;
        Map.Remove(index);
        MenuSounds.Play(MenuSounds.Cue.Remove);
        Selected = -1;
        Hint();
        Refresh();
    }

    void History(bool redo)
    {
        if (!(redo ? Map.Redo() : Map.Undo())) return;
        Selected = -1;
        nameBox.SetTextWithoutNotify(Map.title);
        Hint();
        Refresh();
    }

    void Save(bool launch)
    {
        CommitTitle();
        if (!Map.Save(Length, out var error)) { message.text = error; return; }
        discardUntil = 0;
        MenuSounds.Play(MenuSounds.Cue.Save);
        message.text = "Saved locally    /    " + Map.title;
        Refresh();
        if (launch) Exit(true);
    }

    void Back()
    {
        if (Map.Dirty && Time.unscaledTime >= discardUntil)
        {
            discardUntil = Time.unscaledTime + 4;
            message.text = "Unsaved edits. Save first or press Library again within 4 seconds to discard.";
            return;
        }
        Exit(false);
    }

    void Exit(bool launch)
    {
        audioTrack.Stop();
        gameObject.SetActive(false);
        Destroy(gameObject);
        close(launch);
    }

    void Update()
    {
        Scale();
        if (discardUntil > 0 && Time.unscaledTime >= discardUntil) Hint();
        if (playing)
        {
            if (!audioTrack.isPlaying) { TimeSeconds = Length; Pause(); }
            else TimeSeconds = (float)audioTrack.timeSamples / audioTrack.clip.frequency;
            Draw();
        }
        var k = Keyboard.current;
        if (k == null || nameBox.isFocused || lastEditFrame == Time.frameCount) return;
        if (k.ctrlKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed)
        {
            if (k.zKey.wasPressedThisFrame) History(k.shiftKey.isPressed);
            if (k.yKey.wasPressedThisFrame) History(true);
            if (k.sKey.wasPressedThisFrame) Save(false);
        }
        else if (k.escapeKey.wasPressedThisFrame) Back();
        else if (k.spaceKey.wasPressedThisFrame) Toggle();
        else if (k.deleteKey.wasPressedThisFrame) Delete(Selected);
        else if (k.leftArrowKey.wasPressedThisFrame) Seek(TimeSeconds - Increment);
        else if (k.rightArrowKey.wasPressedThisFrame) Seek(TimeSeconds + Increment);
        else if (k.digit1Key.wasPressedThisFrame) SetTool(0);
        else if (k.digit2Key.wasPressedThisFrame) SetTool(1);
        else if (k.digit3Key.wasPressedThisFrame) SetTool(2);
    }
}
