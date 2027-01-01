using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    static readonly Color32 Lilac = GosuPalette.Lilac;
    static readonly Color32 Ink = GosuPalette.Ink;
    CanvasGroup group;
    RectTransform content, homeLayout;
    SongArtwork homeCover;
    TextMeshProUGUI featuredTitle, featuredArtist;
    static int featured = 1;
    RectTransform[] bars;
    bool leaving;
    MainMenu controller;
    Button homePlay;
    TMP_FontAsset headingFont, bodyFont;
    SongCatalog catalog;
    CanvasGroup browser;
    AudioSource preview;
    Coroutine previewLoop;
    static int returnTrack = -1;

    public static void ReturnToLibrary(int track)
    {
        returnTrack = track;
        SceneManager.LoadSceneAsync("MainMenu");
    }

    // Keep the existing authored scene usable without requiring a scene migration.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        returnTrack = -1;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != "Assets/Scenes/MainMenu.unity") return;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.TryGetComponent<Canvas>(out var canvas)) continue;
            var play = canvas.transform.Find("PlayButton")?.GetComponent<Button>();
            var title = canvas.transform.Find("GameTitle")?.GetComponent<TextMeshProUGUI>();
            var background = canvas.transform.Find("Background");
            if (!play || !title || !background) continue;
            var menu = root.GetComponent<MainMenu>() ?? root.AddComponent<MainMenu>();
            if (!menu.group) menu.Build(canvas, background, title, play);
            return;
        }
    }

    static RectTransform Rect(string name, Transform parent, float width, float height, float y)
    {
        // Graphics can access their renderer immediately in OnEnable.
        var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer))
            .GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = Vector2.up * y;
        return rect;
    }

    void Build(Canvas canvas, Transform background, TextMeshProUGUI title, Button play)
    {
        var art = Rect("Orbit field", background, 0, 0, 0);
        art.anchorMin = Vector2.zero;
        art.anchorMax = Vector2.one;
        art.gameObject.AddComponent<MenuBackdrop>().raycastTarget = false;

        var home = Rect("Home", canvas.transform, 0, 0, 0);
        home.anchorMin = Vector2.zero;
        home.anchorMax = Vector2.one;
        homeCover = Rect("Featured cover", home, 0, 0, 0).gameObject.AddComponent<SongArtwork>();
        homeCover.AsBackdrop();
        homeLayout = Rect("Home layout", home, 1600, 920, 0);
        content = Rect("Menu", homeLayout, 720, 780, 0);
        content.anchoredPosition = Vector2.right * 404;
        group = home.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0;
        title.transform.SetParent(content, false);
        title.rectTransform.anchoredPosition = Vector2.up * 139;
        title.rectTransform.sizeDelta = new Vector2(800, 260);
        title.alignment = TextAlignmentOptions.Center;
        title.fontSize = 206;
        title.characterSpacing = -3;
        title.color = Lilac;
        title.raycastTarget = false;
        var depth = Instantiate(title, content);
        depth.name = "Wordmark depth";
        depth.transform.SetAsFirstSibling();
        depth.rectTransform.anchoredPosition += Vector2.down * 8;
        depth.color = new Color32(92, 54, 138, 255);

        bars = new RectTransform[9];
        for (int i = 0; i < bars.Length; i++)
        {
            var bar = Rect("Pulse", content, 7, 42, 291);
            bar.anchoredPosition += Vector2.right * ((i - 4) * 15);
            var image = bar.gameObject.AddComponent<Image>();
            image.color = GosuPalette.Gold;
            image.raycastTarget = false;
            bars[i] = bar;
        }

        play.transform.SetParent(content, false);
        var label = play.GetComponentInChildren<TextMeshProUGUI>();
        homePlay = play;
        headingFont = title.font;
        bodyFont = label.font;
        TextMeshProUGUI Caption(string text, float y, float size, Color tint)
        {
            var line = Rect("Feature", homeLayout, 680, size * 1.5f, y);
            line.anchoredPosition += Vector2.left * 404;
            var caption = line.gameObject.AddComponent<TextMeshProUGUI>();
            caption.font = size > 40 ? headingFont : bodyFont;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 20;
            caption.fontSizeMax = size;
            caption.color = tint;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.text = text;
            caption.raycastTarget = false;
            return caption;
        }
        Caption("F E A T U R E D    T R A C K", -191, 20, GosuPalette.Gold);
        featuredTitle = Caption("", -252, 67, Color.white);
        featuredArtist = Caption("", -310, 29, Lilac);
        Feature(SongCatalog.Load());
        Style(play, label, true);
        // A designer may already have connected Play in the open scene.
        bool connected = false;
        for (int i = 0; i < play.onClick.GetPersistentEventCount(); i++)
        {
            if (play.onClick.GetPersistentTarget(i) is MainMenu target &&
                play.onClick.GetPersistentMethodName(i) == nameof(PlayGame) &&
                play.onClick.GetPersistentListenerState(i) != UnityEngine.Events.UnityEventCallState.Off)
            {
                target.controller = this;
                connected = true;
            }
        }
        if (!connected) play.onClick.AddListener(PlayGame);

        var quitRect = Rect("Quit", content, 0, 0, 0);
        var quitImage = quitRect.gameObject.AddComponent<Image>();
        var quit = quitRect.gameObject.AddComponent<Button>();
        quit.targetGraphic = quitImage;
        var quitLabel = Instantiate(label, quitRect);
        quitLabel.text = "Quit";
        Style(quit, quitLabel, false);
        quit.onClick.AddListener(Quit);
        var settings = Instantiate(quit, content);
        settings.name = "Settings";
        settings.GetComponentInChildren<TextMeshProUGUI>().text = "Settings";
        settings.onClick = new Button.ButtonClickedEvent();
        settings.onClick.AddListener(() => SettingsPanel.Open(group.gameObject, bodyFont));
        quitRect.anchoredPosition = Vector2.down * 304;

        var events = EventSystem.current;
        if (events)
        {
            events.firstSelectedGameObject = play.gameObject;
            events.SetSelectedGameObject(play.gameObject);
            if (events.TryGetComponent<InputSystemUIInputModule>(out var input))
                input.deselectOnBackgroundClick = false;
        }
        if (returnTrack < 0)
            StartCoroutine(Fade(group, false));
        else
        {
            int index = returnTrack;
            returnTrack = -1;
            catalog = SongCatalog.Load();
            StartCoroutine(OpenBrowser(index));
        }
    }

    static void Style(Button button, TextMeshProUGUI label, bool primary)
    {
        var rect = (RectTransform)button.transform;
        rect.sizeDelta = new Vector2(390, primary ? 98 : 78);
        rect.anchoredPosition = Vector2.down * (primary ? 86 : 205);
        button.transition = Selectable.Transition.None;
        button.image.sprite = null;
        button.image.color = Color.clear;
        button.image.raycastTarget = false;
        label.fontSize = primary ? 42 : 31;
        label.color = primary ? Ink : new Color32(244, 235, 255, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        var face = Rect("Surface", rect, rect.sizeDelta.x, rect.sizeDelta.y, 0);
        face.SetAsFirstSibling();
        face.gameObject.AddComponent<MenuSurface>().Init(primary);
        button.gameObject.AddComponent<MenuFeedback>();
    }

    void Feature(SongCatalog library)
    {
        if (!library || library.tracks.Length == 0) return;
        var track = library.tracks[Mathf.Clamp(featured, 0, library.tracks.Length - 1)];
        homeCover.Show(track);
        featuredTitle.text = track.title;
        featuredArtist.text = track.artist;
    }

    void Update()
    {
        if (!content) return;
        var size = ((RectTransform)group.transform).rect.size;
        homeLayout.localScale = Vector3.one * Mathf.Min(size.x / 1620, size.y / 960);
        for (int i = 0; i < bars.Length; i++)
        {
            float envelope = 1 - Mathf.Abs(i - 4) / 5f;
            float wave = GosuSettings.Current.reduced ? 0 : Mathf.Sin(Time.unscaledTime * 4 + i * 1.4f);
            bars[i].localScale = new Vector3(1, .2f + envelope * (.72f + wave * .42f), 1);
        }
    }

    static IEnumerator Fade(CanvasGroup panel, bool exit, AudioSource fadingAudio = null)
    {
        var rect = (RectTransform)panel.transform;
        float start = panel.alpha;
        float volume = fadingAudio ? fadingAudio.volume : 0;
        bool reduced = GosuSettings.Current.reduced;
        float duration = reduced ? .09f : exit ? .18f : .34f;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / duration)
        {
            panel.alpha = Mathf.Lerp(start, exit ? 0 : 1, 1 - Mathf.Pow(1 - t, 3));
            if (fadingAudio) fadingAudio.volume = volume * (1 - t);
            rect.anchoredPosition = reduced ? Vector2.zero : Vector2.down * (20 * (1 - panel.alpha));
            yield return null;
        }
        panel.alpha = exit ? 0 : 1;
        rect.anchoredPosition = Vector2.zero;
    }

    public void PlayGame()
    {
        var menu = controller ? controller : this;
        if (!menu.group || menu.leaving || menu.browser) return;
        menu.catalog = SongCatalog.Load();
        if (!menu.catalog || menu.catalog.tracks == null || menu.catalog.tracks.Length == 0)
        {
            Debug.LogError("Missing or empty Resources/SongCatalog.");
            return;
        }
        menu.StopAllCoroutines();
        menu.StartCoroutine(menu.OpenBrowser(featured));
    }

    IEnumerator OpenBrowser(int initialTrack = 0)
    {
        leaving = true;
        group.interactable = false;
        if (group.alpha > 0) yield return Fade(group, true);
        group.gameObject.SetActive(false);
        var root = Rect("Song Selection", transform, 0, 0, 0);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        browser = root.gameObject.AddComponent<CanvasGroup>();
        browser.alpha = 0;
        preview = root.gameObject.AddComponent<AudioSource>();
        preview.playOnAwake = false;
        preview.spatialBlend = 0;
        preview.volume = 0;
        leaving = false;
        root.gameObject.AddComponent<SongBrowser>().Build(headingFont, bodyFont, catalog,
            () => CloseBrowser(-1), CloseBrowser, Preview, initialTrack);
        yield return Fade(browser, false);
    }

    void Preview(int index)
    {
        if (leaving) return;
        if (previewLoop != null) StopCoroutine(previewLoop);
        if (index < 0)
        {
            preview.Stop();
            preview.clip = null;
            preview.volume = 0;
            previewLoop = null;
            return;
        }
        featured = index;
        previewLoop = StartCoroutine(PlayExcerpt(catalog.tracks[index].clip));
    }

    IEnumerator PlayExcerpt(AudioClip clip)
    {
        // Keep auditioning isolated from the gameplay clock and source.
        while (preview.volume > 0)
        {
            preview.volume = Mathf.MoveTowards(preview.volume, 0, Time.unscaledDeltaTime * 4);
            yield return null;
        }
        preview.Stop();
        if (!clip || (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()))
        {
            Debug.LogError("Unable to load the selected preview.");
            yield break;
        }
        preview.clip = clip;
        float offset = Mathf.Min(30f, clip.length * .22f);
        float duration = Mathf.Min(18f, clip.length - offset);
        while (true)
        {
            preview.time = offset;
            preview.Play();
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                preview.volume = .35f * GosuSettings.Current.music / 100f * Mathf.Clamp01(Mathf.Min(t / .25f, (duration - t) / .55f));
                yield return null;
            }
            preview.volume = 0;
            preview.Stop();
            yield return null;
        }
    }

    void CloseBrowser(int index)
    {
        if (leaving || !browser) return;
        if (index >= 0 && !Application.CanStreamedLevelBeLoaded("gosu"))
        {
            Debug.LogError("Enable Assets/Scenes/gosu.unity in the active Build Profile.");
            return;
        }
        leaving = true;
        browser.interactable = false;
        StopAllCoroutines();
        previewLoop = null;
        StartCoroutine(LeaveBrowser(index));
    }

    IEnumerator LeaveBrowser(int index)
    {
        // Alpha can round to zero before the fade's final frame. Finish it
        // before destroying the panel so no coroutine writes to a dead group.
        yield return Fade(browser, true, preview);
        preview.Stop();
        Destroy(browser.gameObject);
        if (index >= 0)
        {
            catalog.SelectForGameplay(index);
            SceneManager.LoadSceneAsync("gosu");
            yield break;
        }
        Feature(catalog);
        group.gameObject.SetActive(true);
        group.interactable = true;
        EventSystem.current?.SetSelectedGameObject(homePlay.gameObject);
        leaving = false;
        yield return Fade(group, false);
    }

    void Quit()
    {
        if (leaving) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
