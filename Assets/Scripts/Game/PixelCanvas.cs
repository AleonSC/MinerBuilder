using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MinerBuilder
{
    /// <summary>Turns mouse strokes on a square image into pixel positions.</summary>
    public sealed class PixelCanvas : UnityEngine.UI.RawImage, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler
    {
        Vector2Int last;

        /// <summary>A left-button stroke. Gives where it came from, where it is, and whether it just began.</summary>
        public event Action<Vector2Int, Vector2Int, bool> Stroke;
        /// <summary>A right-button press or drag.</summary>
        public event Action<Vector2Int> Pick;

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data) => Handle(data, true);

        public void OnDrag(PointerEventData data) => Handle(data, false);

        void Handle(PointerEventData data, bool began)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, data.position, data.pressEventCamera, out Vector2 local);
            Rect area = rectTransform.rect;
            var pixel = new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt((local.x - area.xMin) / area.width * LookDraft.Size), 0, LookDraft.Size - 1),
                Mathf.Clamp(Mathf.FloorToInt((local.y - area.yMin) / area.height * LookDraft.Size), 0, LookDraft.Size - 1));

            if (data.button == PointerEventData.InputButton.Right) Pick?.Invoke(pixel);
            if (data.button != PointerEventData.InputButton.Left) return;
            Stroke?.Invoke(began ? pixel : last, pixel, began);
            last = pixel;
        }
    }
}
