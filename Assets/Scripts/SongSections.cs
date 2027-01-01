using System.Collections.Generic;
using UnityEngine;

internal static class SongSections
{
    // One measurement per half-beat, using the same clock as the base chart.
    struct Pulse
    {
        public float time, power, attack;
    }

    internal static void Apply(List<SongChart.Item> chart, SongChart.Source song, Difficulty level,
        float[] energy, float[] onset, float chunk, float loud, float accent)
    {
        float beat = song.SecondsPerBeat;
        float length = song.clip.length;
        var pulses = new List<Pulse>();
        for (int tick = 0; ; tick++)
        {
            float t = song.beatOffset + tick * .5f * beat;
            if (t >= length) break;
            int first = Mathf.Max(0, Mathf.RoundToInt((t - beat * .25f) / chunk));
            int end = Mathf.Min(energy.Length, Mathf.RoundToInt((t + beat * .25f) / chunk));
            float sum = 0, peak = 0;
            for (int j = first; j < end; j++)
            {
                sum += energy[j];
                if (Mathf.Abs(j * chunk - t) <= .065f) peak = Mathf.Max(peak, onset[j]);
            }
            pulses.Add(new Pulse { time = t, power = sum / (Mathf.Max(1, end-first)*loud), attack = peak/accent });
        }

        // Replace sparse taps only inside sustained breaks. Leave space on both sides
        // for the last slider to finish and the next approach ring to appear.
        song.Orbits.Clear();
        for (int i = 0; i < pulses.Count;)
        {
            int start = i;
            while (i < pulses.Count && pulses[i].power < .13f && pulses[i].attack < .65f) i++;
            if (i == start) { i++; continue; }
            if (i == pulses.Count || pulses[i-1].time - pulses[start].time < 3.2f) continue;
            float from = pulses[start].time;
            float to = pulses[i].time;
            int previous = chart.FindLastIndex(n => n.time < from);
            float ready = previous < 0 ? .8f : chart[previous].time + chart[previous].duration * SliderPath.ReturnBeats + .42f;
            float begin = Mathf.Max(from, ready);
            float finish = to - song.Approach - .25f;
            if (finish - begin < 1.9f || chart.FindIndex(n => n.time >= to) < 0) continue;
            chart.RemoveAll(n => n.time >= from && n.time < to);
            song.Orbits.Add(new Vector2(begin, finish));
        }

        // Cover long gaps between sparse notes even if the remaining sound is sustained.
        for (int i=1;i<chart.Count;i++)
        {
            var last = chart[i-1];
            float begin = last.time + last.duration * SliderPath.ReturnBeats + .42f;
            float finish = chart[i].time - song.Approach - .25f;
            if (finish - begin >= 2.2f && !song.Orbits.Exists(o => o.x < finish && o.y > begin))
                song.Orbits.Add(new Vector2(begin,finish));
        }
        song.Orbits.Sort((a,b) => a.x.CompareTo(b.x));

        float cooldown = 0;
        bool preferStream = true;
        for (int i = 8; i+8 < pulses.Count; i+=8)
        {
            float start = pulses[i].time;
            if (start < cooldown || song.Orbits.Exists(o => o.x < start + beat*5 && o.y > start-song.Approach)) continue;
            float power = 0, prior = 0;
            int strong = 0, subdivisions = 0, sustained = 0;
            for (int k = 0; k < 8; k++)
            {
                var p = pulses[i+k];
                power += Mathf.Min(1.5f,p.power);
                prior += Mathf.Min(1.5f,pulses[i+k-8].power);
                if (p.power >= .32f) sustained++;
                if (p.attack < .72f) continue;
                if (k%2==0) strong++;
                else subdivisions++;
            }
            // Require a loud sustained bar plus repeated attacks. A loud pad alone
            // or a lone transient should never produce a dense phrase.
            if (power < 5f || sustained < 6 || (power < 6 && power < prior*1.14f)) continue;
            bool stream = subdivisions >= 2 && strong >= 2 && (preferStream || strong < 3);
            if (!stream && strong < 3) continue;
            int count = stream ? 4 + (int)level : 5;
            float step = stream && level != Difficulty.Easy ? beat*.5f : beat;
            if (!stream && level == Difficulty.Easy) count = 4;
            if (step < .15f - .001f || start + step*(count-1) >= length - .35f) continue;
            float end = start + step*(count-1);
            int first = chart.FindIndex(n => n.time >= start - .001f);
            if (first < 1) continue;
            var prev = chart[first-1];
            // Fast half-beats can be 150 ms apart. Preserve more recovery
            // after a slider, where the cursor may still be moving.
            float boundary = Mathf.Clamp(beat * .5f, .15f, .19f) - .001f;
            float recovery = prev.duration > 0 ? .19f : boundary;
            if (prev.fake || start - prev.time - prev.duration * SliderPath.ReturnBeats < recovery) continue;
            int after = chart.FindIndex(first, n => n.time > end + .001f);
            if (after < 0 || after-first < 2 || chart[after].fake || chart[after].time-end < boundary) continue;
            chart.RemoveRange(first,after-first);
            for (int k=0;k<count;k++)
                chart.Insert(first+k,new SongChart.Item {
                    time = start + k*step, group = count, part = k, stream = stream
                });
            preferStream = !stream;
            cooldown = start + Mathf.Max(beat * (level == Difficulty.Easy ? 20 : 12), 5f);
        }

        // Subdivide accented pairs in active passages. Preserve both endpoints
        // and leave sliders, fakes, authored figures and quiet breaks intact.
        bool expert = level == Difficulty.Expert;
        if ((!expert && level != Difficulty.Insane) || beat * .25f < .105f) return;
        float nextBurst = 4 * beat;
        for (int i = 1; i + 2 < chart.Count; i++)
        {
            float start = chart[i].time;
            if (start < nextBurst || chart[i-1].fake || chart[i-1].duration > 0) continue;
            int tick = Mathf.RoundToInt((start - song.beatOffset) * 2 / beat);
            if (tick < 0 || tick + 2 >= pulses.Count) continue;
            var pulse = pulses[tick];
            if (pulse.power < (expert ? .38f : .52f) || pulses[tick+1].power < .32f ||
                Mathf.Max(pulse.attack, pulses[tick+1].attack) < (expert ? .48f : .68f)) continue;
            int spans = 0;
            for (int j = 0; j <= (expert ? 2 : 1) && i+j+1 < chart.Count; j++)
            {
                var tap = chart[i+j];
                if (tap.group != 0 || tap.fake || tap.duration > 0 ||
                    Mathf.Abs(tap.time - start - j * beat * .5f) > .001f) break;
                spans = j;
            }
            if (spans == 0 || chart[i+spans+1].fake) continue;
            int count = 2 * spans + 1;
            chart.RemoveRange(i, spans + 1);
            for (int j = 0; j < count; j++)
                chart.Insert(i+j, new SongChart.Item {
                    time = start + j * beat * .25f, stream = true, part = j, group = count
                });
            i += count - 1;
            nextBurst = start + (expert ? 4 : 7) * beat;
        }
    }
}
