
using UnityEngine;

// Publish this frame's DSP time before spawners, notes and rings read it.
[DefaultExecutionOrder(-100)]
public class SongManager : MonoBehaviour
{
    public AudioSource audioSource;
    public System.Collections.Generic.List<SongChart.Item> Chart { get; internal set; }
    public bool Paused { get; internal set; }
    public bool Finished { get; internal set; }

    public float bpm = 120f;
    public float beatOffset = 0.13f;
    public float approachTime = 0.8f;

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

    internal void TailFeedback() => feedback.PlayOneShot(tail, .36f);

    internal Vector3 LastMiss { get; set; }

    internal void Fail()
    {
        if (Finished) return;
        Finished = true;
        if (results != null) StopCoroutine(results);
        StartCoroutine(ResultsFlow.Failure(this));
    }
    // Snapshot calibration per run so editing it during a hold cannot move the target.
    public double ChartTime => AudioSettings.dspTime - songStartDSPTime - latency;
    double latency;

    internal void ApplyAudio()
    {
        audioSource.volume = baseVolume * GosuSettings.Current.music / 100f;
        hit = GosuSettings.Current.HitClip();
    }

    internal void Feedback(bool success) => feedback.PlayOneShot(success ? hit : miss, success ? .32f : .45f);

    void Start()
    {
        latency = GosuSettings.Current.latency / 1000.0;
        baseVolume = audioSource.volume;
        ApplyAudio();
        feedback = gameObject.AddComponent<AudioSource>();
        feedback.playOnAwake = false;
        tail = Resources.Load<AudioClip>("GosuTail");
        miss = Resources.Load<AudioClip>("GosuMiss");
        // Schedule the music to begin 1 second from now.
        songStartDSPTime = AudioSettings.dspTime + 1.0;

        audioSource.PlayScheduled(songStartDSPTime);
        gameObject.AddComponent<PauseMenu>();
        results = StartCoroutine(ResultsFlow.WaitForFinish(this));
    }

    void Update()
    {
        if (Paused || Finished) return;
        double elapsedTime = ChartTime;

        songTime = Mathf.Max(0f, (float)elapsedTime);
    }
}
