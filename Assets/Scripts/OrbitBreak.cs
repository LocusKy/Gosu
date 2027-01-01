using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Optional recovery during a break. No score, timing or combo penalties.
internal sealed class OrbitBreak : MonoBehaviour
{
    SongManager song;
    RectTransform root;
    Image charge, timer;
    TextMeshProUGUI label;
    int index;
    float lastAngle, sweep, goal;
    bool tracking, complete;

    RectTransform Box(string name, float width, float height, float y = 0)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        rect.SetParent(root ? root : GameManager.Instance.scoreText.canvas.transform, false);
        rect.gameObject.layer = GameManager.Instance.scoreText.gameObject.layer;
        rect.sizeDelta = new Vector2(width,height);
        rect.anchoredPosition = Vector2.up*y;
        return rect;
    }

    Image Arc(float diameter, Color tint)
    {
        var image = Box("Orbit ring", diameter, diameter).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = NoteSkin.Outline;
        image.color = tint;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Radial360;
        image.fillOrigin = (int)Image.Origin360.Top;
        return image;
    }

    internal void Setup(SongManager manager)
    {
        song = manager;
        root = Box("Orbit break", 480,480);
        Arc(480, new Color32(98,73,137,255));
        charge = Arc(480,GosuPalette.Gold);
        timer = Arc(516,GosuPalette.Lilac);
        label = Box("Orbit prompt",340,148).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = GameManager.Instance.scoreText.font;
        label.fontSize = 29;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        root.gameObject.SetActive(false);
    }

    void Update()
    {
        if (song.Paused || song.Finished || index >= song.Orbits.Count)
        {
            tracking = false;
            root.gameObject.SetActive(false);
            return;
        }
        var span = song.Orbits[index];
        float now = song.songTime;
        if (now < span.x) return;
        if (now >= span.y)
        {
            root.gameObject.SetActive(false);
            index++;
            tracking = complete = false;
            sweep = goal = 0;
            return;
        }
        if (goal == 0)
        {
            goal = Mathf.Clamp(Mathf.Floor((span.y-span.x)/1.35f),1,4)*360;
            charge.fillAmount = 0;
            label.color = Color.white;
            var keys = GosuSettings.Current;
            label.text = $"ORBIT\n<size=22>Hold {keys.first}, {keys.second} or mouse\nCircle for +{GameManager.Instance.OrbitReward} HP</size>";
        }
        root.gameObject.SetActive(true);
        timer.fillAmount = (span.y-now)/(span.y-span.x);
        var mouse = Mouse.current;
        var kb = Keyboard.current;
        var prefs = GosuSettings.Current;
        if (complete || mouse == null || !(mouse.leftButton.isPressed ||
            (kb != null && (kb[prefs.first].isPressed || kb[prefs.second].isPressed))))
        {
            tracking = false;
            return;
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,mouse.position.ReadValue(),null,out var p);
        Trace(p);
    }

    internal void Trace(Vector2 p)
    {
        if (complete || goal <= 0 || song.Paused || song.Finished) return;
        if (p.magnitude < 96 || p.magnitude > 325) { tracking = false; return; }
        float angle = Mathf.Atan2(p.y,p.x)*Mathf.Rad2Deg;
        if (tracking)
        {
            float delta = Mathf.DeltaAngle(lastAngle,angle);
            if (Mathf.Abs(delta) < 100) sweep += delta;
        }
        tracking = true;
        lastAngle = angle;
        charge.fillClockwise = sweep < 0;
        charge.fillAmount = Mathf.Abs(sweep)/goal;
        if (Mathf.Abs(sweep) < goal) return;
        complete = true;
        var game = GameManager.Instance;
        float gain = Mathf.Min(game.OrbitReward, game.maxHP-game.currentHP);
        game.ChangeHP(gain);
        song.TailFeedback();
        label.color = GosuPalette.Gold;
        label.text = gain > 0 ? $"+{gain:0.##} HP" : "Orbit complete";
    }
}
