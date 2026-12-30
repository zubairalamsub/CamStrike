using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Keeps the game smooth on slower or hot phones: if a match runs below about 50 frames a second for a few seconds,
    /// the guns are drawn at a lower resolution and person detection gets more time per run. It never steps back up in
    /// the same session, so the picture does not keep changing.
    /// </summary>
    public class Quality : MonoBehaviour
    {
        /// <summary>0 = best, 2 = lightest.</summary>
        public static int Level { get; private set; }

        public static int GunHeight => Level == 0 ? 1080 : Level == 1 ? 810 : 648;
        public static int GunSamples => Level == 0 ? 4 : 2;
        /// <summary>Frames over which one detection run is spread.</summary>
        public static int DetectFrames => Level == 0 ? 3 : Level == 1 ? 5 : 8;
        /// <summary>Seconds from the start of one run to the next.</summary>
        public static float DetectInterval => Level == 0 ? 0.10f : Level == 1 ? 0.13f : 0.18f;

        const float Window = 3f;
        float time;
        int frames;

        void Update()
        {
            var detector = GameRoot.Instance.Detector;
            float dt = Time.unscaledDeltaTime;
            // Only a running match counts, and a pause (a phone call, a loading hitch) starts the count again.
            if (Level >= 2 || !detector.Active || !detector.Ready || dt > 0.25f) { time = 0f; frames = 0; return; }
            time += dt;
            frames++;
            if (time < Window) return;
            if (frames / time < 50f)
            {
                Level++;
                Debug.Log($"[Quality] {frames / time:0} frames a second, going to level {Level}");
            }
            time = 0f;
            frames = 0;
        }
    }

    /// <summary>Ready-made number texts, so the HUD does not create new strings every frame.</summary>
    public static class Numbers
    {
        static readonly string[] plain = new string[256], percent = new string[101];

        public static string Text(int n) => n < 0 || n >= plain.Length ? n.ToString() : plain[n] ??= n.ToString();
        public static string Percent(int n) => n < 0 || n >= percent.Length ? n + "%" : percent[n] ??= n + "%";
    }
}
