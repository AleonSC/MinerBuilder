using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MinerBuilder
{
    /// <summary>Reports mouse presses on a part of the screen that isn't a button or a slot.</summary>
    public sealed class PressArea : MonoBehaviour, IPointerDownHandler
    {
        public event Action<PointerEventData> Pressed;

        public void OnPointerDown(PointerEventData data) => Pressed?.Invoke(data);
    }
}
