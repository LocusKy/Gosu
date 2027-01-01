using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class SongBrowser
{
    static readonly string[] SortNames = { "Catalog", "Title", "Artist", "Length" };
    TextMeshProUGUI modsLabel;
    static string importedMapTrack;
    bool importingForMap;
    int newMapIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearMapRequest() => importedMapTrack = null;

    // Use the existing modal input guard so arrows and Enter can't launch a song behind a popup.
    RectTransform Popup(string caption, float x, float y, float width, float height)
    {
        scroll.StopMovement();
        EventSystem.current?.SetSelectedGameObject(null);
        dialog = Box(layout, caption, 0, 0, 5000, 4000);
        var shade = dialog.gameObject.AddComponent<Image>();
        shade.color = new Color32(10, 5, 23, 106);
        var outside = dialog.gameObject.AddComponent<Button>();
        outside.targetGraphic = shade;
        outside.transition = Selectable.Transition.None;
        outside.navigation = new Navigation { mode = Navigation.Mode.None };
        outside.onClick.AddListener(Dismiss);
        var panel = Box(dialog, "Options", x, y, width, height);
        panel.gameObject.AddComponent<Image>().color = new Color32(31, 18, 50, 255);
        panel.gameObject.AddComponent<ScreenReveal>();
        return panel;
    }

    void Option(Transform panel, string caption, float y, float width, Action action, bool active = false)
    {
        var control = Control(caption, 0, y, width, 54, active, () =>
        {
            Dismiss();
            action();
        }, panel);
        Text(control.transform, caption, 0, 0, width - 32, 23, active ? (Color)Ink : Color.white);
    }

    void SortMenu()
    {
        var panel = Popup("Sort choices", 444, 215, 245, 270);
        for (int i = 0; i < SortNames.Length; i++)
        {
            int index = i;
            Option(panel, SortNames[i], 93 - i * 62, 212, () => Sort(index), i == mode);
        }
    }

    void MapOptions(int index)
    {
        if (dialog || mapEditor || preparingMap || statsOpen) return;
        Select(index);
        var track = library.tracks[index];
        bool local = track.local != null;
        float height = 218 + (local ? 66 : 0) + (maps.Count > 0 ? 66 : 0);
        var panel = Popup("Beatmap options", -303, -380 + height / 2, 418, height);
        float y = height / 2 - 40;
        Text(panel, track.title, 0, y, 370, 23, Lilac).richText = false;
        if (maps.Count > 0)
        {
            y -= 66;
            Option(panel, "Switch map", y, 366, CycleMap);
        }
        if (activeMap != null && track.clip)
            Option(panel, "Edit map", y - 61, 366, () => OpenMap(activeMap));
        else Text(panel, activeMap == null ? "Automatic map   /   Read only" : "Loading audio...",
            0, y - 61, 375, 21, Muted);
        Option(panel, "New beatmap", y - 127, 366, ChooseAudio, true);
        if (local) Option(panel, "Manage song", y - 193, 366, () => Editor(track));
    }

    void ChooseAudio()
    {
        Modal("New beatmap");
        Text(dialog, "Choose audio for your " + SongCatalog.Level + " map", 0, 178, 850, 27, GosuPalette.Gold);
        Option(dialog, "Use this song", 90, 490, () => CreateFor(current), true);
        Text(dialog, library.tracks[current].title, 0, 33, 740, 23, Lilac).richText = false;
        Option(dialog, "Choose from library", -43, 490, () => BrowseAudio(0));
        Option(dialog, "Import new audio", -115, 490, () => Pick(true));
        ButtonAt("Cancel", 0, false, Dismiss);
    }

    void BrowseAudio(int first)
    {
        Modal("Choose a song");
        const int perPage = 5;
        int end = Mathf.Min(order.Length, first + perPage);
        for (int i = first; i < end; i++)
        {
            int index = order[i];
            var track = library.tracks[index];
            Option(dialog, track.title + "    /    " + track.artist, 152 - (i - first) * 70, 965,
                () => CreateFor(index), current == index);
        }
        if (first > 0) ButtonAt("Previous", -250, false, () => BrowseAudio(first - perPage));
        ButtonAt("Cancel", 0, false, Dismiss);
        if (end < order.Length) ButtonAt("Next", 250, false, () => BrowseAudio(end));
    }

    void CreateFor(int index)
    {
        newMapIndex = index;
        if (index != current) Select(index);
        else if (library.tracks[index].clip) StartRequestedMap(index);
        else Audition(index);
    }

    void StartRequestedMap(int index)
    {
        if (newMapIndex != index) return;
        newMapIndex = -1;
        OpenMap(null);
    }

    void RefreshMods()
    {
        int count = 0;
        foreach (var flag in PlayMods.Options) if (PlayMods.Has(flag)) count++;
        modsLabel.text = count == 0 ? "Modifiers" : count <= 2 ? "Mods   " + PlayMods.Summary : $"Modifiers  ({count})";
        modsLabel.color = count == 0 ? Lilac : GosuPalette.Gold;
        RefreshRatings();
        RefreshRecords();
    }

    void Modifiers()
    {
        Modal("Modifiers");
        Text(dialog, "Each combination has its own local scores.", 0, 185, 940, 24, Muted);
        var buttons = new MenuSurface[PlayMods.Options.Length];
        var labels = new TextMeshProUGUI[buttons.Length];
        var details = new TextMeshProUGUI[buttons.Length];
        var summary = Text(dialog, "", 0, -170, 950, 23, GosuPalette.Gold);
        void Refresh()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = PlayMods.Has(PlayMods.Options[i]);
                buttons[i].Init(on);
                labels[i].text = PlayMods.Names[i] + (on ? "    ON" : "");
                labels[i].color = on ? Ink : Lilac;
                details[i].color = on ? Ink : Muted;
            }
            summary.text = PlayMods.Active == 0 ? "Standard play" : PlayMods.Summary;
            RefreshMods();
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var button = buttons[i] = Control(PlayMods.Names[i], i % 2 == 0 ? -243 : 243,
                107 - i / 2 * 98, 460, 84, false, () =>
                {
                    PlayMods.Toggle(PlayMods.Options[index]);
                    MenuSounds.Play(MenuSounds.Cue.Toggle);
                    Refresh();
                }, dialog);
            labels[i] = Text(button.transform, "", 0, 15, 390, 26, Lilac);
            details[i] = Text(button.transform, PlayMods.Descriptions[i], 0, -16, 395, 20, Muted);
        }
        ButtonAt("Clear mods", -126, false, () => { PlayMods.Reset(); Refresh(); });
        ButtonAt("Done", 126, true, Dismiss);
        Refresh();
    }
}
