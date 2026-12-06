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
    // Click and drag on a menu picture (the character preview): reports the horizontal drag in screen pixels.
    public sealed class DragRelay : MonoBehaviour,IPointerDownHandler,IDragHandler
    {
        public Action<float> Dragged;
        public void OnPointerDown(PointerEventData eventData){}
        public void OnDrag(PointerEventData eventData){Dragged?.Invoke(eventData.delta.x);}
    }
}
