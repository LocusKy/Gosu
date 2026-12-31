using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class SongArtwork : RawImage
{
    public void Show(SongCatalog.Track track)
    {
        raycastTarget = false;
        texture = track.artwork;
        if (!texture) return;
        float aspect = (float)texture.width / texture.height;
        var bounds = rectTransform.parent.GetComponent<RectTransform>().rect;
        var size = new Vector2(Mathf.Min(bounds.width, bounds.height * aspect),
            Mathf.Min(bounds.height, bounds.width / aspect));
        rectTransform.sizeDelta = size;
    }
}
