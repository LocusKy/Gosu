using UnityEngine;

public class ApproachRing : MonoBehaviour
{
    public int segments = 64;
    public float radius = 0.5f;
    public float approachTime = 0.8f;
    public float startScale = 3f;

    private Note parentNote;

    // Called at spawn so even the first rendered frame uses the correct skin.
    public void Show(Note note)
    {
        parentNote = note;

        GetComponent<LineRenderer>().enabled = false;
        NoteSkin.Apply(parentNote, transform, radius);
        UpdateScale();
    }

    void Update() => UpdateScale();

    void UpdateScale()
    {
        float progress = Mathf.Clamp01(parentNote.GetNoteTime() / parentNote.GetApproachTime());
        transform.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, progress);
        if (progress >= 1f) enabled = false;
    }
}
