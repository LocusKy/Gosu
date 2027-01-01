using UnityEngine;
using UnityEngine.EventSystems;

internal sealed class MapContextClick : MonoBehaviour, IPointerClickHandler
{
    internal System.Action open;
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Right && !e.dragging) open?.Invoke();
    }
}
