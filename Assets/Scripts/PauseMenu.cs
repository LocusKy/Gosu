using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-150)]
public sealed class PauseMenu : MonoBehaviour
{
    SongManager song;
    GameObject overlay;
    bool leaving, resuming;
    float previousScale;
    bool previousPause;

    void Awake() => song = GetComponent<SongManager>();

    void Update()
    {
        if (song.Finished || leaving || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (!song.Paused) Open();
        else if (!resuming) Resume();
    }

    static RectTransform Box(Transform parent, string name, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchoredPosition = Vector2.up * y;
        rect.sizeDelta = new Vector2(w,h);
        return rect;
    }

    static void Label(Transform parent, string text, float y, float size, Color tint, TMP_FontAsset font)
    {
        var label = Box(parent, "Label", y, 560, size * 1.6f).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = tint;
        label.raycastTarget = false;
    }

    internal void Open()
    {
        if (song.Paused || song.Finished || leaving) return;
        previousScale = Time.timeScale;
        previousPause = AudioListener.pause;
        song.Paused = true;
        // Listener pause freezes the DSP clock, including scheduled starts.
        AudioListener.pause = true;
        Time.timeScale = 0;
        var game = GameManager.Instance;
        var panel = Box(game.judgmentContainer, "Pause", 0, 0, 0);
        overlay = panel.gameObject;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        overlay.AddComponent<Image>().color = new Color32(9, 15, 29, 237);
        var body = game.scoreText.font;
        Label(panel, "Paused", 245, 88, new Color32(127,255,212,255), SongCatalog.Load().resultsHeading);
        Label(panel, SongCatalog.Level.ToString(), 164, 28, Color.white, body);
        string[] names = { "Resume", "Restart", "Song Selection", "Quit to Home" };
        for (int i = 0; i < names.Length; i++)
        {
            int choice = i;
            var obj = Box(panel, names[i], 66 - 99 * i, 430, 78).gameObject;
            var surface = obj.AddComponent<MenuSurface>();
            surface.Init(i == 0);
            var button = obj.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
            obj.AddComponent<MenuFeedback>();
            Label(obj.transform, names[i], 0, 32, i == 0 ? new Color32(16,21,34,255) : Color.white, body);
            button.onClick.AddListener(() => Choose(choice));
            if (i == 0) EventSystem.current.SetSelectedGameObject(obj);
        }
    }

    void Choose(int choice)
    {
        if (leaving || resuming) return;
        if (choice == 0) { Resume(); return; }
        leaving = true;
        var clip = song.audioSource.clip;
        song.audioSource.Stop();
        if (choice == 1)
        {
            SongCatalog.Retry(clip);
            SceneManager.LoadSceneAsync("gosu");
        }
        else if (choice == 2)
            MainMenu.ReturnToLibrary(Mathf.Max(0, System.Array.FindIndex(SongCatalog.Load().tracks, t => t.clip == clip)));
        else SceneManager.LoadSceneAsync("MainMenu");
        Restore();
        song.Paused = true;
    }

    void Resume() => StartCoroutine(Continue());

    IEnumerator Continue()
    {
        resuming = true;
        overlay.SetActive(false);
        Destroy(overlay);
        // Let the UI release finish before accepting gameplay events.
        yield return null;
        foreach (var note in FindObjectsByType<Note>())
        {
            if (!note.Tracking) continue;
            var hint = Box(GameManager.Instance.judgmentContainer, "Resume slider", 268, 600, 80);
            Label(hint, "Hold the slider to resume", 0, 32, Color.white, GameManager.Instance.scoreText.font);
            while (note && !note.ReadyToContinue())
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    Destroy(hint.gameObject);
                    Restore();
                    resuming = false;
                    Open();
                    yield break;
                }
                yield return null;
            }
            Destroy(hint.gameObject);
        }
        Restore();
        resuming = false;
    }

    void Restore()
    {
        Time.timeScale = previousScale;
        AudioListener.pause = previousPause;
        song.Paused = false;
    }

    void OnDisable()
    {
        if (song && song.Paused && !leaving) Restore();
    }
}
