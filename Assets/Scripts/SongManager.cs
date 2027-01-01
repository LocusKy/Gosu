
using UnityEngine;

// Publish this frame's DSP time before spawners, notes and rings read it.
[DefaultExecutionOrder(-100)]
public class SongManager : MonoBehaviour
{
    public AudioSource audioSource;
    public System.Collections.Generic.List<SongChart.Item> Chart { get; internal set; }
    internal Beatmap Custom { get; set; }
    public bool Paused { get; internal set; }
    public bool Finished { get; internal set; }

    public float bpm = 120f;
    public float beatOffset = 0.13f;
    public float approachTime = 0.8f;
    public float Approach => ApproachFor(bpm, approachTime);
    internal static float ApproachFor(float tempo, float seconds = .8f) =>
        seconds * Mathf.Lerp(1.07f, .93f, Mathf.InverseLerp(90, 190, tempo));
    internal float Stars { get; private set; }
    internal readonly System.Collections.Generic.List<Vector2> Orbits = new();

    public double songStartDSPTime;

    public float songTime { get; private set; }

    public float SecondsPerBeat
    {
        get { return 60f / bpm; }
    }

    float baseVolume;
    AudioSource feedback;
    AudioClip hit, miss, tail;
    Coroutine results;
    string progressId, songId;
    internal float Rate { get; private set; } = 1;
    Difficulty level;
    bool started;
    GameManager stats;

    internal bool CompleteRun()
    {
        if (!started) return false;
        started = false;
        return ProgressStore.Complete(progressId, level, stats, songId);
    }

    void KeepCombo()
    {
        if (started && stats) ProgressStore.KeepCombo(stats.maxCombo);
    }

    void OnApplicationQuit() => KeepCombo();
    void OnDisable() => KeepCombo();
    void OnApplicationPause(bool paused)
    {
        if (paused) KeepCombo();
    }

    internal void TailFeedback() => feedback.PlayOneShot(tail, .36f);

    internal Vector3 LastMiss { get; set; }

    internal void Fail()
    {
        if (Finished) return;
        Finished = true;
        KeepCombo();
        if (results != null) StopCoroutine(results);
        StartCoroutine(ResultsFlow.Failure(this));
    }
    // Snapshot calibration per run so editing it during a hold cannot move the target.
    public double ChartTime => (AudioSettings.dspTime - songStartDSPTime - latency) * Rate;
    double latency;

    internal void ApplyAudio()
    {
        audioSource.volume = baseVolume * GosuSettings.Current.music / 100f;
        feedback.volume = GosuSettings.Current.EffectsGain;
        hit = GosuSettings.Current.HitClip();
    }

    internal void Feedback(bool success) => feedback.PlayOneShot(success ? hit : miss, success ? .32f : .45f);

    void Start()
    {
        stats = GameManager.Instance;
        level = SongCatalog.Level;
        var track = System.Array.Find(SongCatalog.Load().tracks, t => t.clip == audioSource.clip);
        songId = track?.id;
        Chart = PlayMods.TransformChart(Chart);
        Rate = PlayMods.Rate;
        audioSource.pitch = Rate;
        Stars = ChartRating.Calculate(Chart, level, Rate, Custom != null);
        progressId = track == null ? null : SongCatalog.BoardId(track, Custom);
        latency = GosuSettings.Current.latency / 1000.0;
        baseVolume = audioSource.volume;
        feedback = gameObject.AddComponent<AudioSource>();
        ApplyAudio();
        feedback.playOnAwake = false;
        tail = Resources.Load<AudioClip>("GosuTail");
        miss = Resources.Load<AudioClip>("GosuMiss");
        // Schedule the music to begin 1 second from now.
        songStartDSPTime = AudioSettings.dspTime + System.Math.Max(1.0, Approach / Rate - latency + .05);

        audioSource.PlayScheduled(songStartDSPTime);
        gameObject.AddComponent<PauseMenu>();
        results = StartCoroutine(ResultsFlow.WaitForFinish(this));
    }

    void Update()
    {
        if (Paused || Finished) return;
        if (!started && !string.IsNullOrEmpty(progressId) && AudioSettings.dspTime >= songStartDSPTime && audioSource.isPlaying)
        {
            started = true;
            ProgressStore.Begin();
        }
        double elapsedTime = ChartTime;

        // Custom charts may start on sample zero. Run their approach rings during the DSP lead-in.
        songTime = Custom != null ? (float)elapsedTime : Mathf.Max(0f, (float)elapsedTime);
    }
}
