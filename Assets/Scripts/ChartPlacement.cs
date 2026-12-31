using System.Collections.Generic;
using UnityEngine;

internal static class ChartPlacement
{
    enum Shape { Zigzag, Arc, Cluster, Straight }
    static readonly Shape[] Phrases = { Shape.Arc, Shape.Cluster, Shape.Zigzag,
        Shape.Arc, Shape.Zigzag, Shape.Straight, Shape.Cluster, Shape.Zigzag };

    static float Distance(Vector2 a, Vector2 b, Vector2 p) =>
        a == b ? (p - a).sqrMagnitude : SliderPath.DistanceSquared(a, b, p);

    static bool Clear(SongChart.Item[] notes, int i, Vector2 a, Vector2 b, float spawn)
    {
        for (int j = i - 1; j >= 0; j--)
        {
            var n = notes[j];
            if (n.time + n.ReservedTime + Note.LateWindow < spawn) break;
            const float gap = 1.55f * 1.55f;
            // Both segments are at most 1.8 units long, so crossing also fails clearance.
            if (Distance(n.head, n.tail, a) < gap || Distance(n.head, n.tail, b) < gap ||
                Distance(a, b, n.head) < gap || Distance(a, b, n.tail) < gap) return false;
        }
        return true;
    }

    // Only commit a complete route. The original grid remains a safe fallback.
    internal static void Apply(List<SongChart.Item> chart, int seed, Difficulty level, float approach)
    {
        var notes = chart.ToArray();
        // Reserve the return leg before routing so the next jump starts back at the head.
        int sliders = 0;
        for (int i = 0; i + 1 < notes.Length; i++)
        {
            var n = notes[i];
            if (n.duration <= 0) continue;
            float rest = notes[i + 1].time - n.time - n.duration * SliderPath.ReturnBeats;
            notes[i].returns = ++sliders % 3 == 2 && rest >= .15f;
        }
        var rng = new System.Random(seed ^ ((int)level * 7919));
        float Range(float low, float high) => Mathf.Lerp(low, high, (float)rng.NextDouble());
        var turns = new float[notes.Length];
        var shapes = new Shape[notes.Length];
        int phrase = rng.Next(Phrases.Length);
        for (int start = 0; start < notes.Length;)
        {
            Shape shape = Phrases[phrase++ % Phrases.Length];
            int length = shape == Shape.Straight ? 3 : rng.Next(3, 6);
            float sign = rng.Next(2) == 0 ? 1 : -1;
            for (int k = 0; k < length && start < notes.Length; k++, start++)
            {
                shapes[start] = shape;
                turns[start] = sign * (k == 0 ? Range(50, 95) :
                    shape == Shape.Arc ? Range(36, 57) :
                    shape == Shape.Cluster ? Range(94, 112) :
                    shape == Shape.Straight ? Range(-8, 8) : Range(70, 99));
                if (shape == Shape.Zigzag) sign *= -1;
            }
        }

        bool Place(int i, bool reroute)
        {
            var n = notes[i];
            var prev = i > 0 ? notes[i - 1] : default;
            Vector2 origin = prev.Exit;
            Vector2 incoming = prev.returns ? prev.head - prev.tail : prev.duration > 0 ? prev.tail - prev.head :
                i > 1 ? origin - notes[i - 2].Exit : Vector2.right;
            float angle = reroute || i < 2 ? Range(-180, 180) :
                Mathf.Atan2(incoming.y, incoming.x) * Mathf.Rad2Deg + turns[i];
            float rest = n.time - prev.time - prev.ReservedTime;
            float limit = Mathf.Min(2.42f + .16f * (int)level, 1.6f + rest * 1.52f);
            float radius = Range(1.6f, shapes[i] == Shape.Cluster ? Mathf.Min(limit, 1.86f) : limit);
            Vector2 Step(float degrees, float length)
            {
                float rad = degrees * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * length;
            }
            bool Inside(Vector2 p) => Mathf.Abs(p.x) <= 5.55f && p.y >= -2.55f && p.y <= 2.96f;
            for (int k = 0; k < 36; k++)
            {
                float heading = angle + (k % 2 == 0 ? -1 : 1) * ((k + 1) / 2) * 10;
                n.head = origin + Step(heading, k < 10 ? radius : Range(1.6f, limit));
                if (!Inside(n.head)) continue;
                if (prev.fake)
                {
                    float skip = Vector2.Distance(notes[i - 2].Exit, n.head);
                    if (skip < 1.55f || skip > 2.55f) continue;
                }
                float spawn = n.time - approach;
                if (!Clear(notes, i, n.head, n.head, spawn)) continue;
                float slide = heading + Range(-48, 48);
                for (int j = 0; j < (n.duration > 0 ? 24 : 1); j++)
                {
                    n.tail = n.head;
                    if (n.duration > 0)
                    {
                        n.tail += Step(slide + (j % 2 == 0 ? -1 : 1) * ((j + 1) / 2) * 15, 1.8f);
                        if (!Inside(n.tail) || !Clear(notes, i, n.head, n.tail, spawn)) continue;
                    }
                    notes[i] = n;
                    return true;
                }
            }
            return false;
        }

        int retries = 0;
        bool reroute = false;
        for (int i = 0; i < notes.Length;)
        {
            reroute = !Place(i, reroute);
            if (!reroute) i++;
            else if (++retries <= 100) i = Mathf.Max(0, i - 3);
            else
            {
                Debug.LogWarning("No clear route found. Using grid placement.");
                return;
            }
        }
        for (int i = 0; i < notes.Length; i++) chart[i] = notes[i];
    }
}
