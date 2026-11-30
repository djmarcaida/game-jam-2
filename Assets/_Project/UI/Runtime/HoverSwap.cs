using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KnownIssues.UI
{
    /// <summary>Reports when the mouse enters this object. Keyboard selection does not count.</summary>
    public sealed class HoverSwap : MonoBehaviour, IPointerEnterHandler
    {
        public event Action Hovered;

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke();
    }
}
