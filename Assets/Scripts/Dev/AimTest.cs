#if UNITY_STANDALONE
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// "-aim &lt;photo of a person&gt;": a pretend phone turns in a pretend room with that person in it. The camera picture is
    /// 30 a second and late, the sensor axes are turned, as on a real phone. The real detector and calibration run, and
    /// the box is compared with where the person really is in the picture, every frame, with and without tracking.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class AimTest : MonoBehaviour
    {
        public string Photo;

        const float Focal = 0.95f, Delay = 0.085f; // what the calibration has to find out
        const int Axes = 1;
        const int RoomW = 3072, RoomH = 1440;

        GameRoot game;
        Texture2D person;
        RenderTexture room, view;
        float speed, walk;                    // how fast the phone turns / the person walks
        float start, lastPicture = -1f, lastTime;
        Vector2 lastAngle;
        Rect truth;
        bool measuring;
        int frames, rawHits, newHits, seen;
        float rawError, newError;
        readonly List<float> rawAll = new List<float>(), newAll = new List<float>();

        /// <summary>Where the phone points (radians, x = left, y = up): uneven, like a hand following a target.</summary>
        Vector2 Angle(float t) => new Vector2(
            Mathf.Sin(t * 2.1f) * 0.13f + Mathf.Sin(t * 3.7f + 1f) * 0.05f,
            Mathf.Sin(t * 1.6f + 2f) * 0.05f + Mathf.Sin(t * 4.3f) * 0.015f) * speed;

        float Walk(float t) => Mathf.Sin(t * 1.3f) * walk; // in picture heights

        IEnumerator Start()
        {
            while (GameRoot.Instance == null || GameRoot.Instance.UI == null || !GameRoot.Instance.Detector.Ready) yield return null;
            game = GameRoot.Instance;
            QualitySettings.vSyncCount = 0;
            person = new Texture2D(2, 2);
            person.LoadImage(File.ReadAllBytes(Photo));
            view = new RenderTexture(1280, 720, 0);
            MakeRoom();
            game.Motion.Simulated = true;
            game.Motion.Reset();
            CameraFeed.TestPicture = view;
            start = Time.unscaledTime;
            speed = 1f;
            Picture(true);
            game.Feed.StartCamera();
            game.Detector.Active = true;

            float t0 = Time.unscaledTime;
            while (!game.Motion.Ready && Time.unscaledTime - t0 < 15f) yield return null;
            Debug.Log($"[Aim] calibrated: {game.Motion.Ready} after {Time.unscaledTime - t0:0.0} s of looking around");
            yield return new WaitForSecondsRealtime(4f);
            Debug.Log($"[Aim] found {game.Motion.Summary}   (truth: focal {Focal}, delay {Delay * 1000f:0} ms plus up to a frame, axes {Axes})");

            yield return Phase("holding still", 0.05f, 0f);
            yield return Phase("turning", 1f, 0f);
            yield return Phase("turning fast", 3f, 0f);
            yield return Phase("person walking", 0.05f, 0.35f);
            yield return Phase("both", 1f, 0.35f);
            Application.Quit();
        }

        IEnumerator Phase(string name, float turn, float walking)
        {
            speed = turn; walk = walking;
            lastAngle = Angle(Time.unscaledTime - start); // no jump in the sensor
            yield return new WaitForSecondsRealtime(0.8f);
            frames = rawHits = newHits = seen = 0;
            rawError = newError = 0f;
            rawAll.Clear(); newAll.Clear();
            measuring = true;
            yield return new WaitForSecondsRealtime(6f);
            measuring = false;
            rawAll.Sort(); newAll.Sort();
            int n = Mathf.Max(1, seen);
            float P95(List<float> l) => l.Count == 0 ? 0f : l[(int)(l.Count * 0.95f)];
            Debug.Log($"[Aim] {name,-15} box off by (body widths)  before {rawError / n:0.00}, worst 5% {P95(rawAll):0.00}   now {newError / n:0.00}, worst 5% {P95(newAll):0.00}   " +
                      $"shots at the edge of the body that count  before {100f * rawHits / (2 * frames):0}%  now {100f * newHits / (2 * frames):0}%");
        }

        void Update()
        {
            if (game == null || start == 0f) return;
            float now = Time.unscaledTime;
            var angle = Angle(now - start);
            if (lastTime > 0f && now > lastTime)
            {
                var rate = (angle - lastAngle) / (now - lastTime); // x = turning left, y = tilting up
                // Screen axes would be (up, left); this pretend sensor is mounted a quarter turn round, plus some noise.
                var a = new Vector2(rate.y, rate.x);
                a = new Vector2(a.y, -a.x);
                game.Motion.Record(now, new Vector3(a.x + Random.Range(-0.01f, 0.01f), a.y + Random.Range(-0.01f, 0.01f), 0f));
            }
            lastAngle = angle;
            lastTime = now;
            Picture(false);
        }

        /// <summary>30 pictures a second, each showing the room as it was a moment ago.</summary>
        void Picture(bool force)
        {
            float now = Time.unscaledTime;
            if (!force && now - lastPicture < 0.0325f) return;
            lastPicture = now;
            CameraFeed.TestPictureTime = now;
            float t = now - start - Delay;
            var s = Angle(t) * Focal * 720f;         // turning left moves the picture right, tilting up moves it down
            var origin = new Vector2((RoomW - 1280) * 0.5f - s.x, (RoomH - 720) * 0.5f + s.y);
            float tall = 330f, wide = tall * person.width / person.height;
            var at = new Vector2(RoomW * 0.5f - wide * 0.5f + Walk(t) * 720f - origin.x, RoomH * 0.5f - tall * 0.5f - origin.y);

            Graphics.Blit(room, view, new Vector2(1280f / RoomW, 720f / RoomH), new Vector2(origin.x / RoomW, origin.y / RoomH));
            var old = RenderTexture.active;
            RenderTexture.active = view;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, 1280, 0, 720);
            Graphics.DrawTexture(new Rect(at.x, at.y + tall, wide, -tall), person);
            GL.PopMatrix();
            RenderTexture.active = old;
            truth = new Rect(at.x / 1280f, at.y / 720f, wide / 1280f, tall / 720f);
        }

        void LateUpdate()
        {
            if (!measuring) return;
            frames++;
            // Aim 25% inside each side of the body: easy to miss if the box is off.
            var left = new Vector2(truth.x + truth.width * 0.25f, truth.center.y);
            var right = new Vector2(truth.xMax - truth.width * 0.25f, truth.center.y);
            bool a = Look(game.Detector.Latest, left, right, ref rawHits, out float ea);
            bool b = Look(game.Detector.People, left, right, ref newHits, out float eb);
            if (!a || !b) return;
            seen++;
            rawError += ea; newError += eb;
            rawAll.Add(ea); newAll.Add(eb);
        }

        bool Look(List<PersonBox> people, Vector2 left, Vector2 right, ref int hits, out float error)
        {
            error = float.MaxValue;
            bool l = false, r = false;
            foreach (var p in people)
            {
                l |= p.Rect.Contains(left);
                r |= p.Rect.Contains(right);
                error = Mathf.Min(error, Mathf.Abs(p.Rect.center.x - truth.center.x) / truth.width);
            }
            hits += (l ? 1 : 0) + (r ? 1 : 0);
            return people.Count > 0;
        }

        void MakeRoom()
        {
            var tex = new Texture2D(RoomW / 4, RoomH / 4, TextureFormat.RGB24, false);
            var rnd = new System.Random(4);
            var px = new Color32[tex.width * tex.height];
            for (int y = 0; y < tex.height; y++)
            for (int x = 0; x < tex.width; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.25f + Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.12f + 0.35f;
                px[y * tex.width + x] = new Color(n * 1.04f, n, n * 0.94f);
            }
            for (int i = 0; i < 40; i++) // furniture
            {
                int bw = rnd.Next(15, 90), bh = rnd.Next(15, 90), bx = rnd.Next(0, tex.width - bw), by = rnd.Next(0, tex.height - bh);
                float v = 0.15f + (float)rnd.NextDouble() * 0.7f;
                for (int y = by; y < by + bh; y++) for (int x = bx; x < bx + bw; x++) px[y * tex.width + x] = new Color(v, v * 0.95f, v * 0.85f);
            }
            tex.SetPixels32(px);
            tex.Apply();
            room = new RenderTexture(RoomW, RoomH, 0);
            Graphics.Blit(tex, room);
        }
    }
}
#endif
