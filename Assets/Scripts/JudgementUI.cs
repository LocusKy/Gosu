using TMPro;
using UnityEngine;
using System.Collections.Generic;

public class JudgmentUI : MonoBehaviour
{
    public TextMeshProUGUI judgmentText;
    public CanvasGroup canvasGroup;
    public float animationDuration = 0.5f;

    static TMP_FontAsset heading;
    static readonly List<JudgmentUI> active = new List<JudgmentUI>();
    Vector3 hitPosition;
    JudgmentBurst burst;
    Vector2 origin;
    float elapsed;
    bool miss;

    void OnDisable() => active.Remove(this);

    // A hit frees its spot immediately, before the feedback has finished.
    // Retire that effect if a new face would appear behind its text.
    internal static void ClearNear(Vector3 target)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var effect = active[i];
            if ((target - effect.hitPosition).sqrMagnitude >= 1.45f * 1.45f) continue;
            effect.canvasGroup.alpha = 0;
            active.RemoveAt(i);
            Destroy(effect.gameObject);
        }
    }

    public void ShowJudgment(string judgment, Vector3 worldPosition)
    {
        hitPosition = worldPosition;
        active.Add(this);
        var parent = (RectTransform)transform.parent;
        Vector2 screen = Camera.main.WorldToScreenPoint(worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out origin);

        if (!heading)
        {
            var catalog = SongCatalog.Load();
            if (catalog) heading = catalog.resultsHeading;
        }
        if (heading) judgmentText.font = heading;
        judgmentText.text = judgment;
        judgmentText.fontSize = judgment == "PERFECT" ? 26 : 23;
        judgmentText.raycastTarget = false;
        canvasGroup.blocksRaycasts = false;
        miss = judgment == "MISS";
        judgmentText.color = judgment switch
        {
            "PERFECT" => GosuPalette.Gold,
            "GREAT" => GosuPalette.Lilac,
            "GOOD" => new Color32(172, 154, 255, 255),
            "OK" => new Color32(245, 163, 215, 255),
            _ => GosuPalette.Rose
        };

        if (!burst)
        {
            var child = new GameObject("Judgment burst", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(JudgmentBurst));
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            burst = child.GetComponent<JudgmentBurst>();
            burst.rectTransform.sizeDelta = Vector2.one * 220;
            burst.raycastTarget = false;
        }
        burst.color = judgmentText.color;
        elapsed = 0;
        Animate(0);
    }

    void Update()
    {
        if (!burst) return;
        elapsed += Time.deltaTime;
        if (elapsed >= animationDuration)
        {
            Destroy(gameObject);
            return;
        }
        Animate(elapsed / animationDuration);
    }

    void Animate(float t)
    {
        float rise = 1 - (1 - t) * (1 - t);
        float scale = 1 + .13f * Mathf.Sin(t * 15) * Mathf.Exp(-7 * t);
        // Stay near the cleared target, away from the next note's hit area.
        if (GosuSettings.Current.reduced) { rise = 0; scale = 1; }
        float offset = miss ? -17 * rise : 20 * rise;
        transform.localPosition = origin + Vector2.up * offset;
        transform.localScale = Vector3.one * scale;
        canvasGroup.alpha = 1 - Mathf.SmoothStep(0, 1, (t - .42f) / .58f);

        // Cancel label movement so the particles stay centered on the target.
        burst.rectTransform.anchoredPosition = Vector2.down * (offset / scale);
        burst.rectTransform.localScale = Vector3.one / scale;
        if (GosuSettings.Current.reduced) burst.enabled = false;
        else burst.Draw(t, miss);
    }
}
