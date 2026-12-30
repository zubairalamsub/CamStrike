using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CamStrike
{
    /// <summary>Press-and-hold area (fire button, tap-anywhere-to-fire background).</summary>
    public class PointerArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public event Action Down;
        public event Action Up;
        int pressed;

        public void OnPointerDown(PointerEventData e)
        {
            pressed++;
            Down?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = Mathf.Max(0, pressed - 1);
            if (pressed == 0) Up?.Invoke();
        }

        void OnDisable()
        {
            if (pressed > 0) { pressed = 0; Up?.Invoke(); }
        }
    }
}
