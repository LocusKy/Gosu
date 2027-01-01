using UnityEngine;

// Short, non-looping interface sounds. Keep them on their own source so
// hovering never changes the preview, metronome or scheduled song.
internal static class MenuSounds
{
    internal enum Cue { Hover, Click, Back, Toggle, Save, Place, Remove }
    static AudioSource source;
    static readonly AudioClip[] clips = new AudioClip[7];
    static double nextHover;
    static int playedFrame = -1;
    internal static float? PreviewGain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        source = null;
        PreviewGain = null;
        nextHover = 0;
        playedFrame = -1;
    }

    internal static void Play(Cue cue)
    {
        float gain = PreviewGain ?? GosuSettings.Current.EffectsGain;
        if (gain <= 0 || !Application.isPlaying) return;
        double now = Time.realtimeSinceStartupAsDouble;
        if (cue == Cue.Hover)
        {
            if (now < nextHover) return;
        }
        else
        {
            if (playedFrame == Time.frameCount) return;
            playedFrame = Time.frameCount;
        }
        nextHover = now + .085;
        if (!source)
        {
            var host = new GameObject("Interface audio");
            Object.DontDestroyOnLoad(host);
            source = host.AddComponent<AudioSource>();
            source.ignoreListenerPause = true;
            source.playOnAwake = false;
        }
        int index = (int)cue;
        if (!clips[index]) clips[index] = MakeClip(cue);
        source.PlayOneShot(clips[index], gain * (cue == Cue.Hover ? .055f : .15f));
    }

    static AudioClip MakeClip(Cue cue)
    {
        // A tiny filtered-noise impact and a damped, swept resonance.
        (float start, float end, float seconds) = cue switch
        {
            Cue.Hover => (1100f, 1450f, .039f),
            Cue.Back => (670f, 260f, .105f),
            Cue.Toggle => (570f, 1110f, .085f),
            Cue.Save => (820f, 1630f, .16f),
            Cue.Place => (930f, 570f, .072f),
            Cue.Remove => (420f, 170f, .08f),
            _ => (850f, 410f, .06f)
        };
        const int hz = 44100;
        var samples = new float[Mathf.RoundToInt(seconds * hz)];
        var noise = new System.Random((int)cue);
        float phase = 0, filtered = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / samples.Length;
            phase += 2 * Mathf.PI * Mathf.Lerp(start, end, t) / hz;
            filtered = Mathf.Lerp(filtered, (float)noise.NextDouble() * 2 - 1, .34f);
            float attack = Mathf.Min(1, i / 55f);
            samples[i] = attack * Mathf.Exp(-6 * t) * (1 - t) *
                (.62f * Mathf.Sin(phase) + .16f * Mathf.Sin(phase * 2.37f) + .6f * filtered);
        }
        var result = AudioClip.Create(cue.ToString(), samples.Length, 1, hz, false);
        result.SetData(samples, 0);
        return result;
    }
}
