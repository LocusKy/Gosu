using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class SongBrowser : MonoBehaviour
{
    static readonly Color32 Lilac = GosuPalette.Lilac;
    static readonly Color32 Ink = GosuPalette.Ink;
    static readonly Color32 Muted = GosuPalette.Muted;
    TMP_FontAsset font;
    RectTransform layout;
    MenuSurface[] rows;
    readonly MenuSurface[] levels = new MenuSurface[3];

    TextMeshProUGUI title, artist;
    SongCatalog library;
    System.Action goBack;
    System.Action<int> startSong, listen;
    int current = -1, opened;
    float age;

    internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    internal TextMeshProUGUI Text(Transform parent, string value, float x, float y, float width, float size,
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

    internal MenuSurface Control(string name, float x, float y, float width, float height, bool primary, System.Action action, Transform parent = null)
    {
        var obj = Box(parent ? parent : layout, name, x, y, width, height).gameObject;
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

    void Panel(float x,float y,float w,float h,Color tint)
    {
        var image = Box(layout,"Panel",x,y,w,h).gameObject.AddComponent<Image>();
        image.color = tint;
        image.raycastTarget = false;
    }

    SongArtwork cover;
    TextMeshProUGUI sorting, length, previewNumber;
    int[] order;
    int mode;
    AudioSource source;
    readonly float[] spectrum = new float[128];
    readonly RectTransform[] bars = new RectTransform[24];

    ScrollRect scroll;
    RectTransform thumb;
    GameObject previewPage, recordsPage;
    TextMeshProUGUI recordsHeading, recordsTrack, personalBest, emptyRecords;
    readonly TextMeshProUGUI[,] cells = new TextMeshProUGUI[10,6];
    bool statsOpen;
    int page;
    readonly Button[] pages = new Button[3];
    RectTransform underline;
    const float Pitch = 111;

    void Page(int index)
    {
        page = index;
        previewPage.SetActive(index == 0);
        recordsPage.SetActive(index != 0);
        RefreshRecords();
        underline.anchoredPosition = new Vector2(((RectTransform)pages[index].transform).anchoredPosition.x,359);
        cover.canvasRenderer.SetAlpha(index == 0 ? 1f : .25f);
        for (int i = 0; i < pages.Length; i++)
            pages[i].GetComponentInChildren<TextMeshProUGUI>().color = i == index ? GosuPalette.Gold : Muted;
    }

    void BuildRecords(TMP_FontAsset heading)
    {
        var records = Box(layout,"Records page",0,0,0,0);
        recordsPage = records.gameObject;
        recordsTrack = Text(records,"",-431,298,650,38,Color.white,true,heading);
        recordsHeading = Text(records,"",-431,254,650,21,Lilac,true);
        emptyRecords = Text(records,"Finish a song on this difficulty to record a score.",-431,26,650,23,Muted);
        string[] labels = { "#", "Score", "Rank", "Accuracy", "Combo", "Date" };
        int[] widths = { 48, 150, 72, 132, 98, 150 };
        float x = -756;
        for (int c = 0; c < labels.Length; c++)
        {
            int width = widths[c];
            float center = x + width * .5f;
            Text(records,labels[c],center,205,width,19,Muted);
            for (int r = 0; r < cells.GetLength(0); r++)
                cells[r,c] = Text(records,"",center,162-r*35,width,21,Color.white);
            x += width;
        }
    }

    void RefreshRecords()
    {
        if (current < 0) return;
        var track = library.tracks[current];
        var board = ProgressStore.Find(SongCatalog.BoardId(track, activeMap), SongCatalog.Level);
        if (page == 0)
        {
            personalBest.text = board == null || board.top.Count == 0
                ? "No personal best yet"
                : $"{board.top[0].score:D8}    /    {board.top[0].accuracy:F2}%    /    {board.top[0].combo}x    /    {board.top[0].rank}";
            return;
        }
        bool leaderboard = page == 1;
        var entries = leaderboard ? board?.top : board?.recent;
        int count = entries?.Count ?? 0;
        recordsTrack.text = activeMap == null ? track.title : track.title + "   /   " + activeMap.title;
        recordsHeading.text = SongCatalog.Level + (leaderboard ? "   /   Local top 10" : "   /   Latest 10 clears");
        if (count > 0) recordsHeading.text += $"   /   Best rank {board.bestRank}   /   Clears {board.clears}";
        emptyRecords.gameObject.SetActive(count == 0);
        for (int r = 0; r < cells.GetLength(0); r++)
        {
            for (int c = 0; c < cells.GetLength(1); c++)
            {
                var cell = cells[r,c];
                cell.gameObject.SetActive(r < count);
                cell.color = leaderboard && r == 0 ? GosuPalette.Gold : c == 2 ? Lilac : Color.white;
            }
            if (r >= count) continue;
            var entry = entries[r];
            cells[r,0].text = (r+1).ToString("00");
            cells[r,1].text = entry.score.ToString("D8");
            cells[r,2].text = entry.rank;
            cells[r,3].text = entry.accuracy.ToString("F2") + "%";
            cells[r,4].text = entry.combo + "x";
            cells[r,5].text = entry.date;
        }
    }

    void OpenStats()
    {
        if (statsOpen) return;
        statsOpen = true;
        scroll.StopMovement();
        layout.gameObject.SetActive(false);
        PlayerStats.Open(transform, () =>
        {
            layout.gameObject.SetActive(true);
            statsOpen = false;
            opened = Time.frameCount;
        });
    }

    void BuildScroll()
    {
        var viewport = Box(layout,"Track viewport",342,36,866,560);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = Pitch;
        scroll.viewport = viewport;
        var list = Box(viewport,"Tracks",0,0,866,Mathf.Max(560,order.Length*Pitch+5));
        list.anchorMin = list.anchorMax = list.pivot = new Vector2(.5f,1);
        list.anchoredPosition = Vector2.zero;
        scroll.content = list;
        Panel(787,36,5,560,Ink);
        thumb = Box(layout,"Scroll position",787,36,5,560*560/list.sizeDelta.y);
        var indicator = thumb.gameObject.AddComponent<Image>();
        indicator.color = Lilac;
        indicator.raycastTarget = false;
    }

    void Position()
    {
        for(int i=0;i<order.Length;i++)
        {
            int id = order[i];
            rows[id].rectTransform.anchoredPosition = new Vector2(current==id ? -17 : 15,-58-i*Pitch);
        }
        scroll.StopMovement();
        float top = System.Array.IndexOf(order,current)*Pitch;
        float offset = Mathf.Clamp(scroll.content.anchoredPosition.y,top+Pitch+5-560,top);
        scroll.content.anchoredPosition = Vector2.up * Mathf.Clamp(offset,0,scroll.content.sizeDelta.y-560);
    }

    void Sort()
    {
        mode = (mode+1)%4;
        sorting.text = new[] {"Catalog","Title","Artist","Length"}[mode];
        System.Array.Sort(order,(a,b) =>
        {
            var x = library.tracks[a];
            var y = library.tracks[b];
            return mode switch
            {
                1 => string.CompareOrdinal(x.title,y.title),
                2 => string.CompareOrdinal(x.artist,y.artist),
                3 => Seconds(a).CompareTo(Seconds(b)),
                _ => a.CompareTo(b)
            };
        });
        Position();
    }

    void Step(int delta) => Select(order[(System.Array.IndexOf(order,current)+delta+order.Length)%order.Length]);

    int Seconds(int i)
    {
        var track = library.tracks[i];
        return Mathf.RoundToInt(track.clip ? track.clip.length : track.local?.seconds ?? 0);
    }
    string Length(int i) => $"{Seconds(i)/60}:{Seconds(i)%60:00}";

    public void Build(TMP_FontAsset heading, TMP_FontAsset body, SongCatalog catalog,
        System.Action back, System.Action<int> play, System.Action<int> preview, int initialTrack = 0)
    {
        font = body;
        library = catalog;
        goBack = back;
        startSong = play;
        listen = preview;
        cover = Box(transform,"Album backdrop",0,0,0,0).gameObject.AddComponent<SongArtwork>();
        cover.AsBackdrop();
        layout = Box(transform,"Library",0,0,1600,940);
        source = GetComponent<AudioSource>();
        var gold = GosuPalette.Gold;
        var panel = new Color32(42,28,62,237);
        var exit = Control("Back",-685,389,146,60,false,back);
        Text(exit.transform,"Back",0,0,124,26,Color.white);
        Text(layout,$"{catalog.tracks.Length:00}   TRACKS",92,389,200,23,gold,true);
        Text(layout,"SORT BY",282,389,130,19,Muted);
        sorting = Text(Control("Sort",444,389,179,55,false,Sort).transform,"Catalog",0,0,156,23,Color.white);
        var random = Control("Random",654,389,188,55,false,()=>Step(Random.Range(1,order.Length)));
        Text(random.transform,"Random",0,0,165,23,gold);
        Panel(360,333,790,2,panel);
        string[] names = { "Preview", "Leaderboard", "Personal plays" };
        for (int i=0;i<pages.Length;i++)
        {
            int tab = i;
            var obj = Box(layout,names[i],-520+i*173,389,171,58).gameObject;
            var hit = obj.AddComponent<Image>();
            hit.color = Color.clear;
            var button = pages[i] = obj.AddComponent<Button>();
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(()=>Page(tab));
            Text(obj.transform,names[i],0,0,163,22,Color.white);
        }
        underline = Box(layout,"Active tab",0,359,78,3);
        underline.gameObject.AddComponent<Image>().color = gold;
        var previewRoot = Box(layout,"Preview page",0,0,0,0);
        previewPage = previewRoot.gameObject;
        previewNumber = Text(previewRoot,"",-661,294,190,20,gold,true);
        length = Text(previewRoot,"",-467,294,176,22,Color.white,true);
        title = Text(previewRoot,"",-423,-75,668,69,Color.white,true,heading);
        artist = Text(previewRoot,"",-423,-139,668,30,Lilac,true);
        for(int i=0;i<bars.Length;i++)
        {
            bars[i] = Box(previewRoot,"Audio level",-754+i*8,-7,4,8);
            var image = bars[i].gameObject.AddComponent<Image>();
            image.color = gold;
            image.raycastTarget = false;
        }
        Text(previewRoot,"PERSONAL BEST",-662,-223,188,18,gold,true);
        personalBest = Text(previewRoot,"",-409,-223,318,21,Color.white,true);
        BuildRecords(heading);
        Page(0);
        var stats = Control("Player stats",-151,-224,165,52,false,OpenStats);
        Text(stats.transform,"Player stats",0,0,148,21,Lilac);
        BuildImportControls();
        rows = new MenuSurface[catalog.tracks.Length];
        order = new int[rows.Length];
        BuildScroll();
        for(int i=0;i<rows.Length;i++)
        {
            int id = order[i] = i;
            var track = catalog.tracks[i];
            var row = rows[i] = Control(track.title,0,0,782,96,false,()=>Select(id));
            row.transform.SetParent(scroll.content,false);
            row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f,1);
            var sleeve = Box(row.transform,"Thumbnail",-293,0,92,76);
            if (!track.artwork)
                Text(sleeve,"LOCAL",0,0,85,18,Lilac);
            else Box(sleeve,"Cover",0,0,0,0).gameObject.AddComponent<SongArtwork>().Show(track);
            Text(row.transform,track.title,20,15,469,32,Color.white,true,heading);
            Text(row.transform,track.artist,20,-19,469,21,Muted,true);
            Text(row.transform,Length(i),306,0,95,25,Muted);
        }
        Panel(0,-274,1510,2,panel);
        Text(layout,"Difficulty",-653,-348,204,34,Lilac,true,heading);
        for (int i = 0; i < levels.Length; i++)
        {
            int choice = i;
            var tab = levels[i] = Control(((Difficulty)i).ToString(), -476 + 169 * i, -348, 157, 69, false, () => SetLevel(choice));
            Text(tab.transform, tab.name, 0, 0, 125, 25, Color.white);
        }
        SetLevel((int)SongCatalog.Level);
        var launch = Control("Play", 568, -348, 348, 86, true, Launch);
        Text(launch.transform, "Play", 0, 0, 210, 37, Ink);
        BuildMapControls();
        Text(layout, "Enter   Play      Esc   Back", 570, -429, 380, 19, Muted);
        Select(Mathf.Clamp(initialTrack, 0, rows.Length - 1));
    }

    void OnEnable() => opened = Time.frameCount;

    void SetLevel(int index)
    {
        SongCatalog.Level = (Difficulty)index;
        LoadMaps();
        for (int i = 0; i < levels.Length; i++)
        {
            levels[i].Init(i == index);
            levels[i].GetComponentInChildren<TextMeshProUGUI>().color = i == index ? (Color)Ink : Color.white;
        }
    }

    void Select(int index)
    {
        if (current == index) return;
        current = index;
        LoadMaps();
        var track = library.tracks[index];
        title.text = track.title;
        artist.text = track.artist;
        cover.Show(track);
        length.text = "Length   " + Length(index);
        previewNumber.text = $"TRACK   {index+1:00} / {rows.Length:00}";
        Position();
        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = i == index;
            rows[i].Init(selected);
            foreach (var t in rows[i].GetComponentsInChildren<TextMeshProUGUI>())
                t.color = selected ? Ink : t.fontSizeMax > 28 ? Color.white : Muted;
        }
        age = 0;
        Audition(index);
    }

    void Update()
    {
        if (!layout || statsOpen || mapEditor || preparingMap) return;
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1620, size.y / 960);
        if (dialog)
        {
            if (!busy && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Dismiss();
            return;
        }
        age = GosuSettings.Current.reduced ? 1 : age + Time.unscaledDeltaTime;
        if (!GosuSettings.Current.reduced && source) source.GetSpectrumData(spectrum,0,FFTWindow.Hanning);
        for(int i=0;i<bars.Length;i++)
        {
            float level = GosuSettings.Current.reduced ? .25f : Mathf.Clamp01(Mathf.Sqrt(spectrum[i+1])*5);
            bars[i].localScale = new Vector3(1,.6f+4*level,1);
        }
        float fraction = scroll.content.anchoredPosition.y / scroll.content.sizeDelta.y;
        thumb.anchoredPosition = new Vector2(787,316-thumb.sizeDelta.y*.5f-560*fraction);
        var active = rows[current].rectTransform;
        active.anchoredPosition = new Vector2(-17+32*Mathf.Exp(-12*age),active.anchoredPosition.y);
        var key = Keyboard.current;
        if (key == null || opened == Time.frameCount) return;
        if (key.escapeKey.wasPressedThisFrame) goBack();
        else if (key.leftArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 2) % 3);
        else if (key.rightArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 1) % 3);
        else if (key.upArrowKey.wasPressedThisFrame) Step(-1);
        else if (key.downArrowKey.wasPressedThisFrame) Step(1);
        else if (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame) Launch();
    }
}
