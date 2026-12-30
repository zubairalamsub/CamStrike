using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Keeps content clear of the camera notch and rounded corners.</summary>
    public class SafeArea : MonoBehaviour
    {
        Rect applied;
        Vector2 screen;

        void OnEnable() => Apply();
        void Update() => Apply();

        void Apply()
        {
            var safe = Screen.safeArea;
            var size = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            if (safe == applied && size == screen) return;
            applied = safe;
            screen = size;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            rt.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Buttons sink slightly under the finger.</summary>
    public class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float target = 1f, scale = 1f;

        public void OnPointerDown(PointerEventData e) => target = 0.95f;
        public void OnPointerUp(PointerEventData e) => target = 1f;
        public void OnPointerExit(PointerEventData e) => target = 1f;
        void OnDisable() { target = scale = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            if (Mathf.Approximately(scale, target)) return;
            scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 0.9f);
            transform.localScale = Vector3.one * scale;
        }
    }

    /// <summary>Reports finger movement in screen pixels (turning the gun on the loadout page).</summary>
    public class DragArea : MonoBehaviour, IDragHandler
    {
        public event Action<Vector2> Moved;
        public void OnDrag(PointerEventData e) => Moved?.Invoke(e.delta);
    }

    /// <summary>Shows the live 3D gun picture on a page.</summary>
    [RequireComponent(typeof(RawImage))]
    public class GunImage : MonoBehaviour
    {
        static Material material;
        RawImage image;

        void Awake()
        {
            image = GetComponent<RawImage>();
            image.raycastTarget = false;
            if (material == null) material = new Material(Resources.Load<Shader>("Shaders/CamStrikeUIPremultiplied"));
            image.material = material;
        }

        void LateUpdate()
        {
            var tex = GameRoot.Instance.Guns.Texture;
            image.texture = tex;
            image.enabled = tex != null;
        }
    }

    /// <summary>On/off switch.</summary>
    public class Switch : MonoBehaviour
    {
        Image track;
        RectTransform knob;
        Image knobImage;
        bool on;
        float at;

        public static Switch Create(Transform parent, Action onClick)
        {
            var img = UIFactory.Image(parent, "Switch", UIFactory.Raised, true);
            img.sprite = Art.Pill;
            img.type = Image.Type.Sliced;
            var s = img.gameObject.AddComponent<Switch>();
            s.track = img;
            s.knobImage = UIFactory.Image(img.transform, "Knob", Color.white);
            s.knobImage.sprite = Art.Circle;
            s.knob = s.knobImage.rectTransform;
            s.knob.anchorMin = s.knob.anchorMax = new Vector2(0, 0.5f);
            s.knob.pivot = new Vector2(0.5f, 0.5f);
            s.knob.sizeDelta = new Vector2(48, 48);
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { AudioManager.Play("click", 0.5f); onClick(); });
            return s;
        }

        public void Set(bool value, bool instant = false)
        {
            on = value;
            if (instant) at = on ? 1f : 0f;
            Draw();
        }

        void Update()
        {
            float to = on ? 1f : 0f;
            if (Mathf.Approximately(at, to)) return;
            at = Mathf.MoveTowards(at, to, Time.unscaledDeltaTime * 7f);
            Draw();
        }

        void Draw()
        {
            float w = ((RectTransform)transform).rect.width;
            knob.anchoredPosition = new Vector2(Mathf.Lerp(32f, w - 32f, at), 0);
            track.color = Color.Lerp(UIFactory.Raised, UIFactory.Accent, at);
            knobImage.color = Color.Lerp(UIFactory.Dim, UIFactory.Ink, at);
        }
    }
}
