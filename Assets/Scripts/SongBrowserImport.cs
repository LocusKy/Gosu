using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class SongBrowser
{
    RectTransform dialog;
    TextMeshProUGUI status;
    TMP_InputField songTitle, songArtist;
    SongCatalog.Track draft;
    Coroutine loading;
    bool busy;

    void Launch()
    {
        if (dialog || preparingMap || mapEditor || !library.tracks[current].clip) return;
        SongCatalog.SelectedMap = activeMap;
        startSong(current);
    }

    void Audition(int index)
    {
        if (loading != null) StopCoroutine(loading);
        var track = library.tracks[index];
        status.text = "";
        playLabel.text = track.local != null && !track.clip ? "Loading..." : "Play";
        if (track.local != null || Array.Exists(library.tracks, t => t.local != null && t.clip))
            listen(-1);
        foreach (var other in library.tracks)
            if (other != track && other.local != null) LocalSongs.Release(other);
        if (track.local == null) { listen(index); StartRequestedMap(index); return; }
        void Ready(string error)
        {
            if (current != index) return;
            if (error != null)
            {
                newMapIndex = -1;
                ratingFailed = true;
                DrawRatings();
                Page(0);
                playLabel.text = "Unavailable";
                status.text = error;
                return;
            }
            playLabel.text = "Play";
            RefreshRatings();
            status.text = $"{track.local.bpm:0.#} BPM     /     Offset {track.local.offset*1000:0} ms";
            listen(index);
            StartRequestedMap(index);
        }
        if (track.clip) Ready(null);
        else
        {
            status.text = "Loading recording...";
            loading = StartCoroutine(LocalSongs.Decode(track, Ready));
        }
    }

    void Pick(bool forMap)
    {
        if (dialog) return;
        importingForMap = forMap;
        opened = Time.frameCount;
        try
        {
            string path = SongPicker.Choose();
            if (string.IsNullOrEmpty(path)) return;
            Modal("Import Song");
            Text(dialog, "Analyzing rhythm...", 0, 0, 700, 32, Lilac);
            busy = true;
            StartCoroutine(Import(path));
        }
        catch (Exception e) { Error(e.Message); }
    }

    IEnumerator Import(string path)
    {
        yield return null;
        try { draft = LocalSongs.Stage(path, library); }
        catch (Exception e) { Error(e.Message); yield break; }
        yield return LocalSongs.Decode(draft, error =>
        {
            busy = false;
            if (error == null) Editor(draft);
            else Error(error);
        });
    }

    void Modal(string heading)
    {
        if (dialog) Destroy(dialog.gameObject);
        dialog = Box(layout, "Song dialog", 0, 0, 3600, 2400);
        dialog.gameObject.AddComponent<Image>().color = new Color32(18,10,30,249);
        dialog.gameObject.AddComponent<ScreenReveal>();
        Text(dialog, heading, 0, 260, 850, 62, Lilac, false, library.resultsHeading);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    void ButtonAt(string name, float x, bool primary, Action action)
    {
        var control = Control(name, x, -230, 218, 66, primary, action);
        control.transform.SetParent(dialog, false);
        Text(control.transform, name, 0, 0, 196, 24, primary ? (Color)Ink : Color.white);
    }

    TMP_InputField Field(string label, string value, float y)
    {
        Text(dialog, label, -326, y, 128, 27, Muted, true);
        return InputBox(dialog, label, value, 66, y, 630, 68);
    }

    internal TMP_InputField InputBox(Transform parent, string label, string value, float x, float y, float width, float height)
    {
        var rect = Box(parent, label, x, y, width, height);
        var bg = rect.gameObject.AddComponent<Image>();
        bg.color = new Color32(55, 37, 81, 255);
        var area = Box(rect, "Viewport", 0, 0, width - 38, height - 8);
        area.gameObject.AddComponent<RectMask2D>();
        var caption = Text(area, "", 0, 0, width - 38, 27, Color.white, true);
        caption.enableAutoSizing = false;
        caption.fontSize = 25;
        caption.rectTransform.sizeDelta = area.sizeDelta;
        caption.richText = false;
        caption.overflowMode = TextOverflowModes.Overflow;
        var field = rect.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = bg;
        field.textViewport = area;
        field.textComponent = caption;
        field.richText = false;
        field.characterLimit = 72;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.text = Clean(value);
        return field;
    }

    static string Clean(string value)
    {
        string clean = (value ?? "").Replace("<","").Replace(">","").Replace("\n"," ").Replace("\r"," ").Trim();
        return clean.Substring(0, Math.Min(72,clean.Length));
    }

    void Editor(SongCatalog.Track track)
    {
        Modal(draft == null ? "Manage song" : "Import Song");
        var info = track.local;
        Text(dialog, $"{info.bpm:0.#} BPM     /     Offset {info.offset*1000:0} ms", 0, 174, 780, 25, GosuPalette.Gold);
        songTitle = Field("Title", track.title, 77);
        songArtist = Field("Artist", track.artist, -14);
        var hint = Text(dialog, "Your original audio file stays untouched.", 0, -117, 900, 22, Muted);
        ButtonAt("Cancel", -249, false, Dismiss);
        if (draft == null) ButtonAt("Remove", 0, false, () => Confirm(track));
        ButtonAt("Save song", 249, true, () =>
        {
            string title = Clean(songTitle.text), artist = Clean(songArtist.text);
            if (title.Length == 0) { hint.text = "Enter a song title."; return; }
            try
            {
                LocalSongs.Save(track, title, artist.Length == 0 ? "Unknown artist" : artist);
                if (draft != null)
                {
                    var all = new List<SongCatalog.Track>(library.tracks) { track };
                    library.tracks = all.ToArray();
                    if (importingForMap) importedMapTrack = track.id;
                    draft = null;
                }
                Reopen(Array.IndexOf(library.tracks, track));
            }
            catch (Exception e) { hint.text = "Unable to save. " + e.Message; }
        });
    }

    void Confirm(SongCatalog.Track track)
    {
        Modal("Remove song?");
        Text(dialog,track.title,0,80,900,38,Color.white);
        Text(dialog,"Only the library copy will be removed. Your scores and original file stay safe.",0,-20,1130,25,Muted);
        ButtonAt("Cancel",-135,false,Dismiss);
        ButtonAt("Remove song",135,true,() =>
        {
            if (loading != null) StopCoroutine(loading);
            listen(-1);
            try
            {
                LocalSongs.Remove(track);
                var all = new List<SongCatalog.Track>(library.tracks);
                all.Remove(track);
                library.tracks = all.ToArray();
                Reopen(Mathf.Min(current, all.Count - 1));
            }
            catch (Exception e) { Error(e.Message); }
        });
    }

    void Reopen(int index)
    {
        busy = true;
        GetComponent<CanvasGroup>().interactable = false;
        MainMenu.ReturnToLibrary(index);
    }

    void Error(string message)
    {
        busy = false;
        Modal("Song unavailable");
        Text(dialog, message, 0, 30, 1150, 27, Color.white);
        ButtonAt("Close", 0, true, Dismiss);
    }

    void Dismiss()
    {
        if (busy) return;
        ClearDraft();
        importingForMap = false;
        dialog.gameObject.SetActive(false);
        Destroy(dialog.gameObject);
        dialog = null;
        opened = Time.frameCount;
    }

    void ClearDraft()
    {
        if (draft == null) return;
        try { LocalSongs.Remove(draft); }
        catch (Exception e) { Debug.LogWarning(e.Message); }
        draft = null;
    }

    void OnDestroy() => ClearDraft();
}
