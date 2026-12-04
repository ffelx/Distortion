using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Distortion.Quest
{
    public sealed class InventoryDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private string item;
        private Action<string, PointerEventData> begin, move, end;
        private bool dragging;

        public void Bind(string id, Action<string, PointerEventData> onBegin,
            Action<string, PointerEventData> onMove, Action<string, PointerEventData> onEnd)
        {
            item = id;
            begin = onBegin;
            move = onMove;
            end = onEnd;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            eventData.eligibleForClick = false;
            dragging = true;
            begin?.Invoke(item, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging) move?.Invoke(item, eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            eventData.eligibleForClick = false;
            end?.Invoke(item, eventData);
        }

        private void OnDisable() => dragging = false;
    }
}
