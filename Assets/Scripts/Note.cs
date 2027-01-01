using UnityEngine;
using UnityEngine.InputSystem.Controls;

public class Note : MonoBehaviour
{
    public bool isFakeNote;
    public static float Size => SizeFor(SongCatalog.Level);
    internal static float SizeFor(Difficulty level) => level switch
    {
        Difficulty.Easy => 1.42f,
        Difficulty.Normal => 1.32f,
        Difficulty.Hard => 1.24f,
        Difficulty.Insane => 1.18f,
        Difficulty.Expert => 1.14f,
        _ => 1f
    };
    public static float HitRadius => .5f * Size;
    public const double LateWindow = .160;
    const double EarlyMissWindow = .250;

    SongManager songManager;
    float scheduledHitTime;
    bool resolved;
    SliderPath slider;
    int heldPoints;
    internal bool Tracking => heldPoints > 0 && !resolved;
    internal bool ReadyToContinue() => slider.ReadyToContinue();

    internal void AddSlider(Vector2 end, float duration, bool returns) =>
        slider = new SliderPath(transform, end, duration, returns, songManager.Custom != null);

    internal float DistanceSquared(Vector2 point) => slider == null
        ? (point - (Vector2)transform.position).sqrMagnitude
        : SliderPath.DistanceSquared(slider.Start, slider.End, point);

    public void Initialize(SongManager manager, float hitTime)
    {
        transform.localScale = Vector3.one * Size;
        songManager = manager;
        scheduledHitTime = hitTime;
        GetComponentInChildren<ApproachRing>()?.Show(this);
    }

    public float GetNoteTime() => songManager.songTime - scheduledHitTime + GetApproachTime();
    public float GetApproachTime() => songManager.Approach;

    // Signed error is in real seconds. Negative means early.
    internal static int Points(double error)
    {
        double distance = System.Math.Abs(error);
        if (distance <= .040) return 300;
        if (distance <= .080) return 200;
        if (distance <= .120) return 100;
        if (distance <= LateWindow) return 50;
        return 0;
    }

    internal bool TryPress(Vector2 position, double songSeconds, ButtonControl button)
    {
        if (resolved || songManager.Finished || (position - (Vector2)transform.position).sqrMagnitude > HitRadius * HitRadius)
            return false;

        double error = (songSeconds - scheduledHitTime) / songManager.Rate;
        if (error < -EarlyMissWindow || error > LateWindow) return false;

        if (heldPoints > 0) return false;
        int points = isFakeNote ? 0 : Points(error);
        if (slider != null && points > 0)
        {
            heldPoints = points;
            slider.Begin(button);
            songManager.Feedback(true);
        }
        else Resolve(points);
        return true;
    }

    // Process timed input before expiring notes, even on a slow rendering frame.
    void LateUpdate()
    {
        if (resolved || !songManager || songManager.Finished || songManager.Paused) return;
        float elapsed = songManager.songTime - scheduledHitTime;
        if (heldPoints > 0)
        {
            if (!slider.Follow(elapsed, songManager.Rate)) Resolve(0);
            else if (elapsed >= slider.Duration) Resolve(heldPoints);
            return;
        }
        if (elapsed <= LateWindow * songManager.Rate) return;
        if (isFakeNote)
        {
            resolved = true;
            Destroy(gameObject);
        }
        else Resolve(0);
    }

    void Resolve(int points)
    {
        resolved = true;
        if (heldPoints > 0 && points > 0) songManager.TailFeedback();
        else songManager.Feedback(points > 0);
        var game = GameManager.Instance;
        if (points == 0)
        {
            songManager.LastMiss = transform.position;
            game.RegisterMiss(hitFake: isFakeNote);
        }
        else game.RegisterHit(points);

        string judgment = points switch
        {
            300 => "PERFECT",
            200 => "GREAT",
            100 => "GOOD",
            50 => "OK",
            _ => "MISS"
        };
        game.ShowJudgment(judgment, transform.position);
        if (!songManager.Finished) Destroy(gameObject);
    }
}
