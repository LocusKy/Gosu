using System.Collections.Generic;
using UnityEngine;

[System.Flags]
internal enum PlayMod
{
    None = 0, NoFail = 1, DoubleTime = 2, SlowTime = 4,
    Mirror = 8, Flip = 16, NoRings = 32
}

internal static class PlayMods
{
    public static PlayMod Active { get; private set; }
    public static readonly PlayMod[] Options = { PlayMod.NoFail, PlayMod.DoubleTime, PlayMod.SlowTime,
        PlayMod.Mirror, PlayMod.Flip, PlayMod.NoRings };
    public static readonly string[] Names = { "No Fail", "Double Time", "Slow Time", "Mirror", "Flip", "No Rings" };
    public static readonly string[] Descriptions = { "Stay in play at 1 HP", "1.5x audio and chart speed",
        "0.75x audio and chart speed", "Swap left and right", "Swap top and bottom", "Hide approach rings" };
    static readonly string[] Codes = { "NF", "DT", "ST", "MR", "FL", "NR" };
    public static bool Has(PlayMod flag) => (Active & flag) != 0;
    public static float Rate => Has(PlayMod.DoubleTime) ? 1.5f : Has(PlayMod.SlowTime) ? .75f : 1f;
    public static string Summary { get; private set; } = "";
    public static string Suffix => Active == 0 ? "" : "   /   " + Summary;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() => Set(PlayMod.None);

    public static void Toggle(PlayMod flag)
    {
        var next = Active ^ flag;
        if (flag == PlayMod.DoubleTime) next &= ~PlayMod.SlowTime;
        if (flag == PlayMod.SlowTime) next &= ~PlayMod.DoubleTime;
        Set(next);
    }

    static void Set(PlayMod value)
    {
        Active = value;
        var codes = new List<string>();
        for (int i = 0; i < Options.Length; i++)
            if (Has(Options[i])) codes.Add(Codes[i]);
        Summary = string.Join("  ", codes);
    }

    public static List<SongChart.Item> TransformChart(List<SongChart.Item> chart)
    {
        if (chart == null || !Has(PlayMod.Mirror | PlayMod.Flip)) return chart;
        Vector2 TransformPoint(Vector2 p)
        {
            if (Has(PlayMod.Mirror)) p.x = -p.x;
            // The legal playfield spans -2.55 to 2.96, slightly above center.
            if (Has(PlayMod.Flip)) p.y = .41f - p.y;
            return p;
        }
        var copy = new List<SongChart.Item>(chart.Count);
        foreach (var original in chart)
        {
            var item = original;
            item.head = TransformPoint(item.head);
            item.tail = TransformPoint(item.tail);
            copy.Add(item);
        }
        return copy;
    }
}
