using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>
    /// In-match screen: the 3D gun over the camera picture, a crosshair that changes with the weapon, health,
    /// ammo ring around the trigger, weapon strip, score and timer. Tap anywhere on the picture to fire too.
    /// </summary>
    public class HudUI : UIScreen
    {
        // aiming
        RectTransform crosshair;
        RectTransform[] crossBars;
        readonly List<Image> crossImages = new List<Image>();
        Image crossDot, crossRing;
        HitResolver aimCheck;
        RectTransform hitMarker;
        Image[] hitBars;
        float hitMarkerAlpha;
        Text damageText;
        float damageTextAlpha;
        Text aimHint;
        RectTransform scope;

        // state
        Image damageFlash, outShade;
        float damageAlpha;
        Image hitFlash;
        float hitFlashAlpha;
        readonly GlassCrack[] cracks = new GlassCrack[5];
        GameObject tryHit;
        float nextTryHit = -1f;
        int tryHits;
        RectTransform healthFill, healthGhost;
        Image healthFillImage;
        float ghost = 1f;
        Text healthText;
        Text leftScore, rightScore, leftName, rightName, timerText, targetText;
        Text centerText, centerSub;
        float centerUntil, centerPunch;
        string lastCenter = "";
        string outBy = "";
        int lastCountdown = -1;

        class FeedRow { public RectTransform Root; public Text Shooter, Victim; public RawImage Gun; public Image Head; public float Time = -100f; }
        readonly List<FeedRow> feed = new List<FeedRow>();

        // controls
        Image ammoRing;
        Text ammoText, magText;
        Button scopeButton;
        class Slot { public Image Plate; public RawImage Icon; public Text Ammo; }
        readonly List<Slot> slots = new List<Slot>();
        GameObject pausePanel;

        public override bool UsesCamera => true;

        public override void Build()
        {
            UIFactory.GunPicture(Root);

            // Darken the bottom a little so the controls read on a bright camera picture.
            var ground = UIFactory.Image(Root, "Ground", new Color(0.03f, 0.036f, 0.042f, 0.55f));
            ground.sprite = Art.FadeUp;
            UIFactory.Stretch(ground.rectTransform);
            ground.rectTransform.anchorMax = new Vector2(1, 0.26f);

            // Tap anywhere on the camera picture to fire.
            var fireArea = UIFactory.Image(Root, "FireArea", Color.clear, true);
            UIFactory.Stretch(fireArea.rectTransform);
            Trigger(fireArea);

            BuildScope();

            damageFlash = UIFactory.Image(Root, "DamageFlash", Color.clear);
            damageFlash.sprite = Art.Vignette;
            UIFactory.Stretch(damageFlash.rectTransform);
            var glass = UIFactory.Stretch(UIFactory.Rect("Glass", Root));
            glass.gameObject.AddComponent<Canvas>();
            for (int i = 0; i < cracks.Length; i++) cracks[i] = GlassCrack.Create(glass);
            hitFlash = UIFactory.Image(Root, "HitFlash", Color.clear);
            UIFactory.Stretch(hitFlash.rectTransform);
            outShade = UIFactory.Image(Root, "OutShade", Color.clear);
            UIFactory.Stretch(outShade.rectTransform);

            BuildCrosshair();
            BuildHealth();
            BuildScore();
            BuildFeed();
            BuildControls();

            centerText = UIFactory.Readable(UIFactory.Title(Root, "", 150, TextAnchor.MiddleCenter));
            Middle(centerText.rectTransform, new Vector2(0, 215), new Vector2(1800, 200));
            centerSub = UIFactory.Readable(UIFactory.Text(Root, "", 40));
            Middle(centerSub.rectTransform, new Vector2(0, 100), new Vector2(1700, 70));

            BuildPause();

            Game.Weapons.Fired += OnFired;
            Game.Weapons.LocalHit += OnLocalHit;
            Game.Weapons.StateChanged += RefreshWeapons;
            Game.Match.EventReceived += OnGameEvent;
        }

        // ------------------------------------------------------------------ building

        static void Middle(RectTransform rt, Vector2 pos, Vector2 size) => UIFactory.Place(rt, new Vector2(0.5f, 0.5f), pos, size);

        static void Trigger(Image img)
        {
            var area = img.gameObject.AddComponent<PointerArea>();
            area.Down += () => Game.Weapons.TriggerDown();
            area.Up += () => Game.Weapons.TriggerUp();
        }

        void BuildScope()
        {
            scope = UIFactory.Rect("Scope", Root);
            UIFactory.Stretch(scope);

            // The lens is a square as tall as the screen; four black panels cover the rest (with spare for recoil).
            var lens = UIFactory.Rect("Lens", scope);
            Middle(lens, Vector2.zero, new Vector2(1080, 1080));
            var mask = lens.gameObject.AddComponent<RawImage>();
            mask.texture = LensTexture();
            mask.raycastTarget = false;
            void Black(float x, float y, float w, float h) => Middle(UIFactory.Image(lens, "Black", Color.black).rectTransform, new Vector2(x, y), new Vector2(w, h));
            Black(-1539, 0, 2000, 2400);
            Black(1539, 0, 2000, 2400);
            Black(0, 839, 1080, 600);
            Black(0, -839, 1080, 600);

            var ink = new Color(0.02f, 0.02f, 0.02f, 0.92f);
            void Line(float x, float y, float w, float h, Color c) => Middle(UIFactory.Image(lens, "Reticle", c).rectTransform, new Vector2(x, y), new Vector2(w, h));
            Line(-275, 0, 470, 2.5f, ink); Line(275, 0, 470, 2.5f, ink);
            Line(0, -275, 2.5f, 470, ink); Line(0, 275, 2.5f, 470, ink);
            Line(-400, 0, 220, 9, ink); Line(400, 0, 220, 9, ink); Line(0, -400, 9, 220, ink);
            for (int i = 1; i <= 4; i++)
            {
                Line(i * 58, 0, 2.5f, 16, ink); Line(-i * 58, 0, 2.5f, 16, ink);
                Line(0, -i * 58, 22, 2.5f, ink);
            }
            var dot = UIFactory.Icon(lens, Art.Circle, 9, UIFactory.Danger);
            dot.name = "Dot";
            scope.gameObject.SetActive(false);
        }

        static Texture2D LensTexture()
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n, n) * 0.5f) / (n * 0.5f);
                float rim = Mathf.Clamp01((d - 0.94f) * n * 0.25f);
                float shade = Mathf.SmoothStep(0f, 0.75f, Mathf.InverseLerp(0.70f, 0.95f, d));
                px[y * n + x] = new Color32(0, 0, 0, (byte)(Mathf.Max(rim, shade) * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void BuildCrosshair()
        {
            crosshair = UIFactory.Rect("Crosshair", Root);
            crosshair.gameObject.AddComponent<Canvas>(); // moves every frame: kept apart so the rest is not redrawn with it
            Middle(crosshair, Vector2.zero, new Vector2(10, 10));

            crossRing = UIFactory.Icon(crosshair, Art.ThinRing, 200, Color.white);
            crossDot = UIFactory.Icon(crosshair, Art.Circle, 8, Color.white);
            crossBars = new RectTransform[4];
            crossImages.Add(crossRing);
            crossImages.Add(crossDot);
            for (int i = 0; i < 4; i++)
            {
                var bar = UIFactory.Image(crosshair, "Bar", Color.white);
                Middle(bar.rectTransform, Vector2.zero, i < 2 ? new Vector2(4, 24) : new Vector2(24, 4));
                crossBars[i] = bar.rectTransform;
                crossImages.Add(bar);
            }
            foreach (var img in crossImages) UIFactory.Readable(img);

            hitMarker = UIFactory.Rect("HitMarker", crosshair);
            Middle(hitMarker, Vector2.zero, new Vector2(10, 10));
            hitBars = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var bar = UIFactory.Readable(UIFactory.Image(hitMarker, "X", Color.white));
                float ang = 45f + 90f * i;
                Middle(bar.rectTransform, Quaternion.Euler(0, 0, ang) * Vector3.up * 30f, new Vector2(6, 28));
                bar.rectTransform.localEulerAngles = new Vector3(0, 0, ang);
                hitBars[i] = bar;
            }

            damageText = UIFactory.Readable(UIFactory.Title(crosshair, "", 60, TextAnchor.MiddleLeft));
            UIFactory.Place(damageText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(60, 56), new Vector2(500, 70));
            damageText.rectTransform.pivot = new Vector2(0, 0.5f);
            aimHint = UIFactory.Readable(UIFactory.Title(crosshair, "", 40, TextAnchor.MiddleCenter, UIFactory.Accent));
            Middle(aimHint.rectTransform, new Vector2(0, -140), new Vector2(500, 60));
        }

        void BuildHealth()
        {
            var plate = UIFactory.Plate(Page, "Health", UIFactory.Glass);
            UIFactory.Place(plate.rectTransform, new Vector2(0, 1), new Vector2(48, -36), new Vector2(520, 104));
            var rt = plate.rectTransform;
            var icon = UIFactory.Icon(rt, Art.Heart, 40, UIFactory.TextColor);
            UIFactory.Place(icon.rectTransform, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(40, 40));
            healthText = UIFactory.Title(rt, "100", 60, TextAnchor.MiddleLeft);
            UIFactory.Place(healthText.rectTransform, new Vector2(0, 0.5f), new Vector2(84, 2), new Vector2(120, 80));

            var track = UIFactory.Image(rt, "Track", new Color(1, 1, 1, 0.16f));
            UIFactory.Place(track.rectTransform, new Vector2(1, 0.5f), new Vector2(-34, 0), new Vector2(286, 22));
            var g = UIFactory.Image(track.transform, "Ghost", UIFactory.Danger);
            healthGhost = UIFactory.Stretch(g.rectTransform);
            healthFillImage = UIFactory.Image(track.transform, "Fill", UIFactory.TextColor);
            healthFill = UIFactory.Stretch(healthFillImage.rectTransform);
            for (int i = 1; i < 4; i++)
            {
                var cut = UIFactory.Image(track.transform, "Cut", UIFactory.Ink);
                cut.rectTransform.anchorMin = new Vector2(i * 0.25f, 0);
                cut.rectTransform.anchorMax = new Vector2(i * 0.25f, 1);
                cut.rectTransform.sizeDelta = new Vector2(4, 0);
            }
        }

        void BuildScore()
        {
            var plate = UIFactory.Plate(Page, "Score", UIFactory.Glass);
            UIFactory.Place(plate.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(660, 104));
            var rt = plate.rectTransform;
            timerText = UIFactory.Title(rt, "", 58, TextAnchor.MiddleCenter);
            Middle(timerText.rectTransform, new Vector2(0, 12), new Vector2(220, 70));
            targetText = UIFactory.Text(rt, "", 26, TextAnchor.MiddleCenter, UIFactory.Dim);
            Middle(targetText.rectTransform, new Vector2(0, -34), new Vector2(240, 30));

            Text Score(float x, Color c)
            {
                var t = UIFactory.Title(rt, "", 58, TextAnchor.MiddleCenter, c);
                Middle(t.rectTransform, new Vector2(x, 12), new Vector2(190, 70));
                return t;
            }
            Text Name(float x)
            {
                var t = UIFactory.Text(rt, "", 26, TextAnchor.MiddleCenter, UIFactory.Dim);
                Middle(t.rectTransform, new Vector2(x, -34), new Vector2(200, 30));
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                return t;
            }
            leftScore = Score(-215, UIFactory.Accent);
            rightScore = Score(215, UIFactory.TextColor);
            leftName = Name(-215);
            rightName = Name(215);
        }

        void BuildFeed()
        {
            var pause = UIFactory.RoundButton(Page, Art.Pause, 52, () => { tryHit.SetActive(Game.Match.Practice); pausePanel.SetActive(true); });
            UIFactory.Place((RectTransform)pause.transform, new Vector2(1, 1), new Vector2(-48, -36), new Vector2(104, 104));

            for (int i = 0; i < 4; i++)
            {
                var plate = UIFactory.Plate(Page, "Feed", UIFactory.Glass, small: true);
                var row = new FeedRow { Root = plate.rectTransform };
                UIFactory.Place(row.Root, new Vector2(1, 1), new Vector2(-48, -160 - i * 62), new Vector2(400, 54));
                row.Shooter = UIFactory.Text(row.Root, "", 27, TextAnchor.MiddleLeft);
                row.Victim = UIFactory.Text(row.Root, "", 27, TextAnchor.MiddleLeft);
                row.Shooter.horizontalOverflow = row.Victim.horizontalOverflow = HorizontalWrapMode.Overflow;
                row.Gun = UIFactory.GunIcon(row.Root, 0, UIFactory.TextColor);
                row.Head = UIFactory.Icon(row.Root, Art.Scope, 34, UIFactory.Danger);
                feed.Add(row);
                plate.gameObject.SetActive(false);
            }
        }

        void BuildControls()
        {
            // Weapons, under the left thumb.
            for (int i = 0; i < Game.Library.Count; i++)
            {
                int idx = i;
                var s = new Slot { Plate = UIFactory.Plate(Page, "Weapon", Color.white, true) };
                UIFactory.Place(s.Plate.rectTransform, Vector2.zero, new Vector2(48 + i * 216, 44), new Vector2(204, 124));
                UIFactory.Clickable(s.Plate, () => Game.Weapons.Select(idx), sound: false);
                s.Icon = UIFactory.GunIcon(s.Plate.transform, i, Color.white);
                UIFactory.Place(s.Icon.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(172, 59));
                s.Ammo = UIFactory.Title(s.Plate.transform, "", 32, TextAnchor.MiddleCenter);
                UIFactory.Place(s.Ammo.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(160, 42));
                slots.Add(s);
            }

            // Trigger, under the right thumb. The ring around it is the magazine.
            var fire = UIFactory.Image(Page, "FireButton", new Color(0.055f, 0.067f, 0.078f, 0.55f), true);
            fire.sprite = Art.Circle;
            UIFactory.Place(fire.rectTransform, new Vector2(1, 0), new Vector2(-64, 64), new Vector2(264, 264));
            fire.gameObject.AddComponent<PressFx>();
            Trigger(fire);
            var under = UIFactory.Image(fire.transform, "RingBack", new Color(1, 1, 1, 0.18f));
            under.sprite = Art.Ring;
            UIFactory.Stretch(under.rectTransform);
            ammoRing = UIFactory.Image(fire.transform, "Ring", UIFactory.Accent);
            ammoRing.sprite = Art.Ring;
            ammoRing.type = Image.Type.Filled;
            ammoRing.fillMethod = Image.FillMethod.Radial360;
            ammoRing.fillOrigin = (int)Image.Origin360.Top;
            UIFactory.Stretch(ammoRing.rectTransform);
            UIFactory.Icon(fire.transform, Art.Bullet, 150, UIFactory.TextColor);

            var reload = UIFactory.RoundButton(Page, Art.Reload, 84, () => Game.Weapons.Reload());
            UIFactory.Place((RectTransform)reload.transform, new Vector2(1, 0), new Vector2(-352, 52), new Vector2(136, 136));
            scopeButton = UIFactory.RoundButton(Page, Art.Scope, 92, () => Game.Weapons.ToggleScope());
            UIFactory.Place((RectTransform)scopeButton.transform, new Vector2(1, 0), new Vector2(-340, 214), new Vector2(136, 136));

            ammoText = UIFactory.Readable(UIFactory.Title(Page, "", 100, TextAnchor.LowerRight));
            UIFactory.Place(ammoText.rectTransform, new Vector2(1, 0), new Vector2(-160, 338), new Vector2(260, 120));
            magText = UIFactory.Readable(UIFactory.Title(Page, "", 46, TextAnchor.LowerLeft, UIFactory.Dim));
            UIFactory.Place(magText.rectTransform, new Vector2(1, 0), new Vector2(-48, 350), new Vector2(100, 90));
        }

        void BuildPause()
        {
            pausePanel = UIFactory.Panel(Root, "Pause", new Color(0.03f, 0.036f, 0.042f, 0.86f)).gameObject;
            var col = UIFactory.Rect("Col", pausePanel.transform);
            Middle(col, Vector2.zero, new Vector2(620, 760));
            UIFactory.VList(col, 22);
            UIFactory.Size(UIFactory.Title(col, "Menu", 84, TextAnchor.MiddleCenter), 120);
            UIFactory.Size(UIFactory.Text(col, "The match keeps running.", 32, TextAnchor.UpperCenter, UIFactory.Dim), 60);
            UIFactory.Size(UIFactory.Button(col, "Resume", () => pausePanel.SetActive(false), UIFactory.Look.Primary, 48), 118);
            // Nobody shoots back in practice, so this is the way to see what being hit looks like.
            var hit = UIFactory.Button(col, "Show being hit", () => { pausePanel.SetActive(false); tryHits = 3; nextTryHit = Time.time + 0.5f; }, UIFactory.Look.Normal, 44);
            UIFactory.Size(hit, 104);
            tryHit = hit.gameObject;
            UIFactory.Size(UIFactory.Button(col, "Settings", () => { pausePanel.SetActive(false); UI.Show<SettingsUI>(); }, UIFactory.Look.Normal, 44), 104);
            UIFactory.Size(UIFactory.Button(col, "Leave match", () => { pausePanel.SetActive(false); UI.EndSession(); }, UIFactory.Look.Quiet, 44), 104);
            pausePanel.SetActive(false);
        }

        // ------------------------------------------------------------------ show / hide

        public override void OnShow()
        {
            pausePanel.SetActive(false);
            lastCountdown = -1;
            ghost = 1f;
            Heal();
            Game.Guns.InHand();
            RefreshWeapons();
        }

        public override void OnHide()
        {
            Game.Weapons.TriggerUp();
            Game.Weapons.SetScope(false);
            AudioManager.Heartbeat(false);
            Heal();
        }

        // ------------------------------------------------------------------ being hit

        /// <summary>Broken glass, a colour jolt, a red rush and a knock to the gun; all stronger for a harder hit.</summary>
        void TakeHit(int damage, bool head)
        {
            float power = Mathf.Clamp01(damage / 70f) * 0.75f + (head ? 0.45f : 0.25f); // about 0.35 .. 1.2
            damageAlpha = Mathf.Min(0.95f, damageAlpha + 0.45f + damage / 150f);
            hitFlashAlpha = Mathf.Min(0.42f, 0.16f + power * 0.22f);
            Crack(300f + 420f * power, 1.2f + power * 1.6f);
            Game.Feed.Jolt(0.45f + power * 0.5f);
            Game.Feed.Shake(8f + 26f * power);
            Game.Guns.Flinch(0.35f + power * 0.7f);
            AudioManager.Play("damage", 1f, 0.05f);
            AudioManager.Play("glass", 0.35f + power * 0.45f, 0.08f);
            Haptics.Vibrate(head ? 180 : 60 + (int)(power * 70));
        }

        /// <summary>Breaks the glass away from the middle, so you can still see who you are aiming at.</summary>
        void Crack(float size, float seconds)
        {
            var c = cracks[0];
            foreach (var x in cracks)
            {
                if (!x.Showing) { c = x; break; }
                if (x.Age > c.Age) c = x; // all in use: replace the oldest
            }
            var half = Root.rect.size * 0.5f;
            float side = Random.value < 0.5f ? -1f : 1f;
            c.Break(new Vector2(side * Random.Range(0.42f, 0.86f) * half.x, Random.Range(-0.55f, 0.72f) * half.y), size, seconds);
        }

        void Heal()
        {
            foreach (var c in cracks) if (c != null) c.Clear();
            damageAlpha = hitFlashAlpha = 0f;
            nextTryHit = -1f;
            Game.Feed.Drain = 0f;
        }

        void UpdateHurt(bool hurt, bool alive, float dt)
        {
            Game.Feed.Drain = !alive ? 1f : hurt ? 0.6f : 0f;
            foreach (var c in cracks) c.Tick(dt, hurt || !alive);
            hitFlashAlpha = Mathf.MoveTowards(hitFlashAlpha, 0f, dt * 3.5f);
            hitFlash.color = new Color(1f, 0.90f, 0.86f, hitFlashAlpha);
            if (tryHits > 0 && nextTryHit > 0f && Time.time >= nextTryHit)
            {
                TakeHit(tryHits == 1 ? 90 : 25 * (4 - tryHits), tryHits == 1);
                nextTryHit = --tryHits > 0 ? Time.time + 0.9f : -1f;
            }
        }

        // ------------------------------------------------------------------ events

        float crossKick;

        void OnFired(WeaponData w) => crossKick = Mathf.Min(40f, crossKick + 14f + w.shake);

        void OnLocalHit(HitZone zone, int pellets)
        {
            hitMarkerAlpha = 1f;
            var col = zone == HitZone.Head ? UIFactory.Danger : Color.white;
            foreach (var b in hitBars) b.color = col;
            if (SoundSettings.HitMarkerSound) AudioManager.Play(zone == HitZone.Head ? "headshot" : "hit", 0.9f);
        }

        void OnGameEvent(GameEvent e)
        {
            var m = Game.Match;
            ulong me = m.LocalId;
            switch (e.Type)
            {
                case GameEventType.Hit:
                    if (e.Shooter == me)
                    {
                        damageText.text = e.Headshot ? $"{e.Damage} <size=40>headshot</size>" : e.Damage.ToString();
                        damageText.color = e.Headshot ? UIFactory.Danger : Color.white;
                        damageTextAlpha = 1f;
                    }
                    else if (e.Victim == me)
                    {
                        TakeHit(e.Damage, e.Headshot);
                    }
                    break;

                case GameEventType.Kill:
                {
                    var shooter = m.Find(e.Shooter);
                    var victim = m.Find(e.Victim);
                    AddFeed(shooter?.Name ?? "?", victim?.Name ?? "?", e.Weapon, e.Headshot, e.Shooter == me);
                    if (e.Shooter == me)
                    {
                        Center(e.Headshot ? "Headshot" : "Hit out", $"You took out {victim?.Name}", 1.6f, UIFactory.Accent);
                        Game.Hits.Finish(e.Headshot);
                        AudioManager.Play("kill");
                        Haptics.Vibrate(120);
                    }
                    else if (e.Victim == me)
                    {
                        outBy = shooter?.Name ?? "";
                        AudioManager.Play("death");
                        Haptics.Vibrate(350);
                        damageAlpha = 1f;
                        Crack(900f, 2.5f);
                        Crack(700f, 2.5f);
                    }
                    break;
                }

                case GameEventType.Respawn:
                    if (e.Victim == me)
                    {
                        ghost = 1f;
                        Heal();
                        AudioManager.Play("beep");
                        Center("Back in", "", 1f, Color.white);
                    }
                    break;

                case GameEventType.MatchStart:
                    foreach (var f in feed) f.Time = -100f;
                    Heal();
                    Game.Hits.Clear();
                    AudioManager.Play("go");
                    Center(m.Practice ? "Practice" : "Go", m.Practice ? "Point at someone who agreed to help" : "", 1.4f, UIFactory.Accent);
                    break;

                case GameEventType.PlayerLeft:
                    UI.Toast($"{e.Text} left.");
                    break;
            }
        }

        void AddFeed(string shooter, string victim, int weapon, bool head, bool mine)
        {
            // Newest on top: move the last row to the front and refill it.
            var row = feed[feed.Count - 1];
            feed.RemoveAt(feed.Count - 1);
            feed.Insert(0, row);
            row.Time = Time.time;
            row.Shooter.text = shooter;
            row.Shooter.color = mine ? UIFactory.Accent : UIFactory.TextColor;
            row.Victim.text = victim;
            row.Victim.color = mine ? UIFactory.TextColor : UIFactory.Accent;
            row.Gun.texture = Game.Guns.Icon(weapon);
            row.Head.enabled = head;

            float x = 22f;
            void Put(RectTransform rt, float w, float h) { UIFactory.Place(rt, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(w, h)); x += w + 16f; }
            Put(row.Shooter.rectTransform, row.Shooter.preferredWidth, 40);
            Put(row.Gun.rectTransform, 105, 36);
            if (head) Put(row.Head.rectTransform, 34, 34);
            Put(row.Victim.rectTransform, row.Victim.preferredWidth, 40);
            row.Root.sizeDelta = new Vector2(x + 6f, 54);
        }

        void Center(string text, string sub, float seconds, Color color)
        {
            centerText.text = text;
            centerSub.text = sub;
            centerText.color = color;
            centerUntil = Time.time + seconds;
        }

        void RefreshWeapons()
        {
            if (slots.Count == 0) return;
            var wc = Game.Weapons;
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i == wc.CurrentIndex;
                slots[i].Plate.color = on ? UIFactory.Accent : UIFactory.Glass;
                slots[i].Icon.color = on ? UIFactory.Ink : UIFactory.TextColor;
                int a = wc.AmmoOf(i);
                slots[i].Ammo.text = Numbers.Text(a);
                slots[i].Ammo.color = on ? UIFactory.Ink : a == 0 ? UIFactory.Danger : UIFactory.Dim;
            }
            var w = wc.Current;
            scopeButton.gameObject.SetActive(w.canScope);
            ((Image)scopeButton.targetGraphic).color = wc.Scoped ? UIFactory.Accent : UIFactory.Glass;
            scopeButton.transform.GetChild(0).GetComponent<Image>().color = wc.Scoped ? UIFactory.Ink : UIFactory.TextColor;

            // Each weapon aims differently: ring for the shotgun, dot for the unscoped sniper, bars for the rest.
            bool ring = w.pellets > 1;
            crossRing.enabled = ring || w.canScope;
            crossDot.enabled = true;
            for (int i = 0; i < 4; i++)
                crossBars[i].gameObject.SetActive(!ring && !w.canScope && !(w.automatic && i == 0));
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            var m = Game.Match;
            var wc = Game.Weapons;
            var me = m.Local;
            float dt = Time.deltaTime;
            bool alive = me == null || me.Alive;

            UpdateAim(wc, alive, dt);
            UpdateHealth(m, me, dt);
            UpdateScore(m, me);
            UpdateCenter(m, me, alive, dt);
            UpdateAmmo(wc, alive);

            for (int i = 0; i < feed.Count; i++)
            {
                var f = feed[i];
                bool on = Time.time - f.Time < 6f;
                if (f.Root.gameObject.activeSelf != on) f.Root.gameObject.SetActive(on);
                if (on) f.Root.anchoredPosition = new Vector2(-48 + Mathf.Max(0, 0.15f - (Time.time - f.Time)) * 1600f, -160 - i * 62);
            }
        }

        void UpdateAim(WeaponController wc, bool alive, float dt)
        {
            float scale = UI.Canvas.scaleFactor;
            var aimPx = wc.Crosshair;
            Game.Overlay.Crosshair = aimPx;
            var offset = (aimPx - new Vector2(Screen.width, Screen.height) * 0.5f) / scale;
            crosshair.anchoredPosition = offset;
            scope.anchoredPosition = offset;
            if (scope.gameObject.activeSelf != wc.Scoped) scope.gameObject.SetActive(wc.Scoped);

            crossKick = Mathf.MoveTowards(crossKick, 0, dt * 160f);
            float spread = wc.SpreadPixels / scale;
            float gap = Mathf.Max(12f, spread) + crossKick * 0.6f + 12f;
            crossBars[0].anchoredPosition = new Vector2(0, gap);
            crossBars[1].anchoredPosition = new Vector2(0, -gap);
            crossBars[2].anchoredPosition = new Vector2(gap, 0);
            crossBars[3].anchoredPosition = new Vector2(-gap, 0);
            crossRing.rectTransform.sizeDelta = Vector2.one * (spread * 2f + crossKick);

            aimCheck ??= new HitResolver(Game.Feed, Game.Detector);
            var zone = aimCheck.Test(aimPx);
            var col = zone != HitZone.None ? UIFactory.Danger : Color.white;
            foreach (var b in crossImages) b.color = col;
            crossDot.rectTransform.sizeDelta = Vector2.one * (zone == HitZone.Head ? 14f : 8f);

            // The scope has its own reticle; hit marker and numbers still show on top of it.
            bool bars = alive && !wc.Scoped;
            foreach (var b in crossImages) b.canvasRenderer.SetAlpha(bars ? 1f : 0f);
            crosshair.gameObject.SetActive(alive);

            hitMarkerAlpha = Mathf.MoveTowards(hitMarkerAlpha, 0, dt * 4.5f);
            foreach (var b in hitBars) { var c = b.color; c.a = hitMarkerAlpha; b.color = c; }
            hitMarker.localScale = Vector3.one * (0.85f + hitMarkerAlpha * 0.45f);
            damageTextAlpha = Mathf.MoveTowards(damageTextAlpha, 0, dt * 1.4f);
            var dc = damageText.color; dc.a = Mathf.Clamp01(damageTextAlpha * 2f); damageText.color = dc;
            damageText.rectTransform.anchoredPosition = new Vector2(60, 56 + (1f - damageTextAlpha) * 40f);

            int low = Mathf.Max(1, wc.Current.magazine / 4);
            aimHint.text = wc.Reloading ? "Reloading" : wc.Ammo <= low && wc.Current.magazine > 5 ? "Reload" : "";
        }

        void UpdateHealth(MatchManager m, PlayerState me, float dt)
        {
            int hp = me?.Health ?? Rules.MaxHealth;
            float k = hp / (float)Rules.MaxHealth;
            ghost = ghost < k ? k : Mathf.MoveTowards(ghost, k, dt * 0.45f); // what you just lost drains away in red
            healthFill.anchorMax = new Vector2(k, 1);
            healthGhost.anchorMax = new Vector2(ghost, 1);
            healthFillImage.color = hp > 30 ? UIFactory.TextColor : UIFactory.Danger;
            healthText.color = healthFillImage.color;
            healthText.text = Numbers.Text(hp);

            bool low = me != null && me.Alive && hp <= 30 && !m.Practice;
            AudioManager.Heartbeat(low);
            UpdateHurt(low, me == null || me.Alive, dt);
            float pulse = low ? 0.24f + 0.12f * Mathf.Sin(Time.time * 7f) : 0f;
            damageAlpha = Mathf.MoveTowards(damageAlpha, 0, dt * 1.3f);
            damageFlash.color = new Color(0.85f, 0.06f, 0.03f, Mathf.Max(damageAlpha, pulse));
        }

        int lastSecond = -1, lastBack = -1, lastMag = -1;

        void UpdateScore(MatchManager m, PlayerState me)
        {
            if (m.Practice)
            {
                leftScore.text = Numbers.Text(me?.Hits ?? 0);
                leftName.text = "Hits";
                lastSecond = -1;
                timerText.text = Numbers.Percent(Mathf.RoundToInt((me?.Accuracy ?? 0f) * 100f));
                targetText.text = "Accuracy";
                rightScore.text = Numbers.Text(me?.Headshots ?? 0);
                rightName.text = "Headshots";
                return;
            }
            var opp = m.Opponent;
            leftScore.text = Numbers.Text(me?.Kills ?? 0);
            leftName.text = "You";
            rightScore.text = Numbers.Text(opp?.Kills ?? 0);
            rightName.text = opp?.Name ?? "";
            int t = Mathf.CeilToInt(m.Phase == MatchPhase.Countdown ? Rules.MatchSeconds : m.TimeLeft);
            if (t != lastSecond) { lastSecond = t; timerText.text = $"{t / 60}:{t % 60:00}"; targetText.text = $"First to {Rules.KillTarget}"; }
            timerText.color = t <= 30 && m.Phase == MatchPhase.Playing ? UIFactory.Danger : UIFactory.TextColor;
        }

        void UpdateCenter(MatchManager m, PlayerState me, bool alive, float dt)
        {
            float shade = 0f;
            if (m.Phase == MatchPhase.Countdown)
            {
                int c = Mathf.CeilToInt(m.CountdownLeft);
                if (c != lastCountdown && c > 0) { lastCountdown = c; AudioManager.Play("beep"); }
                centerText.text = c > 0 ? Numbers.Text(c) : "";
                centerSub.text = "Get in position";
                centerText.color = UIFactory.Accent;
            }
            else if (!alive)
            {
                centerText.text = "You're out";
                centerText.color = UIFactory.Danger;
                int back = Mathf.CeilToInt(me.RespawnIn);
                if (back != lastBack || centerSub.text.Length == 0) { lastBack = back; centerSub.text = (outBy.Length > 0 ? $"Hit by {outBy}. " : "") + $"Back in {back}"; }
                shade = 0.55f;
            }
            else if (Time.time > centerUntil)
            {
                lastBack = -1;
                centerText.text = "";
                centerSub.text = !Game.Detector.Ready ? Game.Detector.Status : Game.Feed.Status;
            }
            var s = outShade.color;
            outShade.color = new Color(0.03f, 0.036f, 0.042f, Mathf.MoveTowards(s.a, shade, dt * 3f));

            if (centerText.text != lastCenter)
            {
                lastCenter = centerText.text;
                centerPunch = 1f;
            }
            centerPunch = Mathf.MoveTowards(centerPunch, 0, dt * 5f);
            // Countdown and "out" are big; kill messages sit small under the score so they never hide the target.
            bool big = m.Phase == MatchPhase.Countdown || !alive;
            centerText.fontSize = big ? 150 : 84;
            centerText.rectTransform.anchoredPosition = new Vector2(0, big ? 215 : 332);
            centerSub.rectTransform.anchoredPosition = new Vector2(0, big ? 100 : 268);
            centerSub.fontSize = big ? 40 : 34;
            centerText.rectTransform.localScale = Vector3.one * (1f + centerPunch * centerPunch * 0.35f);
        }

        void UpdateAmmo(WeaponController wc, bool alive)
        {
            int mag = wc.Current.magazine;
            ammoText.text = Numbers.Text(wc.Ammo);
            if (mag != lastMag) { lastMag = mag; magText.text = "/" + mag; }
            bool low = wc.Ammo <= Mathf.Max(1, mag / 4);
            ammoText.color = low ? UIFactory.Danger : UIFactory.TextColor;
            ammoRing.fillAmount = wc.Reloading ? wc.ReloadProgress : wc.Ammo / (float)mag;
            ammoRing.color = wc.Reloading ? UIFactory.TextColor : low ? UIFactory.Danger : UIFactory.Accent;
        }
    }
}
