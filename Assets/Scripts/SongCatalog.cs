using UnityEngine;

public sealed class SongCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class Track
    {
        [Tooltip("Stable progress key. Keep unchanged when editing metadata.")]
        public string id;
        [HideInInspector] public string fingerprint;
        [System.NonSerialized] internal LocalSongs.Info local;
        [System.NonSerialized] internal LocalSongs.Grid grid;
        public string title;
        public string artist;
        public AudioClip clip;
        public Texture2D artwork;
        [Tooltip("Leave at zero to use automatic tempo detection.")]
        public float bpmOverride;
    }

    public Track[] tracks;
    public Track[] importDefaults;
    public TMPro.TMP_FontAsset resultsHeading;
    static AudioClip pending;
    internal static Beatmap SelectedMap { get; set; }
    internal static string BoardId(Track track, Beatmap map) =>
        (map == null ? track.id : "custom-" + map.id) +
        (PlayMods.Active == 0 ? "" : "-mods-" + (int)PlayMods.Active);
    public static Difficulty Level { get; set; } = Difficulty.Normal;

    static SongCatalog runtime;

    public static SongCatalog Load()
    {
        if (runtime) return runtime;
        runtime = Instantiate(Resources.Load<SongCatalog>("SongCatalog"));
        runtime.hideFlags = HideFlags.DontUnloadUnusedAsset;
        LocalSongs.Restore(runtime);
        return runtime;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearPending()
    {
        runtime = null;
        SelectedMap = null;
        pending = null;
        Level = Difficulty.Normal;
    }

    public void SelectForGameplay(int index)
    {
        pending = tracks[index].clip;
    }

    internal static void Retry(AudioClip clip) => pending = clip;

    internal static AudioClip ConsumeSelection()
    {
        var clip = pending;
        pending = null;
        return clip;
    }
}
