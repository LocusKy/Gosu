using UnityEngine;
using UnityEngine.SceneManagement;

internal static class NoteSkin
{
    static Sprite mint, pink, orbit;
    static readonly Color Mint = new Color32(127, 255, 212, 255);
    static readonly Color Pink = new Color32(255, 116, 161, 255);
    static readonly Color Ink = new Color32(16, 25, 45, 255);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Warm;
        SceneManager.sceneLoaded += Warm;
    }

    static void Warm(Scene scene, LoadSceneMode mode)
    {
        // Generate before SongManager.Start schedules playback.
        if (scene.name == "gosu") Prepare();
    }

    static void Prepare()
    {
        if (!mint) mint = Bake("Mint", false, false);
        if (!pink) pink = Bake("Decoy", true, false);
        if (!orbit) orbit = Bake("Orbit", false, true);
    }

    internal static void Apply(Note note, Transform approach, float radius)
    {
        Prepare();
        JudgmentUI.ClearNear(note.transform.position);
        bool fake = note.isFakeNote;
        var face = note.GetComponent<SpriteRenderer>();
        face.sprite = fake ? pink : mint;
        var ring = new GameObject("Orbit").AddComponent<SpriteRenderer>();
        ring.gameObject.layer = note.gameObject.layer;
        ring.transform.SetParent(approach, false);
        ring.transform.localScale = Vector3.one * (radius * 2);
        ring.sprite = orbit;
        ring.color = fake ? Pink : Mint;
        ring.sortingLayerID = face.sortingLayerID;
        ring.sortingOrder = face.sortingOrder - 1;
    }

    internal static Sprite Outline => orbit;

    static Sprite Bake(string name, bool fake, bool ring)
    {
        const int size = 256;
        // The visible rim is exactly one world unit across.
        const float diameter = 192;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + .5f - size / 2) * 2 / diameter;
            float v = (y + .5f - size / 2) * 2 / diameter;
            float r = Mathf.Sqrt(u * u + v * v);
            if (ring)
            {
                float d = Mathf.Abs(r - 1);
                pixels[y * size + x] = new Color(1, 1, 1,
                    Edge(d, .018f));
            }
            else pixels[y * size + x] = Face(u, v, r, fake);
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
            mipMapBias = -.65f
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(.5f, .5f), diameter, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }

    static float Edge(float d, float limit) => Mathf.Clamp01(.5f + (limit - d) * 90);

    static Color Face(float x, float y, float r, bool fake)
    {
        Color hue = fake ? Pink : Mint;
        // Flat disc, negative-space keyline and clean, circular outer stroke.
        Color pixel = Color.Lerp(Ink, hue, Edge(r, .84f));
        pixel = Color.Lerp(pixel, Color.white, 1 - Edge(r, .925f));
        if (fake)
        {
            float a = Mathf.Abs(x), b = Mathf.Abs(y);
            float t = Mathf.Min(.29f, (a + b) * .5f);
            float d = Mathf.Sqrt((a-t)*(a-t) + (b-t)*(b-t));
            pixel = Color.Lerp(pixel, Ink, Edge(d, .105f));
        }
        else pixel = Color.Lerp(pixel, Ink, Edge(r, .115f));
        pixel.a = Edge(r, 1);
        return pixel;
    }
}
