using UnityEngine;

public sealed class SongCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class Track
    {
        public string title;
        public string artist;
        public AudioClip clip;
    }

    public Track[] tracks;
    static AudioClip pending;

    public static SongCatalog Load() => Resources.Load<SongCatalog>("SongCatalog");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearPending() => pending = null;

    public void SelectForGameplay(int index)
    {
        pending = tracks[index].clip;
    }

    internal static AudioClip ConsumeSelection()
    {
        var clip = pending;
        pending = null;
        return clip;
    }
}
