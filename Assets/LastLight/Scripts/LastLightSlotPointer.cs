using UnityEngine;
using UnityEngine.EventSystems;

namespace LastLight
{
    internal sealed class LastLightSlotPointer : MonoBehaviour, IPointerClickHandler
    {
        internal System.Action<bool> Click;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left ||
                eventData.button == PointerEventData.InputButton.Right)
                Click?.Invoke(eventData.button == PointerEventData.InputButton.Right);
        }
    }
}
