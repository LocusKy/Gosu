using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// A single judgment, graded at the head and awarded after tracking to the tail.
internal sealed class SliderPath
{
    public readonly Vector2 Start, End;
    public const float ReturnBeats = 1.5f;
    public readonly float Duration;
    readonly bool returns;
    readonly SpriteRenderer point;
    readonly Transform head, target;
    readonly LineRenderer rail;
    readonly Camera camera;
    ButtonControl held;
    float outsideSince = -1;

    internal static float TravelTime(float duration, bool returns, bool exactDuration) =>
        exactDuration ? duration : duration * (returns ? ReturnBeats : .85f);

    public SliderPath(Transform head, Vector2 end, float duration, bool returns = false, bool exactDuration = false)
    {
        this.head = head;
        Start = head.position;
        End = end;
        this.returns = returns;
        Duration = TravelTime(duration, returns, exactDuration);
        camera = Camera.main;
        target = new GameObject("Slider tail").transform;
        target.SetParent(head, false);
        target.position = End;
        var marker = target.gameObject.AddComponent<SpriteRenderer>();
        marker.sprite = NoteSkin.Outline;
        marker.color = GosuPalette.Gold;
        target.localScale = Vector3.one * .78f;
        marker.sortingOrder = -2;
        Line("Outer shadow", .99f, GosuPalette.Night, -9);
        var rim = Line("Pearl rim", .91f, GosuPalette.Lilac, -8);
        rim.endColor = GosuPalette.Gold;
        Line("Inner edge", .84f, GosuPalette.Ink, -7);
        rail = Line("Slider rail", .75f, new Color32(106, 61, 174, 255), -6);
        rail.endColor = new Color32(65, 36, 101, 255);
        var glow = Line("Core", .50f, new Color32(185, 140, 255, 75), -5);
        glow.endColor = new Color32(245, 180, 218, 66);
        var guide = Line("Slider guide", .045f, GosuPalette.Gold, -4);
        guide.SetPosition(1, Vector2.MoveTowards(End, Start, .39f * Note.Size));
        point = new GameObject("Tail center").AddComponent<SpriteRenderer>();
        point.transform.SetParent(target, false);
        point.transform.localScale = Vector3.one * .32f;
        point.sprite = NoteSkin.Outline;
        point.sortingOrder = -2;
        point.color = Color.white;
        if (returns)
        {
            point.sprite = NoteSkin.Arrow;
            point.transform.localScale = Vector3.one;
            point.transform.right = Start - End;
        }
    }

    LineRenderer Line(string name, float width, Color tint, int order)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(head, false);
        line.sharedMaterial = head.GetComponent<SpriteRenderer>().sharedMaterial;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.alignment = LineAlignment.TransformZ;
        line.numCapVertices = 32;
        line.startColor = line.endColor = tint;
        line.widthMultiplier = width * Note.Size;
        line.sortingOrder = order;
        line.SetPosition(0, Start);
        line.SetPosition(1, End);
        return line;
    }

    public void Begin(ButtonControl button)
    {
        held = button;
        rail.startColor = new Color32(130, 79, 202, 255);
        rail.endColor = new Color32(201, 111, 190, 255);
    }

    internal void Move(float elapsed)
    {
        float t = Mathf.Clamp01(elapsed / Duration);
        bool returning = returns && t >= .5f;
        float progress = returns ? 1 - Mathf.Abs(2 * t - 1) : t;
        head.position = Vector2.Lerp(Start, End, progress);
        target.position = returning ? Start : End;
        if (returning && point.sprite != NoteSkin.Outline)
        {
            point.sprite = NoteSkin.Outline;
            point.transform.localScale = Vector3.one * .32f;
        }
    }

    public bool Follow(float elapsed, float rate)
    {
        if (!held.device.added || !held.isPressed || Mouse.current == null || !camera) return false;
        Move(elapsed);
        var ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(Vector3.forward, Vector3.zero);
        bool inside = plane.Raycast(ray, out float d) &&
            (ray.GetPoint(d) - head.position).sqrMagnitude <= Note.HitRadius * Note.HitRadius;
        if (inside) outsideSince = -1;
        else if (outsideSince < 0) outsideSince = elapsed;
        return inside || (elapsed < Duration && elapsed - outsideSince < .075f * rate);
    }

    internal bool ReadyToContinue()
    {
        var mouse = Mouse.current;
        if (!camera || mouse == null) return false;
        var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
        if (!new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float d) ||
            (ray.GetPoint(d) - head.position).sqrMagnitude > Note.HitRadius * Note.HitRadius) return false;
        if (mouse.leftButton.isPressed) held = mouse.leftButton;
        else if (Keyboard.current != null && Keyboard.current[GosuSettings.Current.first].isPressed) held = Keyboard.current[GosuSettings.Current.first];
        else if (Keyboard.current != null && Keyboard.current[GosuSettings.Current.second].isPressed) held = Keyboard.current[GosuSettings.Current.second];
        else return false;
        outsideSince = -1;
        return true;
    }

    public static float DistanceSquared(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 direction = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, direction) / direction.sqrMagnitude);
        return (a + direction * t - p).sqrMagnitude;
    }
}
