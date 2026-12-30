using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>One bullet hole's worth of cracked glass. The pattern is new each time; fading does not rebuild it.</summary>
    public class GlassCrack : Graphic
    {
        struct Line { public Vector2 A, B; public float WidthA, WidthB, Alpha; }

        readonly List<Line> lines = new List<Line>();
        float age = 99f, hold;
        const float Fade = 1.4f;

        public bool Showing => age < hold + Fade;
        public float Age => age;

        public static GlassCrack Create(RectTransform parent)
        {
            var rt = UIFactory.Rect("Crack", parent);
            UIFactory.Place(rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            var c = rt.gameObject.AddComponent<GlassCrack>();
            c.raycastTarget = false;
            c.gameObject.SetActive(false);
            return c;
        }

        public override Texture mainTexture => Art.SoftLine.texture;

        public void Break(Vector2 at, float size, float seconds)
        {
            rectTransform.anchoredPosition = at;
            hold = seconds;
            age = 0f;
            Pattern(size);
            gameObject.SetActive(true);
            canvasRenderer.SetAlpha(1f);
            SetVerticesDirty();
        }

        public void Clear()
        {
            age = 99f;
            gameObject.SetActive(false);
        }

        /// <param name="keep">Badly hurt: the glass stays broken.</param>
        public void Tick(float dt, bool keep)
        {
            if (!gameObject.activeSelf) return;
            if (!keep || age < hold) age += dt;
            if (!Showing) { gameObject.SetActive(false); return; }
            canvasRenderer.SetAlpha(Mathf.Clamp01(1f - (age - hold) / Fade));
        }

        void Pattern(float size)
        {
            lines.Clear();
            int rays = Random.Range(10, 15);
            const int steps = 5;
            var points = new Vector2[rays, steps + 1];
            var reach = new int[rays];
            float turn = Random.Range(0f, 360f);
            for (int r = 0; r < rays; r++)
            {
                float angle = turn + (r + Random.Range(-0.32f, 0.32f)) * 360f / rays;
                float length = size * Random.Range(0.45f, 1f);
                reach[r] = length > size * 0.7f ? steps : steps - 1;
                var dir = Dir(angle);
                points[r, 0] = dir * size * 0.035f;
                for (int s = 1; s <= steps; s++)
                {
                    float k = Mathf.Pow(s / (float)steps, 1.35f);
                    angle += Random.Range(-7f, 7f);
                    points[r, s] = Dir(angle) * length * k;
                    if (s > reach[r]) continue;
                    float w = Mathf.Lerp(5.5f, 1.6f, k);
                    Add(points[r, s - 1], points[r, s], w * 1.2f, w, Mathf.Lerp(0.95f, 0.55f, k));
                    if (s >= 2 && Random.value < 0.30f) // a side crack
                        Add(points[r, s], points[r, s] + Dir(angle + Random.Range(25f, 50f) * (Random.value < 0.5f ? -1 : 1)) * length * Random.Range(0.10f, 0.24f), w * 0.8f, 0.8f, 0.5f);
                }
            }
            // The web between the rays: dense near the hole, broken up further out.
            for (int r = 0; r < rays; r++)
            {
                int q = (r + 1) % rays;
                for (int s = 1; s < steps; s++)
                    if (s <= reach[r] && s <= reach[q] && Random.value < 0.95f - s * 0.19f)
                        Add(points[r, s], points[q, s], 3.0f, 3.0f, 0.62f - s * 0.07f);
                Add(points[r, 0], points[q, 0], 7f, 7f, 0.95f); // rim of the hole
                Add(points[r, 0], points[(r + 3) % rays, 0], 6f, 6f, 0.55f);
            }
        }

        static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        void Add(Vector2 a, Vector2 b, float wa, float wb, float alpha) => lines.Add(new Line { A = a, B = b, WidthA = wa, WidthB = wb, Alpha = alpha });

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            // A dark edge just beside each bright one makes it read as glass on any background.
            foreach (var l in lines) Draw(vh, l, new Vector2(2.2f, -2.6f), 1.5f, new Color(0f, 0.02f, 0.04f, l.Alpha * 0.55f));
            foreach (var l in lines) Draw(vh, l, Vector2.zero, 1f, new Color(0.93f, 0.97f, 1f, l.Alpha));
        }

        static void Draw(VertexHelper vh, Line l, Vector2 offset, float widen, Color32 c)
        {
            var d = (l.B - l.A).normalized;
            var n = new Vector2(-d.y, d.x);
            var a = l.A + offset;
            var b = l.B + offset;
            int i = vh.currentVertCount;
            vh.AddVert(a - n * l.WidthA * widen, c, new Vector2(0.5f, 0f));
            vh.AddVert(a + n * l.WidthA * widen, c, new Vector2(0.5f, 1f));
            vh.AddVert(b + n * l.WidthB * widen, c, new Vector2(0.5f, 1f));
            vh.AddVert(b - n * l.WidthB * widen, c, new Vector2(0.5f, 0f));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
