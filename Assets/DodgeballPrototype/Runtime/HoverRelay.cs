using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DodgeballPrototype
{
    // Lets a menu item become the selected one when the mouse moves over it.
    public sealed class HoverRelay : MonoBehaviour,IPointerEnterHandler
    {
        public Action Entered;
        public void OnPointerEnter(PointerEventData eventData){Entered?.Invoke();}
    }
}
