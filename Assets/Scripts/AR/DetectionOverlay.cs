using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Frames each detected person with corner brackets, plus a line marking the head zone.</summary>
    public class DetectionOverlay : MonoBehaviour
    {
        public PersonDetector detector;
        public CameraFeed feed;
        public RectTransform layer; // full-screen, pixel-sized canvas area

        readonly List<Image> boxes = new List<Image>();
        readonly List<Image> headLines = new List<Image>();

        /// <summary>Set by the HUD: is the crosshair on someone (draws that box red).</summary>
        public Vector2 Crosshair { get; set; }

        void LateUpdate()
        {
            int shown = 0;
            bool active = detector != null && detector.Active && SoundSettings.ShowBoxes && Time.time - detector.LastUpdate < HitResolver.MaxAge;
            if (active)
            {
                var aim = feed.ScreenToUpright(Crosshair);
                foreach (var person in detector.People)
                {
                    var r = person.Rect;
                    var min = feed.UprightToScreen(r.min);
                    var max = feed.UprightToScreen(r.max);
                    var box = Get(boxes, shown, true);
                    var line = Get(headLines, shown, false);
                    bool onTarget = r.Contains(aim);
                    var col = onTarget ? new Color(1f, 0.31f, 0.22f, 0.95f) : new Color(1f, 1f, 1f, 0.6f);
                    Place(box.rectTransform, min, max - min);
                    box.color = col;
                    float headY = max.y - (max.y - min.y) * HitResolver.HeadFraction;
                    Place(line.rectTransform, new Vector2(min.x, headY), new Vector2(max.x - min.x, 2f));
                    line.color = new Color(col.r, col.g, col.b, col.a * 0.5f);
                    box.enabled = line.enabled = true;
                    shown++;
                }
            }
            for (int i = shown; i < boxes.Count; i++) boxes[i].enabled = headLines[i].enabled = false;
        }

        static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Image Get(List<Image> list, int i, bool frame)
        {
            while (list.Count <= i)
            {
                var go = new GameObject(frame ? "PersonBox" : "HeadLine", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(layer, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                if (frame)
                {
                    img.sprite = Art.Corners;
                    img.type = Image.Type.Sliced;
                }
                list.Add(img);
            }
            return list[i];
        }
    }
}
