using System;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Small helpers to build uGUI from code (layout units: 1920x1080 reference, landscape).</summary>
    public static class UIFactory
    {
        // Gunmetal greys with one signal colour: the same yellow that marks the weapons.
        public static readonly Color Ink = new Color(0.055f, 0.067f, 0.078f);
        public static readonly Color Surface = new Color(0.105f, 0.125f, 0.145f, 0.96f);
        public static readonly Color Raised = new Color(0.180f, 0.210f, 0.240f, 1f);
        public static readonly Color Glass = new Color(0.055f, 0.067f, 0.078f, 0.66f); // over the camera picture
        public static readonly Color Accent = new Color(1.000f, 0.800f, 0.100f);
        public static readonly Color Danger = new Color(1.000f, 0.310f, 0.220f);
        public static readonly Color Good = new Color(0.480f, 0.900f, 0.520f);
        public static readonly Color TextColor = new Color(0.950f, 0.960f, 0.965f);
        public static readonly Color Dim = new Color(0.640f, 0.690f, 0.730f);

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        static Font body, display;
        /// <summary>Inter: reading text.</summary>
        public static Font Body => body != null ? body : (body = LoadFont("Fonts/Body"));
        /// <summary>Oswald: titles, buttons and numbers.</summary>
        public static Font Display => display != null ? display : (display = LoadFont("Fonts/Display"));

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Canvas Canvas(string name, int order, bool scaled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            if (scaled)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1f;
            }
            else
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchor and pivot at <paramref name="anchor"/> (0..1), then offset and size.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Full-screen flat colour that also blocks touches to what is behind it.</summary>
        public static Image Panel(Transform parent, string name, Color color)
        {
            var img = Image(parent, name, color, true);
            Stretch(img.rectTransform);
            return img;
        }

        /// <summary>Menu background: dark, with light falling where the weapon stands.</summary>
        public static void Backdrop(Transform parent, float lightX = 0.68f, float lightY = 0.55f)
        {
            Panel(parent, "Bg", new Color(0.075f, 0.090f, 0.105f));
            var glow = Image(parent, "Light", new Color(0.36f, 0.43f, 0.49f, 0.55f));
            glow.sprite = Art.Glow;
            var rt = glow.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(lightX, lightY);
            rt.sizeDelta = new Vector2(2300, 1500);
            var edge = Image(parent, "Edges", new Color(0.03f, 0.036f, 0.042f, 0.9f));
            edge.sprite = Art.Vignette;
            Stretch(edge.rectTransform);
        }

        /// <summary>Cut-corner plate.</summary>
        public static Image Plate(Transform parent, string name, Color color, bool raycast = false, bool small = false)
        {
            var img = Image(parent, name, color, raycast);
            img.sprite = small ? Art.CutSmall : Art.Cut;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Image PlateLine(Transform parent, Color color)
        {
            var img = Image(parent, "Line", color);
            img.sprite = Art.CutLine;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            Stretch(img.rectTransform);
            return img;
        }

        public static Image Icon(Transform parent, Sprite sprite, float size, Color color)
        {
            var img = Image(parent, "Icon", color);
            img.sprite = sprite;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            return img;
        }

        public static RawImage GunPicture(Transform parent)
        {
            var rt = Rect("Gun", parent);
            Stretch(rt);
            var img = rt.gameObject.AddComponent<RawImage>();
            rt.gameObject.AddComponent<GunImage>();
            return img;
        }

        /// <summary>White weapon silhouette (tint with color).</summary>
        public static RawImage GunIcon(Transform parent, int weapon, Color color)
        {
            var img = Rect("GunIcon", parent).gameObject.AddComponent<RawImage>();
            img.texture = GameRoot.Instance.Guns.Icon(weapon);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleCenter, Color? color = null)
        {
            var rt = Rect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Body;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? TextColor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            return t;
        }

        /// <summary>Text in the display font, on one line.</summary>
        public static Text Title(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var t = Text(parent, text, size, align, color);
            t.font = Display;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        /// <summary>Soft dark edge so text stays readable over the camera picture.</summary>
        public static T Readable<T>(T t) where T : Graphic
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.75f);
            s.effectDistance = new Vector2(2, -2);
            return t;
        }

        public enum Look { Primary, Normal, Glass, Quiet }

        public static Button Button(Transform parent, string label, Action onClick, Look look = Look.Normal, int fontSize = 40)
        {
            var img = Plate(parent, "Button " + label, Color.white, true);
            var fg = TextColor;
            switch (look)
            {
                case Look.Primary: img.color = Accent; fg = Ink; break;
                case Look.Glass: img.color = Glass; break;
                case Look.Quiet:
                    img.color = new Color(1, 1, 1, 0.001f);
                    PlateLine(img.transform, new Color(1, 1, 1, 0.28f));
                    break;
                default: img.color = Raised; break;
            }
            var btn = Clickable(img, onClick);
            var t = Title(img.transform, label, fontSize, TextAnchor.MiddleCenter, fg);
            Stretch(t.rectTransform, 16, 0, 16, 4);
            return btn;
        }

        /// <summary>Round button with an icon, for thumbs.</summary>
        public static Button RoundButton(Transform parent, Sprite icon, float iconSize, Action onClick)
        {
            var img = Image(parent, "Round", Glass, true);
            img.sprite = Art.Circle;
            var btn = Clickable(img, onClick);
            Icon(img.transform, icon, iconSize, TextColor);
            return btn;
        }

        public static Button Clickable(Image img, Action onClick, bool sound = true)
        {
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            img.gameObject.AddComponent<PressFx>();
            btn.onClick.AddListener(() =>
            {
                if (sound) AudioManager.Play("click", 0.5f);
                onClick?.Invoke();
            });
            return btn;
        }

        public static Text Label(Button b) => b.GetComponentInChildren<Text>(true);

        /// <summary>Page title with a back button, at the top left of a page.</summary>
        public static void Header(RectTransform page, string title, Action onBack)
        {
            var back = Plate(page, "Back", Raised, true);
            Place(back.rectTransform, new Vector2(0, 1), new Vector2(56, -44), new Vector2(104, 92));
            Clickable(back, onBack);
            Icon(back.transform, Art.Back, 52, TextColor);
            var t = Title(page, title, 68);
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(192, -40), new Vector2(1200, 100));
        }

        public static Slider Slider(Transform parent, float value, Action<float> onChange)
        {
            var root = Rect("Slider", parent);
            var hit = root.gameObject.AddComponent<Image>(); // the whole row height can be dragged
            hit.color = Color.clear;
            var slider = root.gameObject.AddComponent<Slider>();

            void Track(RectTransform rt)
            {
                rt.anchorMin = new Vector2(0, 0.5f);
                rt.anchorMax = new Vector2(1, 0.5f);
                rt.offsetMin = new Vector2(0, -7);
                rt.offsetMax = new Vector2(0, 7);
            }

            var bg = Image(root, "Background", Raised);
            bg.sprite = Art.Pill;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 4.4f;
            Track(bg.rectTransform);
            var fillArea = Rect("Fill Area", root);
            Track(fillArea);
            var fill = Image(fillArea, "Fill", Accent);
            fill.sprite = Art.Pill;
            fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 4.4f;
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = Rect("Handle Area", root);
            handleArea.anchorMin = new Vector2(0, 0.5f);
            handleArea.anchorMax = new Vector2(1, 0.5f);
            handleArea.offsetMin = new Vector2(22, -22);
            handleArea.offsetMax = new Vector2(-22, 22);
            var handle = Image(handleArea, "Handle", TextColor, true);
            handle.sprite = Art.Circle;
            handle.rectTransform.sizeDelta = new Vector2(44, 0);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return slider;
        }

        public static InputField Input(Transform parent, string value, string placeholder, int fontSize = 36)
        {
            var img = Plate(parent, "Input", new Color(1, 1, 1, 0.09f), true, small: true);
            var field = img.gameObject.AddComponent<InputField>();
            var text = Text(img.transform, "", fontSize, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 26, 0, 20, 0);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Text(img.transform, placeholder, fontSize, TextAnchor.MiddleLeft, new Color(Dim.r, Dim.g, Dim.b, 0.8f));
            Stretch(ph.rectTransform, 26, 0, 20, 0);
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = img;
            field.customCaretColor = true;
            field.caretColor = Accent;
            field.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f);
            field.text = value;
            return field;
        }

        public static VerticalLayoutGroup VList(RectTransform rt, float spacing, int padding = 0)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HList(RectTransform rt, float spacing, int padding = 0)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding, padding);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }

        /// <summary>Preferred height (and optionally width) inside a layout group.</summary>
        public static T Size<T>(T c, float height, float width = -1) where T : Component
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            return c;
        }
    }
}
