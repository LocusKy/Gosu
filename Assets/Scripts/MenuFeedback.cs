using UnityEngine;
using UnityEngine.EventSystems;

public sealed class MenuFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    MenuSurface surface;
    bool hovered, focused, pressed;

    void Awake() => surface = GetComponentInChildren<MenuSurface>();
    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnPointerDown(PointerEventData e) => pressed = e.button == PointerEventData.InputButton.Left;
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSelect(BaseEventData e) => focused = true;
    public void OnDeselect(BaseEventData e) => focused = false;

    void Update()
    {
        surface.SetHighlight(hovered || focused);
        float target = GosuSettings.Current.reduced ? 1 : pressed ? .96f : hovered ? 1.055f : focused ? 1.025f : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target,
            1 - Mathf.Exp(-24 * Time.unscaledDeltaTime));
    }
}
