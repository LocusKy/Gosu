using System;
using System.Collections.Generic;
using UnityEngine;

// Serialized in both progress and custom maps. Keep these values stable.
public enum Difficulty { Easy = 0, Normal = 1, Hard = 2, Insane = 3, Expert = 4 }

public static class SongChart
{
    internal const int LevelCount = (int)Difficulty.Expert + 1;

    public struct Item
    {
        public float time, duration;
        public Vector2 head, tail;
        public bool fake, returns, stream;
        public int group, part;
        public Vector2 Exit => returns ? head : tail;
        public float ReservedTime => returns ? duration * SliderPath.ReturnBeats : duration;
    }

    // Closed paths on a 4 x 3 grid. All leave and return to the same corner
    // so changing from a staircase to a sweep never introduces a long jump.
    static readonly int[][] Paths =
    {
        new[] {0,1,2,3,7,11,10,6,5,9,8,4},
        new[] {0,1,5,6,2,3,7,11,10,9,8,4},
        new[] {0,1,2,3,7,11,10,9,8,4},
        new[] {0,1,2,6,10,9,8,4},
        new[] {0,1,2,3,7,6,5,4},
    };

    static float Reference(float[] values, float percentile)
    {
        var sorted = (float[])values.Clone();
        Array.Sort(sorted);
        return Mathf.Max(.000001f, sorted[(int)((sorted.Length - 1) * percentile)]);
    }

    // Generation also runs for previews. Give each preview its own orbit list
    // and use the exact same timing and placement code as the live chart.
    internal sealed class Source
    {
        public AudioClip clip;
        public float bpm, beatOffset, Approach;
        public List<Vector2> Orbits;
        public float SecondsPerBeat => 60f / bpm;
    }

    public static List<Item> Build(SongManager song, float[] energy, float[] onset,
        float chunk, Difficulty level) => Build(new Source {
            clip = song.audioSource.clip, bpm = song.bpm, beatOffset = song.beatOffset,
            Approach = song.Approach, Orbits = song.Orbits
        }, energy, onset, chunk, level);

    internal static List<Item> Preview(AudioClip clip, LocalSongs.Grid grid, Difficulty level) =>
        Build(new Source {
            clip = clip, bpm = grid.bpm, beatOffset = grid.offset,
            Approach = SongManager.ApproachFor(grid.bpm), Orbits = new List<Vector2>()
        }, grid.energy, grid.onsets, grid.chunk, level);

    static List<Item> Build(Source song, float[] energy, float[] onset, float chunk, Difficulty level)
    {
        var clip = song.clip;
        float beat = song.SecondsPerBeat;
        float loud = Reference(energy, .85f);
        float accent = Reference(onset, .96f);
        int seed = clip.samples;
        foreach (char c in clip.name) seed = unchecked(seed * 31 + c);
        int step = 0, path = 0, phrase = 0;
        Vector2 Next(float intensity)
        {
            if (step == Paths[path].Length) step = 0;
            if (step == 0)
                path = ((seed & 255) + phrase++ + (int)(intensity * 3)) % Paths.Length;
            int cell = Paths[path][step++];
            return new Vector2((cell % 4 - 1.5f) * ((seed & 1) == 0 ? 1.8f : -1.8f),
                (cell / 4 - 1) * ((seed & 2) == 0 ? 1.8f : -1.8f));
        }

        var chart = new List<Item>();
        float pace = Mathf.InverseLerp(90, 190, song.bpm);
        float free = 0;
        bool expert = level == Difficulty.Expert;
        bool insane = level == Difficulty.Insane;
        float minPower = expert ? .10f : insane ? .18f : .32f;
        float accentThreshold = Mathf.Lerp(.84f, .64f, pace) * (expert ? .25f : insane ? .48f : 1f);
        float minGap = expert ? .15f : insane ? .175f : .20f;
        int lastSlider = 0, lastFake = 0;
        int first = Mathf.Max(0, Mathf.CeilToInt((song.Approach - song.beatOffset) / beat));
        for (int tick = 2 * first; ; tick++)
        {
            float time = song.beatOffset + tick * .5f * beat;
            if (time >= clip.length) break;
            if (time < free - .001f) continue;
            int center = Mathf.RoundToInt(time / chunk);
            int radius = Mathf.RoundToInt(beat * .5f / chunk);
            float sum = 0, attack = 0;
            for (int i = Mathf.Max(0, center - radius); i <= Mathf.Min(energy.Length - 1, center + radius); i++)
            {
                sum += energy[i];
                if (Mathf.Abs(i - center) * chunk <= .055f) attack = Mathf.Max(attack, onset[i]);
            }
            float power = Mathf.Clamp01(sum / ((2 * radius + 1) * loud));
            float strength = attack / accent;
            if (power < .012f && strength < .12f) continue;
            bool offbeat = tick % 2 != 0;
            bool downbeat = tick % 4 == 0;
            bool fill = tick % 8 == 7 && power > .62f ||
                (insane && tick % 4 == 3 && power > .44f) || (expert && power > .32f);
            if (offbeat && ((int)level < (int)Difficulty.Hard || power < minPower ||
                (strength < accentThreshold && !fill))) continue;
            if (!downbeat && !offbeat && level == Difficulty.Easy &&
                (tick % 8 != 6 || power < .69f || strength < 1)) continue;
            if (!downbeat && level == Difficulty.Normal && power < Mathf.Lerp(.3f, .2f, pace) && strength < .65f) continue;

            // Count potential overlap even if the player misses every note.
            int visible = 0;
            for (int i = chart.Count - 1; i >= 0; i--)
            {
                var previous = chart[i];
                if (previous.time + previous.duration + Note.LateWindow < time - song.Approach) break;
                visible++;
            }
            if (visible >= (int)level + 2) continue;

            var item = new Item { time = time, head = Next(power) };
            item.tail = item.head;
            int sliderGap = level == Difficulty.Easy ? 10 : level == Difficulty.Normal ? 7 : 6;
            int fakeGap = level == Difficulty.Easy ? 18 : level == Difficulty.Normal ? 10 : 7;
            if (downbeat && chart.Count - lastSlider >= sliderGap && power > .12f &&
                time + beat < clip.length && chart.Count - lastFake > 1)
            {
                item.duration = beat;
                item.tail = Next(power);
                lastSlider = chart.Count;
            }
            else if (!offbeat && chart.Count - lastFake >= fakeGap && chart.Count - lastSlider > 1 &&
                     (strength < 1.5f || chart.Count - lastFake > fakeGap + 3) && chart.Count > 0)
            {
                // Only replace corner beats. Skipping a fake then costs a diagonal at most.
                int next = Paths[path][step % Paths[path].Length];
                int cell = Paths[path][step - 1];
                var incoming = item.head - chart[chart.Count - 1].tail;
                bool corner = (next / 4 == cell / 4) == (Mathf.Abs(incoming.y) > 1);
                if (corner) { item.fake = true; lastFake = chart.Count; }
            }
            chart.Add(item);
            free = time + (item.duration > 0 ? beat * 2 : Mathf.Min(minGap, beat * .5f));
        }
        var baseline = new List<Item>(chart);
        SongSections.Apply(chart, song, level, energy, onset, chunk, loud, accent);
        if (!ChartPlacement.Apply(chart, seed, level, song.Approach))
        {
            song.Orbits.Clear();
            return baseline;
        }
        return chart;
    }
}
