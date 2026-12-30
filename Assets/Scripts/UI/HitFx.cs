using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>
    /// Sparks, flash and shockwave where your shots land. Each burst sticks to the person it hit and follows them,
    /// and is sized by how big they are in the picture, so it looks right near and far. Drawn behind the gun.
    /// </summary>
    public class HitFx : Graphic
    {
        class Burst
        {
            public float Age = 99f, Life, Power;
            public Vector2 Spot;     // where in the person's box, 0..1
            public Rect Box;         // that box in upright image coords
            public bool Head, Ring, Final;
            public int Sparks, Seed;
        }

        CameraFeed feed;
        PersonDetector detector;
        readonly Burst[] bursts = new Burst[24];
        int next;
        Burst last;
        bool drawing;
        static Texture2D atlas;
        static Material additive;

        public static HitFx Create(RectTransform layer, CameraFeed feed, PersonDetector detector)
        {
            var rt = UIFactory.Stretch(UIFactory.Rect("HitFx", layer));
            rt.pivot = Vector2.zero; // local coordinates are screen pixels
            var fx = rt.gameObject.AddComponent<HitFx>();
            fx.raycastTarget = false;
            fx.feed = feed;
            fx.detector = detector;
            if (additive == null) additive = new Material(Resources.Load<Shader>("Shaders/CamStrikeUIPremultiplied"));
            fx.material = additive;
            for (int i = 0; i < fx.bursts.Length; i++) fx.bursts[i] = new Burst();
            return fx;
        }

        public override Texture mainTexture => atlas != null ? atlas : (atlas = Paint());

        /// <summary>One pellet or bullet landed. Only the first of a shot gets the shockwave.</summary>
        public void Strike(Vector2 screen, HitZone zone, bool first, int pellets)
        {
            var p = feed.ScreenToUpright(screen);
            foreach (var person in detector.People)
            {
                var r = person.Rect;
                if (!r.Contains(p)) continue;
                var b = Take();
                b.Box = r;
                b.Spot = new Vector2((p.x - r.x) / r.width, (p.y - r.y) / r.height);
                b.Head = zone == HitZone.Head;
                b.Ring = first;
                b.Power = pellets > 1 ? 0.75f : b.Head ? 1.35f : 1f;
                b.Sparks = pellets > 1 ? 7 : b.Head ? 28 : 22;
                b.Life = b.Head ? 0.70f : 0.60f;
                last = b;
                return;
            }
        }

        /// <summary>The big one, when your shot takes the other player out.</summary>
        public void Finish(bool headshot)
        {
            if (last == null || last.Age > 1.5f) return;
            var from = last;
            var b = Take();
            b.Box = from.Box;
            b.Spot = Vector2.Lerp(from.Spot, new Vector2(0.5f, 0.6f), 0.5f);
            b.Head = headshot;
            b.Ring = b.Final = true;
            b.Power = 2.3f;
            b.Sparks = 46;
            b.Life = 0.95f;
        }

        public void Clear()
        {
            foreach (var b in bursts) b.Age = 99f;
            last = null;
            SetVerticesDirty();
        }

        Burst Take()
        {
            var b = bursts[next];
            next = (next + 1) % bursts.Length;
            b.Age = 0f;
            b.Final = false;
            b.Seed = Random.Range(0, 100000);
            return b;
        }

        void LateUpdate()
        {
            bool any = false;
            foreach (var b in bursts)
            {
                if (b.Age >= b.Life) { b.Age += Time.deltaTime; continue; }
                any = true;
                b.Age += Time.deltaTime;
                Follow(b);
            }
            if (any || drawing) SetVerticesDirty(); // once more after the last one, to clear it
            drawing = any;
        }

        /// <summary>Keep the burst on the person it hit as new detections come in.</summary>
        void Follow(Burst b)
        {
            float best = 0.25f;
            Rect to = b.Box;
            foreach (var p in detector.People)
            {
                float d = Vector2.Distance(p.Rect.center, b.Box.center);
                if (d < best) { best = d; to = p.Rect; }
            }
            float k = 1f - Mathf.Exp(-18f * Time.deltaTime);
            b.Box = new Rect(Vector2.Lerp(b.Box.position, to.position, k), Vector2.Lerp(b.Box.size, to.size, k));
        }

        // ------------------------------------------------------------------ drawing

        static readonly Color White = new Color(1f, 0.97f, 0.88f), Amber = new Color(1f, 0.62f, 0.12f), Red = new Color(1f, 0.20f, 0.10f);
        static readonly Vector4 GlowUv = new Vector4(0.004f, 0.01f, 0.496f, 0.99f), RingUv = new Vector4(0.504f, 0.01f, 0.996f, 0.99f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (feed == null) return;
            foreach (var b in bursts)
                if (b != null && b.Age < b.Life) Draw(vh, b);
        }

        void Draw(VertexHelper vh, Burst b)
        {
            var min = feed.UprightToScreen(b.Box.min);
            var max = feed.UprightToScreen(b.Box.max);
            var at = new Vector2(Mathf.Lerp(min.x, max.x, b.Spot.x), Mathf.Lerp(min.y, max.y, b.Spot.y));
            float unit = Mathf.Clamp(max.y - min.y, Screen.height * 0.16f, Screen.height * 0.9f) * b.Power;
            float t = b.Age, u = t / b.Life;
            var hot = b.Head ? Red : Amber;

            // Flash: a white core inside a coloured glow, gone in a tenth of a second.
            float flash = Mathf.Clamp01(1f - t / (b.Final ? 0.22f : 0.12f));
            if (flash > 0f)
            {
                Sprite(vh, at, unit * 0.16f, GlowUv, hot, flash);
                Sprite(vh, at, unit * 0.075f, GlowUv, White, flash);
            }
            if (b.Ring)
            {
                Shockwave(vh, at, unit, t / 0.30f, hot);
                if (b.Head || b.Final) Shockwave(vh, at, unit * 1.5f, (t - 0.07f) / 0.36f, White);
                if (b.Final) Shockwave(vh, at, unit * 1.9f, (t - 0.16f) / 0.50f, hot);
            }

            // Sparks: thrown out, slowed by the air, pulled down. Worked out from the age alone, so nothing is stored.
            float glow = u < 0.5f ? 1f : 1f - (u - 0.5f) * 2f;
            const float drag = 5.5f;
            for (int i = 0; i < b.Sparks; i++)
            {
                float a = Rnd(b.Seed, i * 3) * Mathf.PI * 2f;
                float speed = unit * Mathf.Lerp(0.6f, 2.3f, Mathf.Pow(Rnd(b.Seed, i * 3 + 1), 1.4f));
                float own = Mathf.Lerp(0.55f, 1f, Rnd(b.Seed, i * 3 + 2)); // some die early
                float s = t / own;
                if (s >= b.Life) continue;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.25f);
                float fall = Screen.height * 0.9f;
                var pos = at + dir * speed * (1f - Mathf.Exp(-drag * t)) / drag + Vector2.down * fall * t * t * 0.5f;
                var vel = dir * speed * Mathf.Exp(-drag * t) + Vector2.down * fall * t;
                float len = Mathf.Clamp(vel.magnitude * 0.035f, Screen.height * 0.004f, unit * 0.12f);
                float wide = Screen.height * 0.0038f * Mathf.Sqrt(b.Power) * (1.2f - s / b.Life);
                var along = vel.normalized;
                var side = new Vector2(-along.y, along.x);
                var c = Color.Lerp(White, hot, Mathf.Clamp01(s / b.Life * 2.2f));
                c.a = glow;
                Quad(vh, pos, along * len, side * wide * 1.9f, GlowUv, c);
            }
        }

        void Shockwave(VertexHelper vh, Vector2 at, float unit, float k, Color c)
        {
            if (k <= 0f || k >= 1f) return;
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            Sprite(vh, at, unit * 0.20f * Mathf.Max(0.15f, grow), RingUv, c, (1f - k) * (1f - k) * 0.95f);
        }

        static void Sprite(VertexHelper vh, Vector2 at, float half, Vector4 uv, Color c, float alpha)
        {
            c.a = alpha;
            Quad(vh, at, new Vector2(half, 0), new Vector2(0, half), uv, c);
        }

        static void Quad(VertexHelper vh, Vector2 at, Vector2 x, Vector2 y, Vector4 uv, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(at - x - y, c, new Vector2(uv.x, uv.y));
            vh.AddVert(at - x + y, c, new Vector2(uv.x, uv.w));
            vh.AddVert(at + x + y, c, new Vector2(uv.z, uv.w));
            vh.AddVert(at + x - y, c, new Vector2(uv.z, uv.y));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        /// <summary>The same "random" number every time for one spark of one burst.</summary>
        static float Rnd(int seed, int n)
        {
            uint h = (uint)(seed * 73856093 ^ (n + 1) * 19349663);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        /// <summary>Left half a soft glow, right half a ring. Mostly added to the picture but partly covering it, so it shows on a bright wall too.</summary>
        static Texture2D Paint()
        {
            const int n = 128;
            var tex = new Texture2D(n * 2, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * 2 * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x + 0.5f - n / 2, y + 0.5f - n / 2).magnitude / (n / 2);
                float g = Mathf.Clamp01(1f - r);
                g = g * g * (3f - 2f * g);
                float w = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / (r < 0.86f ? 0.22f : 0.08f));
                w = w * w;
                px[y * n * 2 + x] = new Color32((byte)(g * 255), (byte)(g * 255), (byte)(g * 255), (byte)(g * 200));
                px[y * n * 2 + n + x] = new Color32((byte)(w * 255), (byte)(w * 255), (byte)(w * 255), (byte)(w * 200));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
