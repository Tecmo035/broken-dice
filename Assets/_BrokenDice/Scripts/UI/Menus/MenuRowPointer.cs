using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BrokenDice.UI
{
    /// <summary>Menü satırı için fare olayları.</summary>
    public class MenuRowPointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public Action Hovered;
        public Action Clicked;
        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke();
        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
    }
}
