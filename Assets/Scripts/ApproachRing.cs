using UnityEngine;

public class ApproachRing : MonoBehaviour
{
    public int segments = 64;
    public float radius = 0.5f;
    public float approachTime = 0.8f;
    public float startScale = 3f;

    private Note parentNote;

    void Start()
    {
        parentNote = GetComponentInParent<Note>();

        LineRenderer line = GetComponent<LineRenderer>();

        line.useWorldSpace = false;
        line.positionCount = segments;
        line.loop = true;

        for (int i = 0; i < segments; i++)
        {
            float angle = i * 2f * Mathf.PI / segments;

            float x = Mathf.Cos(angle) * radius;
            float y = Mathf.Sin(angle) * radius;

            line.SetPosition(i, new Vector3(x, y, 0));
        }

        UpdateScale();
        if (!parentNote.isFakeNote) return;

        GameObject innerRing = new GameObject("Fake Note Marker");
        innerRing.transform.SetParent(parentNote.transform, false);

        LineRenderer marker = innerRing.AddComponent<LineRenderer>();
        marker.useWorldSpace = false;
        marker.sharedMaterial = line.sharedMaterial;
        marker.sortingLayerID = line.sortingLayerID;
        marker.sortingOrder = line.sortingOrder + 1;
        marker.widthMultiplier = 0.035f;
        marker.loop = true;
        marker.positionCount = segments;

        for (int i = 0; i < segments; i++)
            marker.SetPosition(i, line.GetPosition(i) * 1.2f);
    }

    void Update() => UpdateScale();

    void UpdateScale()
    {
        float progress = Mathf.Clamp01(parentNote.GetNoteTime() / parentNote.GetApproachTime());
        transform.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, progress);
        if (progress >= 1f) enabled = false;
    }
}
