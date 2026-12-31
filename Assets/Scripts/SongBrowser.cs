using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SongBrowser : MonoBehaviour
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

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    TextMeshProUGUI Text(Transform parent, string value, float x, float y, float width, float size,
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

    MenuSurface Control(string name, float x, float y, float width, float height, bool primary, System.Action action)
    {
        var obj = Box(layout, name, x, y, width, height).gameObject;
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

    void Position()
    {
        for(int i=0;i<order.Length;i++)
        {
            int id = order[i];
            rows[id].rectTransform.anchoredPosition = new Vector2(current==id ? 325 : 357,244-i*111);
        }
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

    int Seconds(int i) => library.tracks[i].clip ? Mathf.RoundToInt(library.tracks[i].clip.length) : 0;
    string Length(int i) => $"{Seconds(i)/60}:{Seconds(i)%60:00}";

    public void Build(TMP_FontAsset heading, TMP_FontAsset body, SongCatalog catalog,
        System.Action back, System.Action<int> play, System.Action<int> preview, int initialTrack = 0)
    {
        font = body;
        library = catalog;
        goBack = back;
        startSong = play;
        listen = preview;
        layout = Box(transform,"Library",0,0,1600,940);
        source = GetComponent<AudioSource>();
        var gold = GosuPalette.Gold;
        var panel = new Color32(42,28,62,237);
        var exit = Control("Back",-685,389,146,60,false,back);
        Text(exit.transform,"Back",0,0,124,26,Color.white);
        Text(layout,"Song select",-350,394,448,65,Lilac,true,heading);
        Text(layout,$"{catalog.tracks.Length:00}   TRACKS",92,389,200,23,gold,true);
        Text(layout,"SORT BY",282,389,130,19,Muted);
        sorting = Text(Control("Sort",444,389,179,55,false,Sort).transform,"Catalog",0,0,156,23,Color.white);
        var random = Control("Random",654,389,188,55,false,()=>Step(Random.Range(1,order.Length)));
        Text(random.transform,"Random",0,0,165,23,gold);
        Panel(0,333,1510,2,panel);
        Panel(-437,36,636,560,panel);
        cover = Box(layout,"Jacket",-437,174,636,284).gameObject.AddComponent<SongArtwork>();
        Panel(-640,274,188,43,Ink);
        previewNumber = Text(layout,"",-640,274,177,19,gold);
        title = Text(layout,"",-438,-8,586,45,Color.white,true,heading);
        artist = Text(layout,"",-490,-56,480,25,Muted,true);
        length = Text(layout,"",-193,-56,90,24,gold);
        for(int i=0;i<bars.Length;i++)
        {
            bars[i] = Box(layout,"Audio level",-325+i*7,68,4,8);
            var image = bars[i].gameObject.AddComponent<Image>();
            image.color = gold;
            image.raycastTarget = false;
        }
        Panel(-437,-96,582,2,new Color32(81,58,108,255));
        Text(layout,"PLAYER STATS",-598,-131,264,19,Lilac,true);
        Text(layout,"Coming soon",-227,-131,168,19,Muted);
        string[] future = {"Personal best","Leaderboard","Progression"};
        for(int i=0;i<3;i++)
        {
            float x = -636+i*199;
            Panel(x,-193,184,60,Ink);
            Text(layout,future[i],x,-193,168,21,Muted);
        }
        rows = new MenuSurface[catalog.tracks.Length];
        order = new int[rows.Length];
        for(int i=0;i<rows.Length;i++)
        {
            int id = order[i] = i;
            var track = catalog.tracks[i];
            var row = rows[i] = Control(track.title,0,0,782,96,false,()=>Select(id));
            Box(row.transform,"Cover",-293,0,107,72).gameObject.AddComponent<SongArtwork>().Show(i);
            Text(row.transform,track.title,20,15,469,32,Color.white,true,heading);
            Text(row.transform,track.artist,20,-19,469,21,Muted,true);
            Text(row.transform,Length(i),306,0,95,25,Muted);
        }
        Panel(0,-274,1510,2,panel);
        Text(layout,"Difficulty",-653,-348,204,34,Lilac,true,heading);
        Text(layout,$"{GosuSettings.Current.first} / {GosuSettings.Current.second} or click",157,-330,370,25,Color.white);
        Text(layout,"Hold and follow sliders",157,-366,370,21,Muted);
        for (int i = 0; i < levels.Length; i++)
        {
            int choice = i;
            var tab = levels[i] = Control(((Difficulty)i).ToString(), -476 + 169 * i, -348, 157, 69, false, () => SetLevel(choice));
            Text(tab.transform, tab.name, 0, 0, 125, 25, Color.white);
        }
        SetLevel((int)SongCatalog.Level);
        var launch = Control("Play", 568, -348, 348, 86, true, () => startSong(current));
        Text(launch.transform, "Play", 0, 0, 210, 37, Ink);
        Text(layout, "Up / Down    Song        Left / Right    Difficulty        Enter    Play        Esc    Back", 0, -438, 1290, 22, Muted);
        Select(Mathf.Clamp(initialTrack, 0, rows.Length - 1));
    }

    void OnEnable() => opened = Time.frameCount;

    void SetLevel(int index)
    {
        SongCatalog.Level = (Difficulty)index;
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
        var track = library.tracks[index];
        title.text = track.title;
        artist.text = track.artist;
        cover.Show(index);
        length.text = Length(index);
        previewNumber.text = $"PREVIEW   /   {index+1:00}";
        Position();
        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = i == index;
            rows[i].Init(selected);
            foreach (var t in rows[i].GetComponentsInChildren<TextMeshProUGUI>())
                t.color = selected ? Ink : t.fontSizeMax > 28 ? Color.white : Muted;
        }
        age = 0;
        listen(index);
    }

    void Update()
    {
        if (!layout) return;
        var size = ((RectTransform)transform).rect.size;
        layout.localScale = Vector3.one * Mathf.Min(size.x / 1620, size.y / 960);
        age = GosuSettings.Current.reduced ? 1 : age + Time.unscaledDeltaTime;
        if (!GosuSettings.Current.reduced && source) source.GetSpectrumData(spectrum,0,FFTWindow.Hanning);
        for(int i=0;i<bars.Length;i++)
        {
            float level = GosuSettings.Current.reduced ? .25f : Mathf.Clamp01(Mathf.Sqrt(spectrum[i+1])*5);
            bars[i].localScale = new Vector3(1,.6f+4*level,1);
        }
        var active = rows[current].rectTransform;
        active.anchoredPosition = new Vector2(325+32*Mathf.Exp(-12*age),active.anchoredPosition.y);
        var key = Keyboard.current;
        if (key == null || opened == Time.frameCount) return;
        if (key.escapeKey.wasPressedThisFrame) goBack();
        else if (key.leftArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 2) % 3);
        else if (key.rightArrowKey.wasPressedThisFrame) SetLevel(((int)SongCatalog.Level + 1) % 3);
        else if (key.upArrowKey.wasPressedThisFrame) Step(-1);
        else if (key.downArrowKey.wasPressedThisFrame) Step(1);
        else if (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame) startSong(current);
    }
}
