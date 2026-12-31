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
        yield return new WaitForSecondsRealtime(.5f);

        Show(clip, false);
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
        fade.alpha = 0;
        fade.interactable = false;
        float duration = reduced ? .24f : 1.15f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = time / duration;
            source.volume = volume * (1 - Mathf.SmoothStep(0, 1, t));
            fade.alpha = reduced ? t : Mathf.SmoothStep(0, 1, (t - .32f) / .68f);
            if (!reduced)
            {
                for (int i = 0; i < notes.Length; i++)
                {
                    if (!notes[i]) continue;
                    var piece = notes[i].transform;
                    float side = i % 2 == 0 ? 1 : -1;
                    piece.position += new Vector3(side * (1 + i * .4f), 1.4f - 26 * time, 0) * Time.unscaledDeltaTime;
                    piece.Rotate(0, 0, side * 115 * Time.unscaledDeltaTime);
                }
            }
            yield return null;
        }
        source.Stop();
        foreach (var note in notes) if (note) Object.Destroy(note.gameObject);
        fade.alpha = 1;
        fade.interactable = true;
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(fade.GetComponentInChildren<Button>().gameObject);
    }

    static CanvasGroup Show(AudioClip clip, bool failed)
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
        else backdrop.AddComponent<MenuBackdrop>();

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
        root.AddComponent<ResultsView>().Build(heading, body, title, stats, rank,
            () => Navigate(true, false), () => Navigate(false, true), () => Navigate(false, false));
        return controls;
    }

    internal static string Rank(float accuracy) =>
        accuracy >= 95 ? "S" : accuracy >= 90 ? "A" : accuracy >= 80 ? "B" :
        accuracy >= 70 ? "C" : "D";
}
