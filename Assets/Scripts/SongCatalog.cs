using UnityEngine;

public sealed class SongCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class Track
    {
        [Tooltip("Stable progress key. Keep unchanged when editing metadata.")]
        public string id;
        public string title;
        public string artist;
        public AudioClip clip;
        public Texture2D artwork;
        [Tooltip("Leave at zero to use automatic tempo detection.")]
        public float bpmOverride;
    }

    public Track[] tracks;
    public TMPro.TMP_FontAsset resultsHeading;
    static AudioClip pending;
    public static Difficulty Level { get; set; } = Difficulty.Normal;

    public static SongCatalog Load() => Resources.Load<SongCatalog>("SongCatalog");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearPending()
    {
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
