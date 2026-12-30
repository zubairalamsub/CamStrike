using System;
using System.Collections.Generic;
using UnityEngine;

namespace CamStrike
{
    /// <summary>Every UI shape and icon, drawn in code so they stay sharp and need no image files.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>Panel with two cut corners (top-left, bottom-right). Stretches without distorting.</summary>
        public static Sprite Cut => Get("cut", () => Nine(64, 20, (x, y) => CutDistance(x, y, 64, 18f)));
        public static Sprite CutLine => Get("cutline", () => Nine(64, 20, (x, y) => { float d = CutDistance(x, y, 64, 18f); return Mathf.Max(d, -d - 2.5f); }));
        /// <summary>Smaller cuts for chips, inputs and bars.</summary>
        public static Sprite CutSmall => Get("cutsmall", () => Nine(32, 10, (x, y) => CutDistance(x, y, 32, 8f)));
        public static Sprite Pill => Get("pill", () => Nine(64, 31, (x, y) => Vector2.Distance(new Vector2(x, y), new Vector2(32, 32)) - 31f));
        public static Sprite Circle => Get("circle", () => Plain(256, (x, y) => Len(x - 128, y - 128) - 126f));
        public static Sprite Ring => Get("ring", () => Plain(256, (x, y) => Mathf.Abs(Len(x - 128, y - 128) - 120f) - 5f));
        public static Sprite ThinRing => Get("thinring", () => Plain(256, (x, y) => Mathf.Abs(Len(x - 128, y - 128) - 124f) - 1.8f));

        /// <summary>Four corner brackets that frame a person.</summary>
        public static Sprite Corners => Get("corners", () => Nine(96, 40, (x, y) =>
        {
            float ex = Mathf.Min(x, 96 - x), ey = Mathf.Min(y, 96 - y); // distance to the nearest edges
            float barH = Mathf.Max(ey - 5f, ex - 34f), barV = Mathf.Max(ex - 5f, ey - 34f);
            return Mathf.Min(barH, barV);
        }));

