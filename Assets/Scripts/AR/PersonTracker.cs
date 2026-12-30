using System.Collections.Generic;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Turns detections (about 10 a second, each a little old) into boxes that sit on people in every picture:
    /// moves them with the camera, continues a walking person's movement, and bridges a missed detection.
    /// </summary>
    public class PersonTracker
    {
        /// <summary>A known person is still believed at this score; a new one needs the detector's full threshold.</summary>
        public const float KeepScore = 0.18f;
        /// <summary>Seconds a person may go unseen before the box is dropped.</summary>
        const float Patience = 0.35f;
        /// <summary>Never guess a person's own movement further ahead than this.</summary>
        const float LookAhead = 0.25f;

        class Track { public Rect Box; public Vector2 Speed; public float Time, Seen, Score; public bool Used; }

        readonly List<Track> tracks = new List<Track>();
        readonly CameraMotion motion;

        public PersonTracker(CameraMotion cameraMotion) => motion = cameraMotion;

        public void Clear() => tracks.Clear();

        Vector2 CameraShift(float from, float to) => motion != null ? motion.Shift(from, to) : Vector2.zero;

        /// <param name="found">People in one picture, best first.</param>
        /// <param name="time">When that picture was taken from the camera feed.</param>
        public void Add(List<PersonBox> found, float time, float newScore)
        {
            foreach (var t in tracks)
            {
                float dt = Mathf.Max(0f, time - t.Time);
                t.Box.position += CameraShift(t.Time, time) + t.Speed * Mathf.Min(dt, LookAhead);
                t.Used = false;
            }

            foreach (var f in found)
            {
                Track best = null;
                float bestD = 1f;
                foreach (var t in tracks)
                {
                    if (t.Used) continue;
                    float d = Apart(t.Box, f.Rect);
                    if (d < bestD) { bestD = d; best = t; }
                }
                if (best == null)
                {
                    if (f.Score >= newScore)
                        tracks.Add(new Track { Box = f.Rect, Time = time, Seen = time, Score = f.Score, Used = true });
                    continue;
                }
                // What is left after the camera's movement is the person's own.
                var miss = f.Rect.center - best.Box.center;
                float gap = Mathf.Clamp(time - best.Seen, 0.05f, 0.4f);
                best.Speed += miss / gap * 0.35f;
                best.Speed = Vector2.ClampMagnitude(best.Speed, 2.5f * f.Rect.height); // 2.5 body heights a second is a sprint
                var size = Vector2.Lerp(best.Box.size, f.Rect.size, 0.6f);
                var centre = best.Box.center + miss * 0.8f;
                best.Box = new Rect(centre - size * 0.5f, size);
                best.Time = best.Seen = time;
                best.Score = f.Score;
                best.Used = true;
            }

            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                var t = tracks[i];
                if (t.Used) continue;
                t.Time = time;
                t.Speed *= 0.6f;
                if (time - t.Seen > Patience) tracks.RemoveAt(i);
            }
        }

        /// <summary>Everyone's box for the picture that is on screen now.</summary>
        public void Fill(List<PersonBox> to, float time)
        {
            to.Clear();
            foreach (var t in tracks)
            {
                var r = t.Box;
                r.position += CameraShift(t.Time, time) + t.Speed * Mathf.Clamp(time - t.Time, 0f, LookAhead);
                to.Add(new PersonBox { Rect = r, Score = t.Score });
            }
        }

        /// <summary>0 = same place and size, 1 or more = cannot be the same person.</summary>
        static float Apart(Rect a, Rect b)
        {
            float w = (a.width + b.width) * 0.5f, h = (a.height + b.height) * 0.5f;
            float ratio = a.height / Mathf.Max(1e-4f, b.height);
            if (ratio > 2f || ratio < 0.5f) return 1f;
            return Mathf.Max(Mathf.Abs(a.center.x - b.center.x) / (w * 1.4f), Mathf.Abs(a.center.y - b.center.y) / (h * 0.7f));
        }
    }
}
