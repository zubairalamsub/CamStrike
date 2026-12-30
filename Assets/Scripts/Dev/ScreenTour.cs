#if UNITY_STANDALONE
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// PC only, never in the phone build. Started with "-tour &lt;folder&gt;" it visits every screen, saves a picture
    /// of each and quits. It uses a painted scene, so no camera is opened, and it opens no network ports.
    /// </summary>
    public class ScreenTour : MonoBehaviour
    {
        string folder;
        GameRoot game;
        PersonBox[] people = Array.Empty<PersonBox>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tour");
            bool perf = Array.IndexOf(args, "-perf") >= 0;
            int a = Array.IndexOf(args, "-aim");
            if (a >= 0 && a + 1 < args.Length)
            {
                AudioListener.volume = 0f;
                new GameObject("AimTest").AddComponent<AimTest>().Photo = args[a + 1];
                return;
            }
            int d = Array.IndexOf(args, "-detect");
            if (d >= 0 && d + 1 < args.Length)
            {
                AudioListener.volume = 0f;
                new GameObject("DetectTest").AddComponent<DetectTest>().Photo = args[d + 1];
                return;
            }
            if (!perf && (i < 0 || i + 1 >= args.Length)) return;
            var t = new GameObject("ScreenTour").AddComponent<ScreenTour>();
            t.folder = perf ? null : args[i + 1];
            DontDestroyOnLoad(t.gameObject);
            CameraFeed.TestPicture = Scene();
            AudioListener.volume = 0f;
        }

        void LateUpdate()
        {
            if (game == null) return;
            game.Detector.Pretend = people.Length > 0 ? people : null;
        }

        static void Private(object o, string property, object value) => o.GetType().GetProperty(property).SetValue(o, value);

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        IEnumerator Start()
        {
            while (GameRoot.Instance == null || GameRoot.Instance.UI == null) yield return null;
            game = GameRoot.Instance;
            if (folder == null) { yield return Stress(); yield break; }
            Directory.CreateDirectory(folder);
            UnityEngine.EventSystems.EventSystem.current.enabled = false; // the mouse must not press buttons
            var ui = game.UI;
            var m = game.Match;
            int keepWeapon = SoundSettings.StartWeapon;
            SoundSettings.PlayerName = "Zara";
            SoundSettings.StartWeapon = 2;
            ui.Show<SettingsUI>();
            ui.Show<MainMenuUI>();
            yield return new WaitForSeconds(1.2f);
            yield return Shot("01-menu");
            ui.Show<SafetyUI>(); yield return new WaitForSeconds(0.4f); yield return Shot("02-safety");
            ui.Show<SettingsUI>(); yield return new WaitForSeconds(0.4f); yield return Shot("03-settings");
            ui.Show<LicenceUI>(); yield return new WaitForSeconds(0.4f); yield return Shot("03-licences");
            game.Discovery.enabled = false;
            for (int w = 0; w < 4; w++)
            {
                SoundSettings.StartWeapon = w;
                ui.Show<MainMenuUI>();
                ui.Show<LoadoutUI>();
                yield return new WaitForSeconds(1.2f);
                yield return Shot("04-loadout-" + w);
            }

            people = new[] { new PersonBox { Rect = new Rect(0.415f, 0.17f, 0.17f, 0.62f), Score = 0.9f } };
            game.Overlay.enabled = true;
            game.Weapons.ResetAll(0);
            m.StartPractice();
            ui.BeginSession();
            yield return new WaitForSeconds(2f);
            for (int w = 0; w < 4; w++)
            {
                game.Weapons.Select(w);
                yield return new WaitForSeconds(0.9f);
                yield return Shot($"05-hand-{w}");
                game.Weapons.TriggerDown();
                yield return null;
                game.Weapons.TriggerUp();
                yield return Shot($"06-fire-{w}");
                yield return new WaitForSeconds(w == 1 ? 0.28f : w == 3 ? 0.55f : 0.02f);
                yield return Shot($"07-cycle-{w}");
                yield return new WaitForSeconds(1.2f);
                game.Weapons.Reload();
                float r = game.Weapons.Current.reloadTime;
                yield return new WaitForSeconds(r * 0.30f); yield return Shot($"08-reload-a-{w}");
                yield return new WaitForSeconds(r * 0.25f); yield return Shot($"08-reload-b-{w}");
                yield return new WaitForSeconds(r * 0.60f);
            }
            // The pause panel in practice, and its button that shows what being hit looks like.
            var hud = FindFirstObjectByType<HudUI>();
            var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            ((GameObject)typeof(HudUI).GetField("pausePanel", hidden).GetValue(hud)).SetActive(true);
            yield return Shot("21-pause");
            ((GameObject)typeof(HudUI).GetField("tryHit", hidden).GetValue(hud)).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSeconds(1.5f); yield return Shot("22-try-hit");
            yield return new WaitForSeconds(3f);
            game.Weapons.ToggleScope();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("09-scope");
            game.Weapons.SetScope(false);

            // A pretend two-player match, without any network.
            Private(m, "Practice", false);
            var me = m.Players[0];
            me.Kills = 6; me.Deaths = 4; me.Shots = 74; me.Hits = 31; me.Headshots = 5; me.Ready = true;
            var other = new PlayerState { Id = 1, Name = "Imran", Kills = 4, Deaths = 6, Shots = 90, Hits = 28, Headshots = 2, Weapon = 1 };
            Private(m, "Phase", MatchPhase.Lobby);
            ui.Show<LobbyUI>();
            yield return new WaitForSeconds(0.4f); yield return Shot("10-lobby-waiting");
            m.Players.Add(other);
            yield return new WaitForSeconds(0.2f); yield return Shot("11-lobby-ready");
            ui.Show<HudUI>();
            Private(m, "Phase", MatchPhase.Countdown);
            Private(m, "CountdownLeft", 2.6f);
            yield return new WaitForSeconds(0.6f); yield return Shot("12-countdown");
            Private(m, "Phase", MatchPhase.Playing);
            Private(m, "TimeLeft", 187f);
            game.Weapons.Select(2);
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 1, Victim = 0, Weapon = 1 });
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 0, Victim = 1, Weapon = 3, Headshot = true });
            yield return new WaitForSeconds(0.8f);
            me.Health = 25;
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 0, Victim = 1, Damage = 24, Headshot = true });
            yield return new WaitForSeconds(0.1f); yield return Shot("13-match");

            // Damage effects: your shots landing, the finishing burst, then being hit.
            var c = new Vector2(Screen.width, Screen.height) * 0.5f;
            me.Health = 100;
            yield return new WaitForSeconds(2f);
            game.Hits.Strike(c, HitZone.Body, true, 1);
            yield return new WaitForSeconds(0.05f); yield return Shot("16-body-a");
            yield return new WaitForSeconds(0.08f); yield return Shot("16-body-b");
            yield return new WaitForSeconds(0.6f);
            game.Hits.Strike(c + new Vector2(0, Screen.height * 0.24f), HitZone.Head, true, 1);
            yield return new WaitForSeconds(0.07f); yield return Shot("17-head");
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 0, Victim = 1, Weapon = 2, Headshot = true });
            yield return new WaitForSeconds(0.12f); yield return Shot("18-finish");
            yield return new WaitForSeconds(2.5f);
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 1, Victim = 0, Damage = 25 });
            yield return new WaitForSeconds(0.04f); yield return Shot("19-hurt-a");
            yield return new WaitForSeconds(0.5f); yield return Shot("19-hurt-b");
            me.Health = 20;
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 1, Victim = 0, Damage = 55, Headshot = true });
            yield return new WaitForSeconds(0.04f); yield return Shot("20-hurt-bad-a");
            yield return new WaitForSeconds(1.2f); yield return Shot("20-hurt-bad-b");
            Raise(new GameEvent { Type = GameEventType.Kill, Shooter = 1, Victim = 0, Weapon = 1 });
            me.Alive = false; me.RespawnIn = 4f; me.Health = 0;
            yield return new WaitForSeconds(0.8f); yield return Shot("14-out");
            Private(m, "Phase", MatchPhase.Results);
            Private(m, "WinnerId", 0ul);
            Private(m, "EndReason", "You reached 10 first.");
            ui.Show<ResultsUI>();
            yield return new WaitForSeconds(0.5f); yield return Shot("15-results");
            SoundSettings.StartWeapon = keepWeapon;
            Application.Quit();
        }

        /// <summary>"-perf": 26 seconds of practice with real detection on the painted scene and the rifle held down.</summary>
        IEnumerator Stress()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            int keepWeapon = SoundSettings.StartWeapon;
            float from = Time.realtimeSinceStartup;
            while (!game.Detector.Ready) yield return null;
            Debug.Log($"[Perf] detector ready after {Time.realtimeSinceStartup - from:0.0} s on the menu");
            yield return new WaitForSeconds(1f);
            game.Weapons.ResetAll(2);
            game.Match.StartPractice();
            game.UI.BeginSession();
            int runs = game.Detector.Runs;
            float end = Time.time + 26f, nextHurt = Time.time + 13f;
            people = new[] { new PersonBox { Rect = new Rect(0.415f, 0.17f, 0.17f, 0.62f), Score = 0.9f } }; // every shot throws sparks
            while (Time.time < end)
            {
                game.Weapons.TriggerDown();
                if (Time.time > nextHurt) // second half: being hit all the time as well
                {
                    nextHurt = Time.time + 0.8f;
                    Raise(new GameEvent { Type = GameEventType.Hit, Shooter = 99, Victim = game.Match.LocalId, Damage = 40 });
                }
                yield return null;
            }
            Debug.Log($"[Perf] detections per second {(game.Detector.Runs - runs) / 26f:0.0}");
            Debug.Log($"[Perf] people seen {game.Detector.People.Count}, shots {game.Match.Local.Shots}, hits {game.Match.Local.Hits}");
            SoundSettings.StartWeapon = keepWeapon;
            Application.Quit();
        }

        void Raise(GameEvent e)
        {
            var field = typeof(MatchManager).GetField("EventReceived", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            ((Action<GameEvent>)field.GetValue(game.Match))?.Invoke(e);
        }

        /// <summary>A lit room with a standing figure: bright wall, dark floor, so contrast problems show up.</summary>
        static Texture2D Scene()
        {
            const int w = 960, h = 540;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                var c = v > 0.30f ? Color.Lerp(new Color(0.62f, 0.60f, 0.55f), new Color(0.80f, 0.79f, 0.75f), (v - 0.3f) * 1.3f)
                                  : Color.Lerp(new Color(0.30f, 0.24f, 0.19f), new Color(0.46f, 0.38f, 0.30f), v * 3f);
                if (u > 0.74f && u < 0.94f && v > 0.48f && v < 0.88f) c = new Color(0.93f, 0.96f, 1f);       // window
                if (u > 0.05f && u < 0.22f && v > 0.18f && v < 0.80f) c = new Color(0.33f, 0.25f, 0.20f);     // door
                float px0 = (u - 0.5f) * 16f / 9f, dHead = Mathf.Sqrt(px0 * px0 + (v - 0.725f) * (v - 0.725f));
                bool body = Mathf.Abs(px0) < Mathf.Lerp(0.075f, 0.125f, Mathf.InverseLerp(0.40f, 0.62f, v)) && v > 0.42f && v < 0.655f;
                bool legs = Mathf.Abs(Mathf.Abs(px0) - 0.045f) < 0.038f && v > 0.18f && v <= 0.43f;
                if (body) c = new Color(0.20f, 0.33f, 0.47f);
                if (legs) c = new Color(0.16f, 0.17f, 0.21f);
                if (dHead < 0.055f) c = new Color(0.62f, 0.45f, 0.35f);
                float grain = (Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.5f) * 0.05f;
                px[y * w + x] = new Color(c.r + grain, c.g + grain, c.b + grain);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
#endif
