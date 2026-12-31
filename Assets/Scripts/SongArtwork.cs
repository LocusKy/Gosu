using UnityEngine;
using UnityEngine.UI;

// A miniature landscape shared by the library jacket and its row thumbnail.
public sealed class SongArtwork : MaskableGraphic
{
    static readonly Color32[] Sky = {
        new Color32(114, 139, 232, 255), new Color32(188, 121, 251, 255),
        new Color32(68, 196, 197, 255), new Color32(252, 143, 111, 255),
        new Color32(242, 123, 184, 255)
    };
    int track;
    public void Show(int index)
    {
        track = index;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r = rectTransform.rect;
        if (r.height <= 0) return;
        var rng = new System.Random(track * 7919 + 12);
        float Random01() => (float)rng.NextDouble();
        Color hue = Sky[track % Sky.Length];
        Color night = GosuPalette.Night;
        float width = r.width / r.height;
        void Vertex(float x, float y, Color tint) =>
            mesh.AddVert(r.min + new Vector2(x,y) * r.height, tint, Vector2.zero);
        void Strip(float x, float y, float end, float top, Color low, Color high)
        {
            int v = mesh.currentVertCount;
            Vertex(x,0,low); Vertex(x,y,high); Vertex(end,top,high); Vertex(end,0,low);
            mesh.AddTriangle(v,v+1,v+2); mesh.AddTriangle(v,v+2,v+3);
        }
        Strip(0,1,width,1,hue,Color.Lerp(night,hue,.16f));
        float cx = width * (.42f + .04f * (track % 5));
        float cy = .53f;
        void Disc(float radius, Color core, Color edge)
        {
            int v = mesh.currentVertCount;
            Vertex(cx,cy,core);
            for (int i=0;i<=72;i++)
            {
                float a = i * Mathf.PI / 36;
                Vertex(cx + radius*Mathf.Cos(a), cy + radius*Mathf.Sin(a), edge);
                if (i>0) mesh.AddTriangle(v,v+i+1,v+i);
            }
        }
        Disc(.46f,Color.white,new Color(hue.r,hue.g,hue.b,0));
        for (int i=0;i<100;i++)
        {
            float x = .04f + Random01() * (width-.08f), y = .29f + Random01()*.66f;
            float size = i%11 == 0 ? .022f : .002f + Random01()*.004f;
            int v = mesh.currentVertCount;
            for (int j=0;j<8;j++)
            {
                float a = j*Mathf.PI/4;
                float s = j%2==0 ? size : size*.28f;
                Vertex(x+s*Mathf.Cos(a),y+s*1.6f*Mathf.Sin(a),i%11==0 ? GosuPalette.Gold : Color.white);
            }
            Vertex(x,y,Color.white);
            for (int j=0;j<8;j++) mesh.AddTriangle(v+8,v+(j+1)%8,v+j);
        }
        Disc(.245f,GosuPalette.Gold,Color.white);
        Disc(.238f,hue,Color.Lerp(hue,Color.white,.72f));
        for (int i=0;i<=96;i++)
        {
            float a = Mathf.PI*i/48;
            float x = Mathf.Cos(a)*.40f;
            float y = Mathf.Sin(a)*.066f + x*(track%2==0 ? .38f : -.38f);
            int v = mesh.currentVertCount;
            Vertex(cx+x,cy+y,GosuPalette.Gold);
            Vertex(cx+x,cy+y+.009f,GosuPalette.Gold);
            if (i==0) continue;
            mesh.AddTriangle(v-2,v-1,v); mesh.AddTriangle(v-1,v+1,v);
        }
        for (int layer=0;layer<4;layer++)
        {
            Color ridge = Color.Lerp(hue,night,.35f+layer*.20f);
            float Height(float x) => .32f - layer*.073f + .21f*Mathf.Abs(x-.5f)
                + .085f*Mathf.Sin(x*17+track+layer*2) + .09f*Random01();
            float last = Height(0);
            for (int j=1;j<=48;j++)
            {
                float next = Height(j/48f);
                Strip(width*(j-1)/48,last,width*j/48,next,night,ridge);
                last = next;
            }
        }
    }
}
