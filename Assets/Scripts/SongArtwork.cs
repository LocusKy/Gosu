using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class SongArtwork : RawImage
{
    bool backdrop;

    public void AsBackdrop()
    {
        backdrop = true;
        raycastTarget = false;
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.sizeDelta = Vector2.zero;
    }

    // Keep the jacket's aspect ratio. Fade into the menu field on the right
    // and leave dark space beneath the title and navigation.
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        if (!backdrop) { base.OnPopulateMesh(mesh); return; }
        mesh.Clear();
        var r = rectTransform.rect;
        if (!texture || r.width <= 0 || r.height <= 0) return;
        float width = Mathf.Max(.59f*r.width, r.height*texture.width/texture.height);
        float height = width*texture.height/texture.width;
        float center = r.xMin + r.width*.266f;
        const int steps = 48;
        for (int j=0; j<=steps; j++)
        {
            float y = (float)j/steps;
            float light = Mathf.SmoothStep(0,1,(y-.39f)/.17f)
                        * Mathf.SmoothStep(0,1,(.84f-y)/.17f);
            for (int i=0; i<=steps; i++)
            {
                float x = .59f*i/steps;
                float alpha = (.055f+.695f*light)*Mathf.SmoothStep(0,1,(.59f-x)/.22f);
                var p = r.min + new Vector2(x*r.width,y*r.height);
                var uv = new Vector2(.5f+(p.x-center)/width,.5f+p.y/height);
                // Feather both the viewport and texture boundary, including the
                // left crop where wide jackets otherwise meet the screen edge.
                float edge = Mathf.Min(Mathf.Min(x, 1 - uv.x), Mathf.Min(y, 1 - y));
                alpha *= Mathf.SmoothStep(0, 1, Mathf.Min(edge, uv.x) / .105f);
                int v = mesh.currentVertCount;
                mesh.AddVert(p,new Color(1,1,1,alpha),uv);
                if (i==0 || j==0) continue;
                mesh.AddTriangle(v-steps-2,v-1,v);
                mesh.AddTriangle(v-steps-2,v,v-steps-1);
            }
        }
    }

    public void Show(SongCatalog.Track track)
    {
        raycastTarget = false;
        texture = track.artwork;
        enabled = texture != null;
        if (!texture || backdrop) return;
        float aspect = (float)texture.width / texture.height;
        var bounds = rectTransform.parent.GetComponent<RectTransform>().rect;
        var size = new Vector2(Mathf.Min(bounds.width, bounds.height * aspect),
            Mathf.Min(bounds.height, bounds.width / aspect));
        rectTransform.sizeDelta = size;
    }
}
