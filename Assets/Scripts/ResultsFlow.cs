using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class ResultsFlow
{
    internal static IEnumerator WaitForFinish(SongManager song)
    {
        var source = song.audioSource;
        var clip = source.clip;
        if (!clip) yield break;

        // A scheduled source can report playing before the first sample.
        // Paused playback alone must not end a run.
        while (song.Paused || AudioSettings.dspTime < song.songStartDSPTime ||
               source.isPlaying || source.timeSamples > 0 ||
               song.songTime * source.pitch < clip.length)
            yield return null;

        // Note.Update continues against DSP time past the last audio sample.
        // Let it award every late hit or miss, including the last spawned note.
        while (Object.FindAnyObjectByType<Note>() != null)
            yield return null;
        while (song.Paused) yield return null;
        song.Finished = true;
        bool best = song.CompleteRun();
        yield return new WaitForSecondsRealtime(.5f);

        Show(clip, false, best);
    }

    internal static IEnumerator Failure(SongManager song)
    {
        var source = song.audioSource;
        float volume = source.volume;
        var notes = Object.FindObjectsByType<Note>();
        bool reduced = GosuSettings.Current.reduced;
        foreach (var note in notes)
        {
            note.enabled = false;
            var ring = note.GetComponentInChildren<ApproachRing>();
            if (ring) ring.enabled = false;
            // Bind world-space rails to the falling note, including partially tracked sliders.
            foreach (var line in note.GetComponentsInChildren<LineRenderer>())
            {
                if (!line.enabled || !line.useWorldSpace) continue;
                line.useWorldSpace = false;
                for (int i = 0; i < line.positionCount; i++)
                    line.SetPosition(i, line.transform.InverseTransformPoint(line.GetPosition(i)));
            }
        }
        var fade = Show(source.clip, true);
        var view = fade.GetComponent<ResultsView>();
        fade.alpha = 0;
        fade.interactable = false;
        float pitch = source.pitch;
        float duration = reduced ? 1.3f : 3.2f;
        var origins = new Vector3[notes.Length];
        for (int i = 0; i < notes.Length; i++) origins[i] = notes[i].transform.position;
        // A brief impact, then a slow outward drift from the miss. Only the
        // finished song is slowed, leaving the global DSP clock alone.
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = time / duration;
            view.Peek(t);
            source.pitch = pitch * Mathf.SmoothStep(1, .16f, t / .84f);
            source.volume = volume * (1 - Mathf.SmoothStep(0, 1, t));
            fade.alpha = Mathf.SmoothStep(0, 1, (t - .36f) / .64f);
            if (!reduced)
            {
                for (int i = 0; i < notes.Length; i++)
                {
                    if (!notes[i]) continue;
                    var piece = notes[i].transform;
                    var delta = origins[i] - song.LastMiss;
                    float delay = Mathf.Min(.16f, delta.magnitude * .025f);
                    float u = Mathf.Clamp01((t - delay) / (1 - delay));
                    float drift = 1 - Mathf.Pow(1 - u, 3);
                    piece.position = origins[i] + delta.normalized * (.95f * drift)
                        + Vector3.up * (.35f * drift - 5.2f * u * u);
                    piece.localRotation = Quaternion.Euler(0, 0, -delta.x * 6 * drift);
                }
            }
            yield return null;
        }
        source.Stop();
        source.pitch = pitch;
        foreach (var note in notes) if (note) Object.Destroy(note.gameObject);
        fade.alpha = 1;
        fade.interactable = true;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(fade.GetComponentInChildren<Button>().gameObject);
    }

    static CanvasGroup Show(AudioClip clip, bool failed, bool best = false)
    {
        var stats = GameManager.Instance;
        if (!stats) return null;
        var catalog = SongCatalog.Load();
        int index = System.Array.FindIndex(catalog.tracks, track => track.clip == clip);
        string title = index >= 0 ? catalog.tracks[index].title : clip.name;
        var body = stats.scoreText.font;
        var heading = catalog.resultsHeading ? catalog.resultsHeading : body;

        var root = new GameObject(failed ? "Failed" : "Results", typeof(RectTransform), typeof(Canvas));
        root.layer = stats.scoreText.gameObject.layer;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        var backdrop = new GameObject("Orbit field", typeof(RectTransform), typeof(CanvasRenderer));
        backdrop.layer = root.layer;
        var rect = (RectTransform)backdrop.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        if (failed) backdrop.AddComponent<Image>().color = GosuPalette.Night;
        else
        {
            backdrop.AddComponent<MenuBackdrop>();
            if (index >= 0 && catalog.tracks[index].artwork)
            {
                var art = new GameObject("Results cover", typeof(RectTransform), typeof(CanvasRenderer));
                art.layer = root.layer;
                art.transform.SetParent(root.transform, false);
                var cover = art.AddComponent<SongArtwork>();
                cover.AsBackdrop();
                cover.Show(catalog.tracks[index]);
            }
        }

        var controls = root.AddComponent<CanvasGroup>();
        bool leaving = false;
        void Navigate(bool retry, bool browse)
        {
            if (leaving) return;
            leaving = true;
            controls.interactable = false;
            if (retry)
            {
                SongCatalog.Retry(clip);
                SceneManager.LoadSceneAsync("gosu");
            }
            else if (browse) MainMenu.ReturnToLibrary(Mathf.Max(index, 0));
            else SceneManager.LoadSceneAsync("MainMenu");
        }

        if (failed)
        {
            root.AddComponent<ResultsView>().BuildFailure(heading, body,
                () => Navigate(true, false), () => Navigate(false, true));
            return controls;
        }
        bool empty = stats.perfectHits + stats.greatHits + stats.goodHits + stats.okHits + stats.misses == 0;
        string rank = empty ? "D" : Rank(stats.CalculateAccuracy());
        var view = root.AddComponent<ResultsView>();
        view.Build(heading, body, title, index >= 0 ? catalog.tracks[index].artist : "", stats, rank,
            () => Navigate(true, false), () => Navigate(false, true), () => Navigate(false, false));
        view.ShowRecord(best);
        return controls;
    }

    internal static string Rank(float accuracy) =>
        accuracy >= 95 ? "S" : accuracy >= 90 ? "A" : accuracy >= 80 ? "B" :
        accuracy >= 70 ? "C" : "D";
}
