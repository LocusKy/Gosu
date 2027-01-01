using UnityEngine;
using UnityEngine.EventSystems;

public sealed class MenuFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    MenuSurface surface;
    bool hovered, focused, pressed;

    void Awake() => surface = GetComponentInChildren<MenuSurface>();
    void Start()
    {
        var button = GetComponent<UnityEngine.UI.Button>();
        if (button) button.onClick.AddListener(() =>
        {
            if (name == "Back" || name == "Cancel" || name == "Library" || name == "Close stats")
                MenuSounds.Play(MenuSounds.Cue.Back);
            else MenuSounds.Play(MenuSounds.Cue.Click);
        });
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        if (e.delta.sqrMagnitude > 0) MenuSounds.Play(MenuSounds.Cue.Hover);
    }
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnPointerDown(PointerEventData e) => pressed = e.button == PointerEventData.InputButton.Left;
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSelect(BaseEventData e) => focused = true;
    public void OnDeselect(BaseEventData e) => focused = false;

    void OnDisable()
    {
        hovered = focused = pressed = false;
        transform.localScale = Vector3.one;
        if (surface) surface.SetHighlight(false);
    }

    void Update()
    {
        if (surface) surface.SetHighlight(hovered || focused, focused);
        if (GosuSettings.Current.reduced) { transform.localScale = Vector3.one; return; }
        float target = pressed ? .97f : hovered ? 1.025f : focused ? 1.012f : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target,
            1 - Mathf.Exp(-24 * Time.unscaledDeltaTime));
    }
}
