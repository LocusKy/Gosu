using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
internal sealed class GosuSettings
{
    const string Storage = "Gosu.Settings.1";
    internal static GosuSettings Current { get; private set; } = new GosuSettings();
    public enum Sample { Normal, Soft, Drum }
    public Sample hitSound;
    internal AudioClip HitClip() => Resources.Load<AudioClip>(hitSound == Sample.Normal ? "GosuHit" : "Gosu" + hitSound);

    public int master = 100, music = 100, effects = 100, latency;
    internal float EffectsGain => Mathf.Clamp01(effects / 100f);
    public Key first = Key.Q, second = Key.W;
    public bool reduced, fullscreen;
    public int width, height;

    internal static GosuSettings Defaults() => new GosuSettings
    {
        width = Screen.currentResolution.width,
        height = Screen.currentResolution.height,
        fullscreen = true
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    internal static void Load()
    {
        Current = Defaults();
        if (PlayerPrefs.HasKey(Storage))
        {
            JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Storage), Current);
            Current.ApplyDisplay();
        }
        else
        {
            Current.width = Screen.width;
            Current.height = Screen.height;
            Current.fullscreen = Screen.fullScreen;
        }
        AudioListener.volume = Current.master / 100f;
    }

    void ApplyDisplay()
    {
        if (Application.isEditor || width <= 0 || height <= 0) return;
        Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    internal static void Save(GosuSettings next)
    {
        if (next.width != Current.width || next.height != Current.height || next.fullscreen != Current.fullscreen)
            next.ApplyDisplay();
        Current = next;
        PlayerPrefs.SetString(Storage, JsonUtility.ToJson(next));
        PlayerPrefs.Save();
        AudioListener.volume = next.master / 100f;
        var song = Object.FindAnyObjectByType<SongManager>();
        if (song) song.ApplyAudio();
        var spawner = Object.FindAnyObjectByType<NoteSpawner>();
        if (spawner) spawner.Bind();
    }
}
