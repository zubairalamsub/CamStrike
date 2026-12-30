using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CamStrike
{
    /// <summary>
    /// Knows how the camera picture moves when you turn the phone, from its motion sensor.
    /// Every phone differs (lens angle, which way the sensor axes point, how late the camera picture is), so this
    /// works those out by itself: while you look around it compares small copies of the picture with the sensor.
    /// Until that has worked once, <see cref="Shift"/> is zero and nothing is corrected.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class CameraMotion : MonoBehaviour
    {
        public CameraFeed feed;
        public PersonDetector detector;

        /// <summary>Calibrated: <see cref="Shift"/> can be trusted.</summary>
        public bool Ready { get; private set; }
        /// <summary>How the picture is moving now, in radians a second (x right, y up). For the gun's sway.</summary>
        public Vector2 Flow { get; private set; }
        public string Summary => $"focal {focal:0.00} (of picture height), delay {lag * 1000f:0} ms, axes {axes}, fit {fit * 100f:0}%, {samples} samples, rows {rowsDown}";

        /// <summary>Tests feed their own sensor values with <see cref="Record"/>.</summary>
        [NonSerialized] public bool Simulated;

        void Update()
        {
            bool on = detector != null && detector.Active && feed.IsReady;
            if (!Simulated)
            {
                if (!SystemInfo.supportsGyroscope) return;
                if (Input.gyro.enabled != on)
                {
                    Input.gyro.enabled = on;
                    if (on) { Input.gyro.updateInterval = 0.01f; count = 0; hasBefore = false; }
                }
                if (on) Record(Time.unscaledTime, Input.gyro.rotationRateUnbiased);
            }
            if (on) Calibrate();
        }

        // ------------------------------------------------------------------ sensor history

        const int Size = 512; // some seconds of frames
        readonly float[] times = new float[Size];
        readonly Vector2[] sums = new Vector2[Size]; // total angle turned about the phone's x and y since the start
        int count;

        public void Record(float time, Vector3 rate)
        {
            float dt = count > 0 ? time - times[(count - 1) % Size] : 0f;
            if (count > 0 && dt <= 0f) return;
            if (dt > 0.5f) { count = 0; dt = 0f; hasBefore = false; } // a pause: start over
            var before = count > 0 ? sums[(count - 1) % Size] : Vector2.zero;
            times[count % Size] = time;
            sums[count % Size] = before + new Vector2(rate.x, rate.y) * dt;
            count++;
            Flow = Turn(axes, new Vector2(rate.x, rate.y));
        }

        Vector2 SumAt(float t)
        {
            if (count == 0) return Vector2.zero;
            int oldest = Mathf.Max(0, count - Size);
            for (int i = count - 1; i > oldest; i--)
            {
                float a = times[(i - 1) % Size], b = times[i % Size];
                if (t >= b) return sums[i % Size];
                if (t >= a) return Vector2.Lerp(sums[(i - 1) % Size], sums[i % Size], (t - a) / (b - a));
            }
            return sums[oldest % Size];
        }

        /// <summary>
        /// Sensor turn to picture movement. 0 = sensor axes match the screen: turning left moves the picture right,
        /// tilting up moves it down. 1..3 = the axes are turned by quarter turns.
        /// </summary>
        static Vector2 Turn(int axes, Vector2 a)
        {
            for (int i = 0; i < axes; i++) a = new Vector2(-a.y, a.x);
            return new Vector2(a.y, -a.x);
        }

        /// <summary>How far things in the picture moved between two pictures (their <see cref="CameraFeed.PictureTime"/>), in upright image coords.</summary>
        public Vector2 Shift(float from, float to)
        {
            if (!Ready || count < 2 || from == to) return Vector2.zero;
            var s = Turn(axes, SumAt(to - lag) - SumAt(from - lag)) * focal;
            return new Vector2(s.x / feed.Aspect, s.y);
        }

        // ------------------------------------------------------------------ calibration

        const int W = 96, H = 54, Lags = 11, Enough = 90;
        const float LagStep = 0.02f;
        float focal = 1f, lag, fit;
        int axes, samples;
        readonly float[,] along = new float[Lags, 4];
        readonly float[] turned = new float[Lags];
        float moved;

        RenderTexture small;
        int[] now = new int[W * H], before = new int[W * H];
        float beforeTime, askedTime;
        bool hasBefore, busy;
        Action<AsyncGPUReadbackRequest> onPicture;

        const string Key = "cs.motion";

        void Awake()
        {
            onPicture = OnPicture;
            // Start from what this phone taught us last time.
            var p = PlayerPrefs.GetString(Key, "").Split(' ');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (p.Length == 3 && int.TryParse(p[0], out int k) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out float f)
                && float.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out float l) && k >= 0 && k < 4 && Sensible(f))
            {
                axes = k; focal = f; lag = l; Ready = true;
            }
        }

        void OnDestroy() { if (small != null) small.Release(); }

        /// <summary>Forget everything learned (tests).</summary>
        public void Reset()
        {
            Ready = false;
            axes = 0;
            fit = 0f;
            Forget();
        }

        /// <summary>Drop the measurements but keep a calibration that already works.</summary>
        void Forget()
        {
            samples = 0;
            moved = 0f;
            Array.Clear(along, 0, along.Length);
            Array.Clear(turned, 0, turned.Length);
            hasBefore = false;
        }

        static bool Sensible(float f) => f > 0.4f && f < 2.6f; // a vertical view of about 22 to 100 degrees

        int rowsDown = -1; // do pictures come back from the graphics chip top row first? -1 = not known yet

        /// <summary>That differs between graphics systems, so ask once with a picture that is white at the bottom.</summary>
        void CheckRows()
        {
            busy = true;
            var t = new Texture2D(1, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            t.SetPixel(0, 0, Color.white);
            t.SetPixel(0, 1, Color.black);
            t.Apply();
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(t, rt);
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, r =>
            {
                busy = false;
                if (!r.hasError) rowsDown = r.GetData<Color32>()[0].r > 128 ? 0 : 1;
            });
            RenderTexture.ReleaseTemporary(rt);
            Destroy(t);
        }

        void Calibrate()
        {
            if (samples >= Enough || busy || feed.Sideways || !feed.NewPicture) return;
            if (hasBefore && feed.PictureTime - beforeTime < 0.05f) return;
            if (!SystemInfo.supportsAsyncGPUReadback) return;
            if (rowsDown < 0) { CheckRows(); return; }
            if (small == null) small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "MotionPicture" };
            // Halve twice on the way down so fine detail does not flicker from picture to picture.
            var step = RenderTexture.GetTemporary(W * 4, H * 4, 0, RenderTextureFormat.ARGB32);
            var step2 = RenderTexture.GetTemporary(W * 2, H * 2, 0, RenderTextureFormat.ARGB32);
            feed.CopyUpright(step, new Rect(0, 0, 1, 1));
            Graphics.Blit(step, step2);
            Graphics.Blit(step2, small);
            RenderTexture.ReleaseTemporary(step);
            RenderTexture.ReleaseTemporary(step2);
            askedTime = feed.PictureTime;
            busy = true;
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, onPicture);
        }

        void OnPicture(AsyncGPUReadbackRequest r)
        {
            busy = false;
            if (this == null || r.hasError) return;
            var px = r.GetData<Color32>();
            for (int y = 0; y < H; y++)
            {
                int from = (rowsDown == 1 ? H - 1 - y : y) * W, to = y * W;
                for (int x = 0; x < W; x++) { var c = px[from + x]; now[to + x] = c.r * 5 + c.g * 9 + c.b * 2; } // 0..4080
            }

            if (hasBefore && askedTime - beforeTime < 0.25f && PictureShift.Measure(before, now, W, H, out var s))
                Learn(beforeTime, askedTime, new Vector2(s.x / W * feed.Aspect, s.y / H));
            (before, now) = (now, before);
            beforeTime = askedTime;
            hasBefore = true;
        }

        /// <summary>One measurement: between two pictures everything moved by <paramref name="s"/> (in picture heights).</summary>
        void Learn(float t0, float t1, Vector2 s)
        {
            if (s.magnitude < 0.008f && (SumAt(t1) - SumAt(t0)).magnitude < 0.008f) return; // standing still teaches nothing
            samples++;
            moved += s.sqrMagnitude;
            for (int l = 0; l < Lags; l++)
            {
                var a = SumAt(t1 - l * LagStep) - SumAt(t0 - l * LagStep);
                turned[l] += a.sqrMagnitude;
                for (int k = 0; k < 4; k++) along[l, k] += Vector2.Dot(Turn(k, a), s);
            }
            if (samples < 12 || moved < 0.004f) { StartOverIfStuck(0f, 0f, 0, 0); return; }

            // Which delay and axis direction explain the movement best? (1 = perfectly)
            int bestL = 0, bestK = 0;
            float best = 0f;
            for (int l = 0; l < Lags; l++)
                for (int k = 0; k < 4; k++)
                    if (Fit(l, k) > best) { best = Fit(l, k); bestL = l; bestK = k; }
            float f = along[bestL, bestK] / Mathf.Max(1e-6f, turned[bestL]);
            if (best < 0.80f || !Sensible(f))
            {
                StartOverIfStuck(best, f, bestL, bestK);
                return;
            }

            // The true delay lies between the tried ones: take the top of a parabola through the best three.
            float peak = bestL;
            if (bestL > 0 && bestL < Lags - 1)
            {
                float a = Fit(bestL - 1, bestK), c = Fit(bestL + 1, bestK), d = a - 2f * best + c;
                if (d < -1e-6f) peak += Mathf.Clamp(0.5f * (a - c) / d, -0.5f, 0.5f);
            }
            bool first = !Ready;
            axes = bestK; focal = f; lag = peak * LagStep; fit = best;
            Ready = true;
            if (first || samples == Enough) Debug.Log("[Motion] " + Summary);
            if (samples == Enough && !Simulated)
            {
                PlayerPrefs.SetString(Key, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1:0.0000} {2:0.0000}", axes, focal, lag));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Enough samples but no clear answer (people walking through the picture, a blank wall): try again with fresh ones.</summary>
        void StartOverIfStuck(float best, float f, int l, int k)
        {
            if (samples < Enough) return;
            Debug.Log($"[Motion] not sure yet: best fit {best * 100f:0}%, focal {f:0.00}, delay {l * LagStep * 1000f:0} ms, axes {k}, rows {rowsDown}, moved {moved:0.0000}");
            Forget();
        }

        float Fit(int l, int k)
        {
            float d = along[l, k];
            return d <= 0f ? 0f : d * d / Mathf.Max(1e-9f, turned[l] * moved);
        }
    }

    /// <summary>Finds how far one small grey picture is shifted against another.</summary>
    public static class PictureShift
    {
        static int[] halfA, halfB;

        /// <param name="shift">Pixels that the content moved from a to b (x right, y up).</param>
        /// <returns>False if the pictures do not match clearly (blur, a blank wall, too fast).</returns>
        public static bool Measure(int[] a, int[] b, int w, int h, out Vector2 shift)
        {
            shift = Vector2.zero;
            int hw = w / 2, hh = h / 2;
            if (halfA == null || halfA.Length != hw * hh) { halfA = new int[hw * hh]; halfB = new int[hw * hh]; }
            Half(a, halfA, w, hw, hh);
            Half(b, halfB, w, hw, hh);

            const int rx = 11, ry = 7;
            float best = float.MaxValue, sum = 0f;
            int bx = 0, by = 0, n = 0;
            int meanHalf = Mean(halfB) - Mean(halfA);
            for (int dy = -ry; dy <= ry; dy++)
            for (int dx = -rx; dx <= rx; dx++)
            {
                float d = Difference(halfA, halfB, hw, hh, dx, dy, meanHalf);
                sum += d; n++;
                if (d < best) { best = d; bx = dx; by = dy; }
            }
            if (Mathf.Abs(bx) == rx || Mathf.Abs(by) == ry) return false;
            if (sum / n < 40f || best > 0.55f * sum / n) return false;

            int mean = Mean(b) - Mean(a);
            int fx = bx * 2, fy = by * 2;
            float fine = float.MaxValue;
            for (int dy = by * 2 - 2; dy <= by * 2 + 2; dy++)
            for (int dx = bx * 2 - 2; dx <= bx * 2 + 2; dx++)
            {
                float d = Difference(a, b, w, h, dx, dy, mean);
                if (d < fine) { fine = d; fx = dx; fy = dy; }
            }
            shift = new Vector2(
                fx + Between(Difference(a, b, w, h, fx - 1, fy, mean), fine, Difference(a, b, w, h, fx + 1, fy, mean)),
                fy + Between(Difference(a, b, w, h, fx, fy - 1, mean), fine, Difference(a, b, w, h, fx, fy + 1, mean)));
            return true;
        }

        /// <summary>Part-pixel position of the minimum, for a V-shaped curve (sums of absolute differences are).</summary>
        static float Between(float left, float mid, float right)
        {
            float side = Mathf.Max(left, right) - mid;
            return side < 1e-3f ? 0f : Mathf.Clamp(0.5f * (left - right) / side, -0.5f, 0.5f);
        }

        static void Half(int[] from, int[] to, int w, int hw, int hh)
        {
            for (int y = 0; y < hh; y++)
            for (int x = 0; x < hw; x++)
            {
                int i = y * 2 * w + x * 2;
                to[y * hw + x] = (from[i] + from[i + 1] + from[i + w] + from[i + w + 1]) >> 2;
            }
        }

        static int Mean(int[] p) { long s = 0; foreach (int v in p) s += v; return (int)(s / p.Length); }

        /// <summary>Average difference where a, moved by (dx, dy), overlaps b. The mean is taken out: phones change exposure as you turn.</summary>
        static float Difference(int[] a, int[] b, int w, int h, int dx, int dy, int mean)
        {
            int x0 = Math.Max(0, -dx), x1 = Math.Min(w, w - dx), y0 = Math.Max(0, -dy), y1 = Math.Min(h, h - dy);
            long s = 0;
            for (int y = y0; y < y1; y++)
            {
                int i = y * w, j = (y + dy) * w + dx;
                for (int x = x0; x < x1; x++)
                {
                    int d = b[j + x] - a[i + x] - mean;
                    s += d < 0 ? -d : d;
                }
            }
            return s / (float)((x1 - x0) * (y1 - y0));
        }
    }
}
