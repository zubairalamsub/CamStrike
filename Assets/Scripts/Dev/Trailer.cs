#if UNITY_STANDALONE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// PC only: "-trailer &lt;folder&gt; [-fps 60]" plays short scripted scenes of the real game and saves every frame, plus a
    /// list of the sounds and when they played. The camera picture is a pretend room with a practice dummy.
    /// Tools/make_trailer.py turns the folder into a video.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class Trailer : MonoBehaviour
    {
        const float Focal = 0.95f;
        string folder;
        int fps = 60, frame;
        bool rolling;
        StreamWriter sounds;
        GameRoot game;
        MatchManager m;
        PlayerState me, other;
        RenderTexture picture;
        Material stage;

        // the dummy and the camera
        Func<float, float> walk = t => 0f;
        float walkStart, dummyX, dummyZ = 3.1f, phase, pace;
        float yaw, pitch, yawSpeed, pitchSpeed, aimHeight = 1.22f;
        float? look;              // fixed yaw instead of following the dummy
        bool showPeople = true;
        float lastPicture = -1f;
        PersonBox[] people = new PersonBox[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-trailer");
            if (i < 0 || i + 1 >= args.Length) return;
            var t = new GameObject("Trailer").AddComponent<Trailer>();
            t.folder = args[i + 1];
            int f = Array.IndexOf(args, "-fps");
            if (f >= 0) t.fps = int.Parse(args[f + 1]);
            DontDestroyOnLoad(t.gameObject);
            t.picture = new RenderTexture(1280, 720, 0) { filterMode = FilterMode.Bilinear };
            CameraFeed.TestPicture = t.picture;
            AudioListener.volume = 0f;
        }

        static void Set(object o, string property, object value) => o.GetType().GetProperty(property).SetValue(o, value);

        void Raise(GameEvent e)
        {
            var field = typeof(MatchManager).GetField("EventReceived", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            ((Action<GameEvent>)field.GetValue(m))?.Invoke(e);
        }

        static WaitForSeconds Wait(float s) => new WaitForSeconds(s);

        IEnumerator Record(string name)
        {
            sounds.WriteLine($"scene {name} {frame}");
            rolling = true;
            yield break;
        }

        IEnumerator Frames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (!rolling) continue;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"f{frame:00000}.jpg"), tex.EncodeToJPG(97));
                Destroy(tex);
                frame++;
            }
        }

        IEnumerator Start()
        {
            while (GameRoot.Instance == null || GameRoot.Instance.UI == null || !GameRoot.Instance.Detector.Ready) yield return null;
            game = GameRoot.Instance;
            m = game.Match;
            Directory.CreateDirectory(folder);
            sounds = new StreamWriter(Path.Combine(folder, "sounds.txt")) { AutoFlush = true };
            AudioManager.Played = (n, v, p, d) =>
            {
                if (rolling) sounds.WriteLine(string.Format(CultureInfo.InvariantCulture, "sound {0} {1} {2:0.000} {3:0.000} {4:0.000}", frame, n, v, p, d));
            };
            UnityEngine.EventSystems.EventSystem.current.enabled = false;
            game.Discovery.enabled = false;
            foreach (var q in FindObjectsByType<Quality>(FindObjectsSortMode.None)) q.enabled = false; // recording is slow; keep full quality
            stage = new Material(Resources.Load<Shader>("Shaders/CamStrikeStage"));
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureFramerate = fps;
            UnityEngine.Random.InitState(7);
            int keepWeapon = SoundSettings.StartWeapon;
            string keepName = SoundSettings.PlayerName;
            SoundSettings.PlayerName = "Zara";
            StartCoroutine(Frames());

            // A pretend two-player match, without any network.
            m.StartPractice();
            game.UI.BeginSession();
            Set(m, "Practice", false);
            me = m.Players[0];
            other = new PlayerState { Id = 1, Name = "Imran", Ready = true, Alive = true, Health = 100 };
            m.Players.Add(other);
            game.Overlay.enabled = true;
            game.Weapons.LocalHit += OnHit;
            Set(m, "TimeLeft", 214f);
            me.Kills = 3; other.Kills = 2;

            // 1. rifle bursts at a moving opponent (3 s)
            game.Weapons.ResetAll(2);
            Walk(t => -0.75f);
            yield return Wait(3f);
            Walk(t => t < 1.5f ? -0.75f + t * 0.85f : 0.525f - (t - 1.5f) * 0.7f);
            yield return Record("rifle");
            yield return Wait(0.12f);
            game.Weapons.TriggerDown(); yield return Wait(0.85f); game.Weapons.TriggerUp();
            yield return Wait(0.6f);
            game.Weapons.TriggerDown(); yield return Wait(1.0f); game.Weapons.TriggerUp();
            yield return Wait(0.6f);
            rolling = false;

            // 2. turning across the room (3 s)
            game.Weapons.ResetAll(0);
            other.Health = 100;
            look = 40f; yaw = 40f; yawSpeed = 0f;
            Walk(t => -1.15f + t * 0.12f);
            yield return Wait(2.5f);
            yield return Record("turn");
            yield return Wait(0.35f);
            look = null;
            yield return Wait(1.45f);
            for (int i = 0; i < 3; i++) { game.Weapons.TriggerDown(); yield return null; game.Weapons.TriggerUp(); yield return Wait(0.36f); }
            yield return Wait(0.4f);
            rolling = false;

            // 3. the four guns (1.5 s each)
            m.Leave();
            for (int w = 0; w < 4; w++)
            {
                SoundSettings.StartWeapon = w;
                if (w == 0) { game.UI.Show<LoadoutUI>(); yield return Wait(1f); yield return Record("guns"); }
                else FindFirstObjectByType<LoadoutUI>().OnShow();
                AudioManager.Play("rack", 0.8f);
                yield return Wait(1.5f);
            }
            yield return Wait(0.3f);
            rolling = false;

            // 4. lobby, then the countdown (3 s)
            SoundSettings.StartWeapon = 1;
            m.StartPractice();
            game.UI.BeginSession();
            Set(m, "Practice", false);
            me = m.Players[0];
            me.Ready = true; me.Weapon = 1;
            other = new PlayerState { Id = 1, Name = "Imran", Weapon = 2, Alive = true, Health = 100 };
            m.Players.Add(other);
            Set(m, "Phase", MatchPhase.Lobby);
            game.UI.Show<LobbyUI>();
            look = null;
            Walk(t => Mathf.Sin(t * 0.8f) * 0.25f);
            yield return Wait(1.2f);
            yield return Record("lobby");
            yield return Wait(0.75f);
            other.Ready = true; AudioManager.Play("click");
            yield return Wait(0.75f);
            game.UI.Show<HudUI>();
            game.Weapons.ResetAll(1);
            Set(m, "Phase", MatchPhase.Countdown);
            for (float c = 1.98f; c > 0.02f; c -= Time.deltaTime) { Set(m, "CountdownLeft", c); yield return null; }

            // 5. shotgun, then a sniper headshot (6 s)
            sounds.WriteLine($"scene fight {frame}");
            Set(m, "Phase", MatchPhase.Playing);
            Set(m, "TimeLeft", 300f);
            Raise(new GameEvent { Type = GameEventType.MatchStart });
            game.Weapons.ResetAll(1);
            Walk(t => Mathf.Sin(t * 1.1f) * 0.7f);
            dummyZ = 2.7f;
            yield return Wait(0.6f);
            yield return Shoot(); yield return Wait(1.05f);
            yield return Shoot(); yield return Wait(0.75f);
            game.Weapons.Select(3);
            aimHeight = 1.66f;
            yield return Wait(0.6f);
            game.Weapons.ToggleScope();
            Walk(t => Mathf.Lerp(dummyFrom, 0.15f, Mathf.SmoothStep(0, 1, t / 1.0f)));
            yield return Wait(1.05f);
            finishing = true;
            yield return Shoot();
            yield return Wait(0.45f);
            game.Weapons.SetScope(false);
            showPeople = true;
            yield return Wait(1.6f);
            rolling = false;
            finishing = false;

            // 6. being hit (4.5 s)
            yield return Wait(3f);
            aimHeight = 1.22f; dummyZ = 3.1f;
            me.Kills = 5; other.Kills = 5; me.Health = 100; other.Health = 100; other.Alive = true;
            Set(m, "TimeLeft", 141f);
            game.Weapons.ResetAll(2);
            Walk(t => Mathf.Sin(t * 1.2f) * 0.8f);
            yield return Wait(1f);
            yield return Record("hurt");
            game.Weapons.TriggerDown(); yield return Wait(0.35f); game.Weapons.TriggerUp();
            yield return Wait(0.15f);
            Hurt(20, false); yield return Wait(0.95f);
            Hurt(55, true); yield return Wait(1.0f);
            me.Health = 0;
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 1, Victim = 0, Damage = 25, Weapon = 1 });
            other.Kills++;
            me.Alive = false; me.RespawnIn = 4.9f;
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 1, Victim = 0, Weapon = 1 });
            for (float t = 0; t < 2.3f; t += Time.deltaTime) { me.RespawnIn = 4.9f - t; yield return null; }
            rolling = false;

            // 7. results (3 s)
            me.Alive = true; me.Health = 100;
            me.Kills = 10; me.Deaths = 7; me.Shots = 118; me.Hits = 57; me.Headshots = 6;
            other.Kills = 7; other.Deaths = 10; other.Shots = 131; other.Hits = 49; other.Headshots = 3;
            Set(m, "Phase", MatchPhase.Results);
            Set(m, "WinnerId", 0ul);
            Set(m, "EndReason", "You reached 10 first.");
            yield return Wait(0.5f);
            yield return Record("results");
            game.UI.Show<ResultsUI>();
            AudioManager.Play("win");
            yield return Wait(3f);
            rolling = false;
            sounds.WriteLine($"end {frame}");
            sounds.Close();
            SoundSettings.StartWeapon = keepWeapon;
            SoundSettings.PlayerName = keepName;
            Debug.Log($"[Trailer] {frame} frames");
            Application.Quit();
        }

        bool finishing;
        float dummyFrom;

        void Walk(Func<float, float> path) { dummyFrom = dummyX; walk = path; walkStart = Time.time; }

        IEnumerator Shoot() { game.Weapons.TriggerDown(); yield return null; yield return null; game.Weapons.TriggerUp(); }

        /// <summary>What the host phone would answer.</summary>
        void OnHit(HitZone zone, int pellets)
        {
            var w = game.Weapons.Current;
            int damage = Mathf.RoundToInt(pellets * w.damage * (zone == HitZone.Head ? w.headshotMultiplier : 1f));
            bool head = zone == HitZone.Head;
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 0, Victim = 1, Damage = damage, Headshot = head, Weapon = (byte)game.Weapons.CurrentIndex });
            if (!finishing) return;
            finishing = false;
            me.Kills++;
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 0, Victim = 1, Headshot = head, Weapon = (byte)game.Weapons.CurrentIndex });
        }

        void Hurt(int damage, bool head)
        {
            me.Health -= damage;
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 1, Victim = 0, Damage = damage, Headshot = head, Weapon = 2 });
        }

        void Update()
        {
            if (game == null || stage == null) return;
            float dt = Time.deltaTime, t = Time.time;
            if (m.Phase == MatchPhase.Playing && !m.Practice) Set(m, "TimeLeft", m.TimeLeft - dt);
            float x = walk(t - walkStart), v = (x - dummyX) / Mathf.Max(1e-4f, dt);
            x = Mathf.MoveTowards(dummyX, x, 2.2f * dt); // no teleporting between scenes
            if (!rolling) x = walk(t - walkStart);
            dummyX = x;
            pace = Mathf.Lerp(pace, Mathf.Clamp01(Mathf.Abs(v) / 0.7f), 1f - Mathf.Exp(-8f * dt));
            phase += dt * (3f + 5.5f * pace);

            // A hand following the target: a soft spring with a little sway.
            var eye = new Vector3(0.04f * Mathf.Sin(t * 0.9f), 1.48f + 0.012f * Mathf.Sin(t * 1.7f), -0.35f);
            float wantYaw = look ?? Mathf.Atan2(dummyX - eye.x, dummyZ - eye.z) * Mathf.Rad2Deg;
            float wantPitch = look.HasValue ? 2f : -Mathf.Atan2(aimHeight - eye.y, dummyZ - eye.z) * Mathf.Rad2Deg;
            yaw = Mathf.SmoothDamp(yaw, wantYaw, ref yawSpeed, look.HasValue ? 0.3f : 0.16f, 400f, dt);
            pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchSpeed, 0.16f, 400f, dt);
            float sway = game.Weapons.Scoped ? 0.25f : 1f;
            var rot = Quaternion.Euler(pitch + sway * (Mathf.PerlinNoise(t * 1.3f, 0.2f) - 0.5f) * 1.4f, yaw + sway * (Mathf.PerlinNoise(0.7f, t * 1.1f) - 0.5f) * 1.8f,
                                       (Mathf.PerlinNoise(t * 0.6f, 5f) - 0.5f) * 1.6f);

            // A phone camera gives 30 pictures a second.
            if (t - lastPicture < 0.033f) return;
            lastPicture = t;
            CameraFeed.TestPictureTime = t;
            Vector3 r = rot * Vector3.right, u = rot * Vector3.up, f = rot * Vector3.forward;
            stage.SetVector("_CamPos", eye);
            stage.SetVector("_CamRight", r);
            stage.SetVector("_CamUp", u);
            stage.SetVector("_CamFwd", new Vector4(f.x, f.y, f.z, Focal));
            stage.SetVector("_Dummy", new Vector4(dummyX, dummyZ, phase, pace));
            stage.SetFloat("_Seed", t % 7f);
            Graphics.Blit(null, picture, stage);

            // The box the game would find around the dummy in this picture.
            Vector2 lo = Vector2.one * 9f, hi = Vector2.one * -9f;
            foreach (float px in new[] { -0.31f, 0.31f })
                foreach (float py in new[] { 0.0f, 1.83f })
                {
                    var d = new Vector3(dummyX + px, py, dummyZ) - eye;
                    float z = Mathf.Max(0.1f, Vector3.Dot(d, f));
                    var s = new Vector2(0.5f + Vector3.Dot(d, r) / z * Focal * 9f / 16f, 0.5f + Vector3.Dot(d, u) / z * Focal);
                    lo = Vector2.Min(lo, s); hi = Vector2.Max(hi, s);
                }
            people[0] = new PersonBox { Rect = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y), Score = 0.9f };
            bool inView = hi.x > 0.04f && lo.x < 0.96f && showPeople;
            game.Detector.Pretend = inView ? people : Array.Empty<PersonBox>();
        }
    }
}
#endif
