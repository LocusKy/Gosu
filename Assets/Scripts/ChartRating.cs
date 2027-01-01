using System.Collections.Generic;
using UnityEngine;

internal static class ChartRating
{
    internal const int Maximum = 15;

    // Evaluate in real seconds. Ignore empty lead-ins and breaks, and measure
    // movement from the last playable exit, never from a skipped fake.
    internal static float Calculate(List<SongChart.Item> notes, Difficulty level, float rate, bool custom)
    {
        if (notes == null || notes.Count == 0) return 0;
        float size = Note.SizeFor(level);
        float sum = 0, squares = 0, pressure = 0;
        float lastHit = 0, lastExit = 0;
        Vector2 cursor = default;
        int count = 0, decoys = 0;
        foreach (var note in notes)
        {
            if (note.fake) { decoys++; continue; }
            float time = note.time / rate;
            float strain = .45f;
            if (count > 0)
            {
                float interval = Mathf.Max(.055f, time - lastHit);
                float travel = Mathf.Max(.075f, time - lastExit);
                float jump = Vector2.Distance(cursor, note.head) / size;
                // Tap speed and aim speed are independent for sliders. Repeated
                // fast notes retain more of the preceding movement's strain.
                float tapsPerSecond = 1f / interval;
                strain = 1.05f * tapsPerSecond + .31f * jump / travel;
                // Fast subdivisions add finger strain even on short stream steps.
                strain += 1.2f * Mathf.Max(0, tapsPerSecond - 5f);
                strain += Mathf.Min(2, decoys) * .28f / Mathf.Max(.4f, interval);
                pressure *= Mathf.Clamp01(1 - interval / 1.25f);
            }
            float hold = SliderPath.TravelTime(note.duration, note.returns, custom) / rate;
            if (hold > 0)
            {
                float path = Vector2.Distance(note.head, note.tail) * (note.returns ? 2 : 1);
                strain += .22f * path / (size * Mathf.Max(.075f, hold)) + (note.returns ? .4f : .15f);
            }
            pressure = .55f * Mathf.Min(24, strain) + .45f * pressure;
            float demand = .65f * strain + .35f * pressure;
            demand = Mathf.Min(demand, 24);
            sum += demand;
            squares += demand * demand;
            lastHit = time;
            lastExit = time + hold;
            cursor = note.Exit;
            count++;
            decoys = 0;
        }
        if (count == 0) return 0;
        // Blend sustained difficulty with harder passages. Repeating an
        // identical section shouldn't double the rating just because it's longer.
        float stars = .4f * sum / count + .6f * Mathf.Sqrt(squares / count);
        return Mathf.Clamp(Mathf.Round(stars * 100) / 100, 0, Maximum);
    }
}
