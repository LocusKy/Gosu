using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// A single judgment, graded at the head and awarded after tracking to the tail.
internal sealed class SliderPath
{
    public readonly Vector2 Start, End;
    public readonly float Duration;
    readonly Transform head, target;
    readonly LineRenderer rail;
    readonly Camera camera;
    ButtonControl held;
    float outsideSince = -1;

    public SliderPath(Transform head, Vector2 end, float duration)
    {
        this.head = head;
        Start = head.position;
        End = end;
        Duration = duration;
        camera = Camera.main;
        target = new GameObject("Slider tail").transform;
        target.SetParent(head, false);
        target.position = End;
        var marker = target.gameObject.AddComponent<SpriteRenderer>();
        marker.sprite = NoteSkin.Outline;
        marker.color = new Color32(143, 226, 255, 255);
        target.localScale = Vector3.one * .86f;
        rail = Line("Slider rail", .72f, new Color32(35, 89, 106, 255), -4);
        Line("Slider guide", .065f, marker.color, -3);
    }

    LineRenderer Line(string name, float width, Color tint, int order)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(head, false);
        line.sharedMaterial = head.GetComponent<SpriteRenderer>().sharedMaterial;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.numCapVertices = 16;
        line.startColor = line.endColor = tint;
        line.widthMultiplier = width;
        line.sortingOrder = order;
        line.SetPosition(0, Start);
        line.SetPosition(1, End);
        return line;
    }

    public void Begin(ButtonControl button)
    {
        held = button;
        rail.startColor = rail.endColor = new Color32(42, 159, 151, 255);
    }

    public bool Follow(float elapsed)
    {
        if (!held.device.added || !held.isPressed || Mouse.current == null || !camera) return false;
        head.position = Vector2.Lerp(Start, End, elapsed / Duration);
        target.position = End;
        var ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(Vector3.forward, Vector3.zero);
        bool inside = plane.Raycast(ray, out float d) &&
            (ray.GetPoint(d) - head.position).sqrMagnitude <= Note.HitRadius * Note.HitRadius;
        if (inside) outsideSince = -1;
        else if (outsideSince < 0) outsideSince = elapsed;
        return inside || (elapsed < Duration && elapsed - outsideSince < .075f);
    }

    internal bool ReadyToContinue()
    {
        var mouse = Mouse.current;
        if (!camera || mouse == null) return false;
        var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
        if (!new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float d) ||
            (ray.GetPoint(d) - head.position).sqrMagnitude > Note.HitRadius * Note.HitRadius) return false;
        if (mouse.leftButton.isPressed) held = mouse.leftButton;
        else if (Keyboard.current != null && Keyboard.current.qKey.isPressed) held = Keyboard.current.qKey;
        else if (Keyboard.current != null && Keyboard.current.wKey.isPressed) held = Keyboard.current.wKey;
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
