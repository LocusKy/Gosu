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

        var stats = GameManager.Instance;
        if (!stats) yield break;
        var catalog = SongCatalog.Load();
        int index = System.Array.FindIndex(catalog.tracks, track => track.clip == clip);
        string title = index >= 0 ? catalog.tracks[index].title : clip.name;
        var body = stats.scoreText.font;
        var heading = catalog.resultsHeading ? catalog.resultsHeading : body;

        var root = new GameObject("Results", typeof(RectTransform), typeof(Canvas));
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
        backdrop.AddComponent<MenuBackdrop>();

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

        bool empty = stats.perfectHits + stats.greatHits + stats.goodHits + stats.okHits + stats.misses == 0;
        string rank = empty ? "D" : Rank(stats.CalculateAccuracy());
        root.AddComponent<ResultsView>().Build(heading, body, title, stats, rank,
            () => Navigate(true, false), () => Navigate(false, true), () => Navigate(false, false));
    }

    internal static string Rank(float accuracy) =>
        accuracy >= 95 ? "S" : accuracy >= 90 ? "A" : accuracy >= 80 ? "B" :
        accuracy >= 70 ? "C" : "D";
}
