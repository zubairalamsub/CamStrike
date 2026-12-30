using UnityEngine;

namespace CamStrike
{
    public enum HitZone { None, Body, Head }

    /// <summary>Checks a screen point against the people the detector currently sees.</summary>
    public class HitResolver
    {
        /// <summary>Top part of a person box that counts as the head.</summary>
        public const float HeadFraction = 0.2f;
        /// <summary>Ignore detections older than this (the view has moved on).</summary>
        public const float MaxAge = 0.6f;

        readonly CameraFeed feed;
        readonly PersonDetector detector;

        public HitResolver(CameraFeed feed, PersonDetector detector)
        {
            this.feed = feed;
            this.detector = detector;
        }

        public HitZone Test(Vector2 screenPoint)
        {
            if (detector == null || Time.time - detector.LastUpdate > MaxAge) return HitZone.None;
            var p = feed.ScreenToUpright(screenPoint);
            var best = HitZone.None;
            foreach (var person in detector.People)
            {
                var r = person.Rect;
                if (!r.Contains(p)) continue;
                if (p.y >= r.yMax - r.height * HeadFraction) return HitZone.Head;
                best = HitZone.Body;
            }
            return best;
        }
    }
}
