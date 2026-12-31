using UnityEngine;

public class Note : MonoBehaviour
{
    public bool isFakeNote;
    public const float HitRadius = .5f;
    public const double LateWindow = .160;
    const double EarlyMissWindow = .250;

    SongManager songManager;
    float scheduledHitTime;
    bool resolved;

    public void Initialize(SongManager manager, float hitTime)
    {
        songManager = manager;
        scheduledHitTime = hitTime;
    }

    public float GetNoteTime() => songManager.songTime - scheduledHitTime + GetApproachTime();
    public float GetApproachTime() => songManager.approachTime;

    // Signed error is in song seconds. Negative means early.
    internal static int Points(double error)
    {
        double distance = System.Math.Abs(error);
        if (distance <= .040) return 300;
        if (distance <= .080) return 200;
        if (distance <= .120) return 100;
        if (distance <= LateWindow) return 50;
        return 0;
    }

    internal bool TryPress(Vector2 position, double songSeconds)
    {
        if (resolved || (position - (Vector2)transform.position).sqrMagnitude > HitRadius * HitRadius)
            return false;

        double error = songSeconds - scheduledHitTime;
        if (error < -EarlyMissWindow || error > LateWindow) return false;

        Resolve(isFakeNote ? 0 : Points(error));
        return true;
    }

    // Process timed input before expiring notes, even on a slow rendering frame.
    void LateUpdate()
    {
        if (resolved || !songManager || songManager.songTime - scheduledHitTime <= LateWindow) return;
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
        var game = GameManager.Instance;
        if (points == 0) game.RegisterMiss(hitFake: isFakeNote);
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
        Destroy(gameObject);
    }
}