        /// <summary>Clear in the middle, solid at the edges: damage flash and menu shading.</summary>
        public static Sprite Vignette => Get("vignette", () => Shade(256, 128, (u, v) =>
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f, dy = Mathf.Abs(v - 0.5f) * 2f;
            float d = Mathf.Pow(Mathf.Pow(dx, 3f) + Mathf.Pow(dy, 3f), 1f / 3f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.12f, d));
        }));
        /// <summary>Soft round glow.</summary>
        public static Sprite Glow => Get("glow", () => Shade(128, 128, (u, v) =>
        {
            float d = Mathf.Clamp01(1f - Len(u - 0.5f, v - 0.5f) * 2f);
            return d * d * (3f - 2f * d);
        }));
        /// <summary>Soft across its height: stretched along a thin quad it gives a smooth line at any angle.</summary>
        public static Sprite SoftLine => Get("softline", () => Shade(4, 16, (u, v) => { float d = 1f - Mathf.Abs(v - 0.5f) * 2f; return Mathf.Clamp01(d * 1.7f); }));
        /// <summary>Solid at the left, clear at the right.</summary>
        public static Sprite FadeRight => Get("faderight", () => Shade(128, 4, (u, v) => Mathf.SmoothStep(1f, 0f, u)));
        /// <summary>Solid at the bottom, clear at the top.</summary>
        public static Sprite FadeUp => Get("fadeup", () => Shade(4, 128, (u, v) => Mathf.SmoothStep(1f, 0f, v)));

        // ------------------------------------------------------------- icons (drawn on a 100 x 100 grid)

        public static Sprite Pause => Icon("pause", p => Mathf.Min(Box(p, 35, 50, 8, 28), Box(p, 65, 50, 8, 28)));
        public static Sprite Back => Icon("back", p => Mathf.Min(Seg(p, 62, 22, 34, 50, 7), Seg(p, 34, 50, 62, 78, 7)));
        public static Sprite Check => Icon("check", p => Mathf.Min(Seg(p, 22, 50, 42, 30, 7), Seg(p, 42, 30, 78, 70, 7)));
        public static Sprite Reload => Icon("reload", p =>
        {
            float ring = Mathf.Abs(Len(p.x - 50, p.y - 50) - 28) - 6f;
            float a = Mathf.Atan2(p.y - 50, p.x - 50) * Mathf.Rad2Deg;
            if (a < 0f && a > -72f) ring = Mathf.Max(ring, 4f);     // gap in front of the arrow
            float head = Tri(p, new Vector2(59, 53), new Vector2(97, 53), new Vector2(78, 25));
            return Mathf.Min(ring, head);
        });
        public static Sprite Scope => Icon("scope", p =>
        {
            float d = Mathf.Abs(Len(p.x - 50, p.y - 50) - 27) - 4.5f;
            d = Mathf.Min(d, Mathf.Min(Seg(p, 50, 88, 50, 62, 4.5f), Seg(p, 50, 12, 50, 38, 4.5f)));
            d = Mathf.Min(d, Mathf.Min(Seg(p, 12, 50, 38, 50, 4.5f), Seg(p, 88, 50, 62, 50, 4.5f)));
            return d;
        });
        public static Sprite Gear => Icon("gear", p =>
        {
            float r = Len(p.x - 50, p.y - 50), a = Mathf.Atan2(p.y - 50, p.x - 50);
            float outer = 30f + 8f * Mathf.Clamp(Mathf.Cos(a * 8f) * 2.4f, -1f, 1f);
            return Mathf.Max(r - outer, 14f - r);
        });
        /// <summary>A round on its way: the fire button.</summary>
        public static Sprite Bullet => Icon("bullet", p =>
        {
            var q = Rot(p, 45f);
            float body = Box(q, 46, 50, 20, 13);
            float nose = Mathf.Max(Len(q.x - 60, (q.y - 50) * 1.9f) - 25f, 66f - q.x);
            float baseRim = Box(q, 20, 50, 3.5f, 15);
            return Mathf.Min(Mathf.Min(body, nose), baseRim);
        });
        public static Sprite Heart => Icon("cross", p => Mathf.Min(Box(p, 50, 50, 11, 32), Box(p, 50, 50, 32, 11)));

        // ------------------------------------------------------------- distance helpers

        static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);

        static float CutDistance(float x, float y, float n, float cut)
        {
            float box = Mathf.Max(Mathf.Max(0.5f - x, x - (n - 0.5f)), Mathf.Max(0.5f - y, y - (n - 0.5f)));
            float topLeft = ((n - y) + x - cut) * -0.70711f;       // y runs up
            float bottomRight = (y + (n - x) - cut) * -0.70711f;
            return Mathf.Max(box, Mathf.Max(topLeft, bottomRight));
        }

        static float Box(Vector2 p, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(p.x - cx) - hx, dy = Mathf.Abs(p.y - cy) - hy;
            return Len(Mathf.Max(dx, 0), Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        static float Seg(Vector2 p, float ax, float ay, float bx, float by, float r)
        {
            var a = new Vector2(ax, ay);
            var ba = new Vector2(bx, by) - a;
            float h = Mathf.Clamp01(Vector2.Dot(p - a, ba) / ba.sqrMagnitude);
            return (p - a - ba * h).magnitude - r;
        }

        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float sign = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            float E(Vector2 u, Vector2 v)
            {
                var e = (v - u).normalized;
                return -((p.y - u.y) * e.x - (p.x - u.x) * e.y) * sign;
            }
            return Mathf.Max(E(a, b), Mathf.Max(E(b, c), E(c, a)));
        }

        static Vector2 Rot(Vector2 p, float deg)
        {
            float r = -deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            p -= new Vector2(50, 50);
            return new Vector2(p.x * c - p.y * s + 50, p.x * s + p.y * c + 50);
        }

        // ------------------------------------------------------------- painting

        static Sprite Get(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            return cache[key] = make();
        }

        static Sprite Icon(string key, Func<Vector2, float> distance)
        {
            const int n = 128;
            return Get("icon." + key, () => Plain(n, (x, y) => distance(new Vector2(x, y) * 100f / n) * n / 100f));
        }

        static Texture2D Paint(int n, Func<float, float, float> distance, bool mips)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, mips) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - distance(x + 0.5f, y + 0.5f)) * 255));
            tex.SetPixels32(px);
            tex.Apply(mips, true);
            return tex;
        }

        static Sprite Plain(int n, Func<float, float, float> distance) =>
            Sprite.Create(Paint(n, distance, true), new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

        static Sprite Nine(int n, int border, Func<float, float, float> distance) =>
            Sprite.Create(Paint(n, distance, false), new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));

        static Sprite Shade(int w, int h, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h)) * 255));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
