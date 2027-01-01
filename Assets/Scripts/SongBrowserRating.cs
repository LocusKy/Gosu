using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed partial class SongBrowser
{
    readonly TextMeshProUGUI[] levelStars = new TextMeshProUGUI[SongChart.LevelCount];
    readonly List<SongChart.Item>[] previews = new List<SongChart.Item>[SongChart.LevelCount];
    StarMeter meter;
    TextMeshProUGUI ratingLabel;
    Coroutine ratingWork;
    int previewIndex = -1;
    bool ratingFailed;

    void BuildRatings()
    {
        meter = Box(layout, "Difficulty stars", 162, -368, 386, 24).gameObject.AddComponent<StarMeter>();
        meter.Show(0);
        ratingLabel = Text(layout, "", 276, -327, 160, 25, GosuPalette.Gold);
        ratingLabel.name = "Star rating";
    }

    void RefreshRatings()
    {
        if (current < 0 || !meter) return;
        if (previewIndex != current)
        {
            if (ratingWork != null) StopCoroutine(ratingWork);
            ratingWork = null;
            previewIndex = current;
            ratingFailed = false;
            System.Array.Clear(previews, 0, previews.Length);
        }
        var track = library.tracks[current];
        if (track.clip && !ratingFailed && ratingWork == null && previews[0] == null)
            ratingWork = StartCoroutine(RateAutomatic(track));
        DrawRatings();
    }

    IEnumerator RateAutomatic(SongCatalog.Track track)
    {
        // Let rapid browsing settle before reading any audio or placing notes.
        yield return new WaitForSecondsRealtime(.12f);
        var grid = track.grid;
        if (grid == null && !grids.TryGetValue(track.id, out grid))
        {
            grid = new LocalSongs.Grid();
            if (track.clip.loadState == AudioDataLoadState.Unloaded) track.clip.LoadAudioData();
            while (track.clip.loadState == AudioDataLoadState.Loading) yield return null;
            using var work = LocalSongs.Analyze(track, track.clip, grid);
            while (true)
            {
                bool more;
                try { more = work.MoveNext(); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Cannot rate " + track.title + ": " + e.Message);
                    ratingFailed = true;
                    ratingWork = null;
                    DrawRatings();
                    yield break;
                }
                if (!more) break;
                yield return work.Current;
            }
            grids[track.id] = grid;
        }

        // Spread the difficulties across frames and generate the selected one first.
        int first = (int)SongCatalog.Level;
        for (int i = 0; i < previews.Length; i++)
        {
            int index = (first + i) % previews.Length;
            previews[index] = SongChart.Preview(track.clip, grid, (Difficulty)index);
            DrawRatings();
            yield return null;
        }
        ratingWork = null;
    }

    void DrawRatings()
    {
        for (int i = 0; i < levels.Length; i++)
        {
            var level = (Difficulty)i;
            bool selected = level == SongCatalog.Level;
            bool custom = selected && activeMap != null;
            var notes = custom ? activeMap.notes : previews[i];
            float value = ChartRating.Calculate(notes, level, PlayMods.Rate, custom);
            levelStars[i].color = selected ? Ink : GosuPalette.Gold;
            levelStars[i].text = notes == null ? (ratingFailed ? "-" : "...") : $"{value:0.00} stars";
            if (!selected) continue;
            ShowCounts(notes);
            meter.Show(value);
            ratingLabel.text = notes == null ? (ratingFailed ? "Unavailable" : "Rating...") : $"{value:0.00} / 15";
        }
    }
}
