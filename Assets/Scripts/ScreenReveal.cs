using UnityEngine;

// Attach to a layout, keeping the full-screen scrim and input area stationary.
[RequireComponent(typeof(CanvasGroup), typeof(RectTransform))]
internal sealed class ScreenReveal : MonoBehaviour
{
    RectTransform rect;
    CanvasGroup group;
    Vector2 rest;
    float elapsed;

    void Awake()
    {
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        rest = rect.anchoredPosition;
    }

    void OnEnable()
    {
        elapsed = 0;
        Draw();
    }

    void Update()
    {
        if (elapsed >= .22f) return;
        elapsed += Time.unscaledDeltaTime;
        Draw();
    }

    void Draw()
    {
        if (GosuSettings.Current.reduced) elapsed = .22f;
        float remaining = 1 - Mathf.Clamp01(elapsed / .22f);
        rect.anchoredPosition = rest + Vector2.down * (14 * remaining * remaining * remaining);
        group.alpha = 1 - .85f * remaining * remaining;
    }
}
