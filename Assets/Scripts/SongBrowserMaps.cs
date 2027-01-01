using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class SongBrowser
{
    Beatmap activeMap;
    List<Beatmap> maps;
    BeatmapEditor mapEditor;
    bool preparingMap;
    TextMeshProUGUI mapName;
    MenuSurface editMap;
    readonly Dictionary<string, LocalSongs.Grid> grids = new();

    void BuildMapControls()
    {
        Text(layout, "BEATMAP", -700, -432, 120, 19, GosuPalette.Gold, true);
        mapName = Text(Control("Switch map", -425, -432, 410, 52, false, CycleMap).transform,
            "", 0, 0, 378, 22, Color.white);
        mapName.richText = false;
        Text(Control("New map", -100, -432, 195, 52, false, () => OpenMap(null)).transform,
            "New map", 0, 0, 172, 22, GosuPalette.Gold);
        editMap = Control("Edit map", 112, -432, 185, 52, false, () => OpenMap(activeMap));
        Text(editMap.transform, "Edit map", 0, 0, 157, 22, Lilac);
    }

    void LoadMaps()
    {
        if (current < 0) return;
        maps = Beatmap.LoadAll(library.tracks[current].id, SongCatalog.Level);
        ChooseMap(maps.Find(m => m.id == SongCatalog.SelectedMap?.id));
    }

    void ChooseMap(Beatmap map)
    {
        activeMap = map;
        SongCatalog.SelectedMap = map;
        string label = map == null ? "Automatic" : map.title;
        int position = map == null ? 1 : maps.IndexOf(map) + 2;
        mapName.text = maps.Count == 0 ? label : $"{position} / {maps.Count+1}     {label}     >";
        editMap.gameObject.SetActive(map != null);
        RefreshRecords();
    }

    void CycleMap()
    {
        int next = maps.IndexOf(activeMap) + 1;
        ChooseMap(next < maps.Count ? maps[next] : null);
    }

    void OpenMap(Beatmap map)
    {
        if (dialog || mapEditor || preparingMap) return;
        var track = library.tracks[current];
        if (!track.clip) return;
        scroll.StopMovement();
        listen(-1);
        EventSystem.current?.SetSelectedGameObject(null);
        StartCoroutine(PrepareMap(track, map));
    }

    IEnumerator PrepareMap(SongCatalog.Track track, Beatmap map)
    {
        preparingMap = true;
        layout.gameObject.SetActive(false);
        var notice = Text(transform, "Finding the beat...", 0, 0, 650, 32, GosuPalette.Gold);
        string error = null;
        if (map == null)
        {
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
                    catch (System.Exception e) { error = e.Message; break; }
                    if (!more) break;
                    yield return work.Current;
                }
                if (error == null) grids[track.id] = grid;
            }
            map = Beatmap.Create(track, SongCatalog.Level, grid.bpm, grid.offset);
            map.title = "My map " + (maps.Count + 1);
        }
        Destroy(notice.gameObject);
        preparingMap = false;
        if (error != null)
        {
            layout.gameObject.SetActive(true);
            Page(0);
            status.text = error;
            listen(current);
            yield break;
        }
        mapEditor = Box(transform, "Beatmap editor", 0, 0, 1600, 940).gameObject.AddComponent<BeatmapEditor>();
        mapEditor.Build(this, track, map, play =>
        {
            mapEditor = null;
            opened = Time.frameCount;
            layout.gameObject.SetActive(true);
            if (!map.Dirty) SongCatalog.SelectedMap = map;
            LoadMaps();
            if (play && activeMap != null) Launch();
            else listen(current);
        });
    }
}
