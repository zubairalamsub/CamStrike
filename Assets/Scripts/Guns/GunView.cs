using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Draws the 3D weapons with their own camera into a transparent texture that the UI shows over the
    /// phone's camera picture. In a match it plays the gun in your hand; on menus it is a turntable.
    /// </summary>
    public class GunView : MonoBehaviour
    {
        const int Layer = 31;
        const float HandFov = 50f;
        const float ShowFov = 28f;

        enum Mode { Off, Hand, Showcase }

        WeaponController weapons;
        MatchManager match;
        Camera cam;
        Material fxMaterial;
        Material flashMaterial;
        GunRig[] rigs;
        Vector3[] slideHome;
        Texture2D[] icons;
        Mode mode = Mode.Off;
        int shown = -1;

        public RenderTexture Texture { get; private set; }

        /// <summary>White side-on silhouette of a weapon, for buttons and the kill feed.</summary>
        public Texture2D Icon(int index) => icons[Mathf.Clamp(index, 0, icons.Length - 1)];

        // ------------------------------------------------------------------ set-up

        public void Init(WeaponController controller, MatchManager matchManager, int count)
        {
            weapons = controller;
            match = matchManager;

            var stage = new GameObject("GunStage").transform;
            stage.SetParent(transform, false);
            var camGo = new GameObject("GunCamera", typeof(Camera));
            camGo.transform.SetParent(stage, false);
            cam = camGo.GetComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.useOcclusionCulling = false;
            cam.enabled = false;

            fxMaterial = new Material(Resources.Load<Shader>("Shaders/CamStrikeFx"));
            flashMaterial = new Material(fxMaterial);

            rigs = new GunRig[count];
            slideHome = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                rigs[i] = GunModels.Build(i, stage, Layer);
                slideHome[i] = rigs[i].Slide.localPosition;
                rigs[i].Root.gameObject.SetActive(false);
            }
            BuildEffects(stage);
            RenderIcons();

            weapons.Fired += OnFired;
        }

        void OnDestroy()
        {
            if (weapons != null) weapons.Fired -= OnFired;
            if (Texture != null) Texture.Release();
        }

        void RenderIcons()
        {
            const int w = 512, h = 176;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            icons = new Texture2D[rigs.Length];
            cam.targetTexture = rt;
            cam.orthographic = true;
            cam.transform.localRotation = Quaternion.Euler(0, -90, 0); // looking at the right side, muzzle to the right
            for (int i = 0; i < rigs.Length; i++)
            {
                var r = rigs[i];
                r.Root.localPosition = Vector3.zero;
                r.Root.localRotation = Quaternion.identity;
                r.Root.gameObject.SetActive(true);
                var b = Bounds(r.Root);
                cam.transform.localPosition = new Vector3(20f, b.center.y, b.center.z);
                cam.orthographicSize = Mathf.Max(b.extents.y, b.extents.z * h / w) * 1.04f;
                cam.Render();
                r.Root.gameObject.SetActive(false);

                var old = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = old;
                var px = tex.GetPixels32();
                for (int k = 0; k < px.Length; k++) px[k] = new Color32(255, 255, 255, px[k].a);
                tex.SetPixels32(px);
                tex.Apply(true, true);
                icons[i] = tex;
            }
            cam.targetTexture = null;
            cam.orthographic = false;
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            rt.Release();
        }

        static Bounds Bounds(Transform root)
        {
            var b = new Bounds();
            bool first = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // ------------------------------------------------------------------ modes

        public void Hide()
        {
            mode = Mode.Off;
            cam.enabled = false;
            ShowRig(-1);
        }

        public void InHand()
        {
            mode = Mode.Hand;
            cam.fieldOfView = HandFov;
            shown = -1;
            ResetMotion();
        }

        Vector2 showAt;
        float showWidth;
        float showYaw, showPitch, yawVelocity;
        float lastTouch = -10f;

        /// <summary>Turntable at a place on screen (0..1); width is the share of the screen a rifle fills.</summary>
        public void Showcase(int index, Vector2 centre, float width)
        {
            bool fresh = mode != Mode.Showcase;
            mode = Mode.Showcase;
            cam.fieldOfView = ShowFov;
            showAt = centre;
            showWidth = width;
            if (fresh) { showYaw = HomeYaw; showPitch = 0f; yawVelocity = 0f; }
            if (shown != index) raise = 0f;
            ResetMotion(keepRaise: true);
            ShowRig(index);
        }

        const float HomeYaw = 112f;

        /// <summary>Turn the showcased gun with a finger (screen pixels).</summary>
        public void Drag(Vector2 pixels)
        {
            float k = 220f / Mathf.Max(1, Screen.height);
            showYaw -= pixels.x * k;
            showPitch = Mathf.Clamp(showPitch + pixels.y * k * 0.6f, -35f, 35f);
            yawVelocity = -pixels.x * k / Mathf.Max(0.005f, Time.unscaledDeltaTime);
            lastTouch = Time.unscaledTime;
        }

        void ShowRig(int index)
        {
            shown = index;
            for (int i = 0; i < rigs.Length; i++) rigs[i].Root.gameObject.SetActive(i == index);
            foreach (var s in shells) s.Life = 0f;
            foreach (var s in shells) s.T.gameObject.SetActive(false);
            loadShell.gameObject.SetActive(false);
            tracer.gameObject.SetActive(false);
            flash.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ motion state

        Vector3 kickPos, kickPosV;   // spring: back/up
        Vector3 kickRot, kickRotV;   // spring: pitch/yaw/roll
        Vector2 sway;
        float raise;                 // 0 = below the screen, 1 = ready
        float cycleTime = 99f;       // seconds since the last shot
        bool cycleEjected = true, cycleSounded = true;
        float flashLeft;
        float triggerLeft;
        float tracerLeft;
        float lastReload;            // reload progress last frame
        bool wasReloading;
        int shellsToLoad, shellsLoaded;

        void ResetMotion(bool keepRaise = false)
        {
            kickPos = kickPosV = kickRot = kickRotV = Vector3.zero;
            cycleTime = 99f;
            cycleEjected = cycleSounded = true;
            flashLeft = triggerLeft = tracerLeft = 0f;
            wasReloading = false;
            if (!keepRaise) raise = 0f;
        }

        static readonly float[] KickByWeapon = { 1.0f, 2.1f, 0.62f, 2.3f };

        void OnFired(WeaponData w)
        {
            if (mode != Mode.Hand || shown < 0) return;
            var r = rigs[shown];
            float s = KickByWeapon[Mathf.Clamp(shown, 0, KickByWeapon.Length - 1)];
            kickPosV += new Vector3(Random.Range(-0.6f, 0.6f), 1.2f, -10f) * s;
            kickRotV += new Vector3(-250f, Random.Range(-60f, 60f), Random.Range(-110f, 110f)) * s;
            triggerLeft = 0.10f;
            cycleTime = 0f;
            cycleEjected = cycleSounded = false;
            if (weapons.Scoped) return;

            flashLeft = 0.055f;
            flash.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            flash.localScale = Vector3.one * r.FlashSize * Random.Range(0.85f, 1.2f);
            flash.position = r.Root.TransformPoint(r.Muzzle);
            DrawTracers(w);
        }

        /// <summary>You were hit: the gun is knocked aside for a moment (0..1.5).</summary>
        public void Flinch(float strength)
        {
            if (mode != Mode.Hand) return;
            float side = Random.value < 0.5f ? -1f : 1f;
            kickPosV += new Vector3(3.2f * side, -5.5f, -4f) * strength;
            kickRotV += new Vector3(130f, 120f * side, -190f * side) * strength;
        }

        // ------------------------------------------------------------------ per frame

        void LateUpdate()
        {
            if (mode == Mode.Off) return;
            EnsureTexture();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (mode == Mode.Showcase) UpdateShowcase(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            else UpdateHand(dt);
            UpdateEffects(dt);
        }

        void EnsureTexture()
        {
            int h = Mathf.Min(Screen.height, mode == Mode.Hand ? Quality.GunHeight : 1080);
            int w = Mathf.Max(16, Mathf.RoundToInt(h * Screen.width / (float)Mathf.Max(1, Screen.height)));
            int samples = mode == Mode.Hand ? Quality.GunSamples : 4;
            if (Texture != null && Texture.width == w && Texture.height == h && Texture.antiAliasing == samples) return;
            if (Texture != null) { cam.targetTexture = null; Texture.Release(); }
            Texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = samples, name = "GunView" };
            cam.targetTexture = Texture;
        }

        void UpdateShowcase(float dt)
        {
            cam.enabled = true;
            var r = rigs[shown];
            raise = Mathf.MoveTowards(raise, 1f, dt * 3.2f);
            float ease = 1f - Mathf.Pow(1f - raise, 3f);

            // After a drag the gun coasts, then swings back to a slow sway around its best side.
            float idle = Time.unscaledTime - lastTouch;
            showYaw += idle > 0.05f ? yawVelocity * dt : 0f;
            yawVelocity *= Mathf.Exp(-3f * dt);
            if (idle > 2.5f)
            {
                float target = HomeYaw + Mathf.Sin(Time.unscaledTime * 0.45f) * 16f;
                showYaw = Mathf.LerpAngle(showYaw, target, 1f - Mathf.Exp(-1.6f * dt));
                showPitch = Mathf.Lerp(showPitch, 0f, 1f - Mathf.Exp(-1.6f * dt));
            }

            float tan = Mathf.Tan(ShowFov * 0.5f * Mathf.Deg2Rad);
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float length = Mathf.Lerp(r.Length, 9.5f, 0.38f); // small guns stay smaller, but not tiny
            float dist = length / (2f * tan * aspect * showWidth);
            var at = new Vector3((showAt.x - 0.5f) * 2f * tan * aspect * dist, (showAt.y - 0.5f) * 2f * tan * dist, dist);
            at.y -= (1f - ease) * 1.2f;

            var rot = Quaternion.Euler(8f + showPitch, 0, 0) * Quaternion.Euler(0, showYaw + (1f - ease) * 50f, 0);
            r.Root.localPosition = at - rot * r.Centre;
            r.Root.localRotation = rot;
            r.Slide.localPosition = slideHome[shown];
            r.Slide.localRotation = Quaternion.identity;
            if (r.Magazine != null) r.Magazine.localPosition = Vector3.zero;
            GunModels.Material.SetFloat(FlashId, 0f);
        }

        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        void UpdateHand(float dt)
        {
            int index = Mathf.Min(weapons.CurrentIndex, rigs.Length - 1);
            if (index != shown)
            {
                ShowRig(index);
                ResetMotion();
            }
            var me = match.Local;
            bool alive = me == null || me.Alive;
            bool visible = alive && !weapons.Scoped;
            cam.enabled = visible || raise > 0f;
            raise = Mathf.MoveTowards(raise, visible ? 1f : 0f, dt * (visible ? 4.2f : 7f));

            var r = rigs[shown];
            float reload = weapons.Reloading ? weapons.ReloadProgress : 0f;
            bool reloading = weapons.Reloading;
            if (reloading && !wasReloading)
            {
                lastReload = 0f;
                shellsLoaded = 0;
                shellsToLoad = Mathf.Clamp(weapons.Current.magazine - weapons.Ammo, 1, 6);
            }

            // Springs, in small steps so a slow frame can't make them explode.
            for (float left = dt; left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                kickPosV += (-240f * kickPos - 24f * kickPosV) * h;
                kickPos += kickPosV * h;
                kickRotV += (-210f * kickRot - 21f * kickRotV) * h;
                kickRot += kickRotV * h;
            }

            // The gun lags a little behind when you turn the phone, and breathes when you stand still.
            var wanted = Vector2.ClampMagnitude(GameRoot.Instance.Motion.Flow * 0.05f, 0.16f);
            sway = Vector2.Lerp(sway, wanted, 1f - Mathf.Exp(-9f * dt));
            float t = Time.time;
            var breath = new Vector2(Mathf.Sin(t * 1.1f) * 0.012f, Mathf.Sin(t * 1.9f) * 0.016f);

            var pos = r.HandPosition + new Vector3(sway.x + breath.x, sway.y + breath.y, 0) + kickPos;
            var rot = kickRot + new Vector3(-sway.y * 22f, sway.x * 22f, -sway.x * 40f);

            // Point the barrel where the crosshair has climbed to.
            var off = weapons.Crosshair - new Vector2(Screen.width, Screen.height) * 0.5f;
            rot += new Vector3(-off.y, off.x, 0) / Mathf.Max(1, Screen.height) * HandFov * 0.6f;

            // Raise / lower.
            float down = 1f - raise * raise * (3f - 2f * raise);
            pos += new Vector3(0.25f, -2.2f, -0.2f) * down;
            rot += new Vector3(28f, 0, 12f) * down;

            // Turn the gun side-on while reloading: the magazine shows and the muzzle leaves the target clear.
            float tip = reloading ? Mathf.SmoothStep(0, 1, reload / 0.14f) * Mathf.SmoothStep(0, 1, (1f - reload) / 0.12f) : 0f;
            if (r.Magazine != null)
            {
                bool isLong = r.Length > 5f;
                pos += new Vector3(isLong ? 1.15f : 0.25f, 1.00f, 1.70f) * tip;
                rot += new Vector3(-6f, isLong ? 36f : 50f, 8f) * tip;
            }
            else
            {
                pos += new Vector3(-0.35f, 0.55f, 0.55f) * tip;
                rot += new Vector3(-14f, 22f, -58f) * tip;
            }

            float slide = 0f, lift = 0f;
            CycleAction(r, dt, ref slide, ref lift, ref pos, ref rot);
            if (reloading) ReloadAction(r, reload, ref slide, ref lift, ref pos, ref rot);
            else
            {
                if (r.Magazine != null) r.Magazine.localPosition = Vector3.zero;
                loadShell.gameObject.SetActive(false);
            }
            lastReload = reload;
            wasReloading = reloading;

            r.Root.localPosition = pos;
            r.Root.localRotation = Quaternion.Euler(rot);
            r.Slide.localPosition = slideHome[shown] + Vector3.back * slide * r.SlideTravel;
            r.Slide.localRotation = Quaternion.Euler(0, 0, lift * 62f);
            triggerLeft -= dt;
            r.Trigger.localRotation = Quaternion.Euler(triggerLeft > 0f ? 16f : 0f, 0, 0);
        }

        /// <summary>What the action does by itself after a shot.</summary>
        void CycleAction(GunRig r, float dt, ref float slide, ref float lift, ref Vector3 pos, ref Vector3 rot)
        {
            float before = cycleTime;
            cycleTime += dt;
            float t = cycleTime;
            switch (r.Cycle)
            {
                case GunRig.Action.Slide:
                    slide = t < 0.03f ? t / 0.03f : Mathf.Clamp01(1f - (t - 0.03f) / 0.06f);
                    if (!cycleEjected) { cycleEjected = true; Eject(r, 1f); }
                    // Empty: the slide stays open until a new magazine is in.
                    if (weapons.Ammo == 0 && !(weapons.Reloading && weapons.ReloadProgress > 0.80f)) slide = 1f;
                    break;

                case GunRig.Action.Pump:
                {
                    if (t > 0.17f && !cycleSounded) { cycleSounded = true; AudioManager.Play("pump", 0.75f, 0.03f); }
                    slide = Pulse(t, 0.17f, 0.32f, 0.38f, 0.56f);
                    if (t > 0.32f && !cycleEjected) { cycleEjected = true; Eject(r, 0.8f); }
                    rot += new Vector3(-4f, 0, 7f) * slide;
                    pos += new Vector3(-0.04f, 0.06f, -0.10f) * slide;
                    break;
                }

                case GunRig.Action.Bolt:
                {
                    if (t > 0.28f && !cycleSounded) { cycleSounded = true; AudioManager.Play("bolt", 0.7f, 0.03f); }
                    lift = Pulse(t, 0.28f, 0.42f, 0.90f, 1.05f);
                    slide = Pulse(t, 0.44f, 0.60f, 0.70f, 0.88f);
                    if (t > 0.60f && !cycleEjected) { cycleEjected = true; Eject(r, 0.7f); }
                    rot += new Vector3(2f, 0, -7f) * lift;
                    break;
                }
            }
        }

        /// <summary>Magazine out, new one in, rack it. The shotgun takes its shells one at a time.</summary>
        void ReloadAction(GunRig r, float p, ref float slide, ref float lift, ref Vector3 pos, ref Vector3 rot)
        {
            if (r.Magazine != null)
            {
                if (Passed(p, 0.17f)) AudioManager.Play("mag_out", 0.8f, 0.03f);
                if (Passed(p, 0.555f)) AudioManager.Play("mag_in", 0.9f, 0.03f); // slides in first, clicks as it seats
                if (Passed(p, 0.60f)) { kickPosV += Vector3.up * 2.4f; kickRotV += new Vector3(-50f, 0, 30f); }
                float gone = p < 0.17f ? 0f : p < 0.36f ? Ease((p - 0.17f) / 0.19f) : p < 0.40f ? 1f : p < 0.60f ? 1f - Ease((p - 0.40f) / 0.20f) : 0f;
                r.Magazine.localPosition = new Vector3(0, -3.2f, -0.5f) * gone;

                if (r.Cycle == GunRig.Action.Bolt)
                {
                    if (Passed(p, 0.68f)) AudioManager.Play("bolt", 0.7f);
                    lift = Mathf.Max(lift, Pulse(p, 0.68f, 0.72f, 0.86f, 0.90f));
                    slide = Mathf.Max(slide, Pulse(p, 0.72f, 0.77f, 0.80f, 0.86f));
                }
                else
                {
                    if (Passed(p, 0.76f)) AudioManager.Play("rack", 0.9f, 0.03f);
                    slide = Mathf.Max(slide, Pulse(p, 0.74f, 0.80f, 0.81f, 0.85f));
                }
                return;
            }

            // Shells: spread the loading over 12%..84% of the reload time, then pump.
            const float from = 0.12f, to = 0.84f;
            float each = (to - from) / shellsToLoad;
            float q = (p - from) / each;
            bool loading = p > from && p < to;
            loadShell.gameObject.SetActive(loading);
            if (loading)
            {
                float u = q - Mathf.Floor(q);
                float k = Ease(Mathf.Clamp01(u / 0.75f));
                loadShell.SetParent(r.Root, false);
                loadShell.localRotation = Quaternion.Euler(-28f * (1f - k), 0, 0);
                loadShell.localPosition = Vector3.Lerp(new Vector3(0, -1.5f, 0.1f), new Vector3(0, 0.16f, 0.95f), k);
                int done = Mathf.FloorToInt(q + 0.3f);
                if (done > shellsLoaded)
                {
                    shellsLoaded = done;
                    AudioManager.Play("shell_in", 0.8f, 0.05f);
                    kickPosV += Vector3.up * 1.4f;
                    kickRotV += new Vector3(-25f, 0, 0);
                }
            }
            if (Passed(p, 0.87f)) AudioManager.Play("pump", 0.8f);
            slide = Mathf.Max(slide, Pulse(p, 0.87f, 0.91f, 0.93f, 0.98f));
        }

        bool Passed(float now, float mark) => lastReload < mark && now >= mark;
        static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>0, up between a and b, hold, down between c and d.</summary>
        static float Pulse(float t, float a, float b, float c, float d) =>
            t <= a || t >= d ? 0f : t < b ? Ease((t - a) / (b - a)) : t < c ? 1f : 1f - Ease((t - c) / (d - c));

        // ------------------------------------------------------------------ flash, shells, tracers

        class Shell { public Transform T; public MeshFilter F; public Vector3 V, Spin; public float Life; }

        readonly Shell[] shells = new Shell[10];
        int nextShell;
        Transform flash, loadShell, tracer;
        Mesh tracerMesh;
        Mesh brassMesh, shotMesh;

        void BuildEffects(Transform stage)
        {
            flash = Fx("Flash", stage, FlashMesh(), flashMaterial);
            tracerMesh = new Mesh { name = "Tracers" };
            tracerMesh.MarkDynamic();
            tracer = Fx("Tracers", stage, tracerMesh, fxMaterial);

            var brass = new MeshBuilder().Paint(new Color(0.86f, 0.62f, 0.25f), 0.95f);
            brass.Lathe(0, 0, 10, -0.10f, 0f, -0.10f, 0.045f, -0.08f, 0.045f, -0.07f, 0.038f, 0.09f, 0.038f, 0.12f, 0.028f, 0.16f, 0.028f, 0.16f, 0f);
            brassMesh = brass.Build("Brass");
            var shot = new MeshBuilder().Paint(new Color(0.86f, 0.62f, 0.25f), 0.95f);
            shot.Lathe(0, 0, 12, -0.27f, 0f, -0.27f, 0.085f, -0.24f, 0.085f, -0.24f, 0.076f, -0.12f, 0.076f);
            shot.Paint(new Color(0.70f, 0.09f, 0.07f), 0.12f).Lathe(0, 0, 12, -0.12f, 0.074f, 0.24f, 0.074f, 0.27f, 0.05f, 0.27f, 0f);
            shotMesh = shot.Build("Shell");

            for (int i = 0; i < shells.Length; i++)
            {
                var t = Fx("Case", stage, brassMesh, GunModels.Material);
                shells[i] = new Shell { T = t, F = t.GetComponent<MeshFilter>() };
            }
            loadShell = Fx("LoadShell", stage, shotMesh, GunModels.Material);
        }

        static Transform Fx(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layer };
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>A hot core with uneven spikes, brightest in the middle.</summary>
        static Mesh FlashMesh()
        {
            var rnd = new System.Random(5);
            const int spikes = 9;
            var v = new System.Collections.Generic.List<Vector3>();
            var c = new System.Collections.Generic.List<Color>();
            var t = new System.Collections.Generic.List<int>();
            void Fan(int n, System.Func<int, float> radius, Color centre, Color edge)
            {
                int start = v.Count;
                v.Add(Vector3.zero); c.Add(centre);
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius(i)); c.Add(edge);
                    t.Add(start); t.Add(start + 1 + i); t.Add(start + 1 + (i + 1) % n);
                }
            }
            Fan(24, i => 1.05f, new Color(1f, 0.42f, 0.10f, 0.55f), new Color(1f, 0.30f, 0.05f, 0f));
            Fan(spikes * 2, i => i % 2 == 0 ? 0.75f + (float)rnd.NextDouble() * 0.65f : 0.20f, new Color(1f, 0.85f, 0.45f, 1f), new Color(1f, 0.45f, 0.10f, 0f));
            Fan(16, i => 0.34f, new Color(1f, 1f, 0.92f, 1f), new Color(1f, 0.75f, 0.30f, 0f));
            var m = new Mesh { name = "Flash" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            return m;
        }

        void Eject(GunRig r, float speed)
        {
            var s = shells[nextShell];
            nextShell = (nextShell + 1) % shells.Length;
            bool shot = r.Magazine == null;
            s.F.sharedMesh = shot ? shotMesh : brassMesh;
            s.T.localScale = Vector3.one * (r.Cycle == GunRig.Action.Bolt ? 1.7f : shot ? 1f : 1.15f);
            s.T.position = r.Root.TransformPoint(r.Eject);
            s.T.rotation = r.Root.rotation;
            s.V = r.Root.TransformDirection(new Vector3(Random.Range(3.2f, 4.4f), Random.Range(3.6f, 5.0f), Random.Range(-1.6f, -0.4f))) * speed;
            s.Spin = Random.insideUnitSphere * 900f;
            s.Life = 0.9f;
            s.T.gameObject.SetActive(true);
            // It lands off screen a moment later.
            if (shot) AudioManager.PlayLater("hull", Random.Range(0.36f, 0.48f), 0.8f, 0.06f);
            else AudioManager.PlayLater("casing", Random.Range(0.34f, 0.50f), Random.Range(0.45f, 0.8f), 0.08f);
        }

        readonly Vector3[] tracerVerts = new Vector3[32];
        readonly Color[] tracerColors = new Color[32];
        readonly int[] tracerTris = new int[48];

        void DrawTracers(WeaponData w)
        {
            // From the muzzle to where the crosshair points, far away.
            int n = Mathf.Min(Mathf.Max(1, w.pellets), 8);
            var from = flash.position;
            var v = tracerVerts;
            var c = tracerColors;
            var t = tracerTris;
            for (int i = 0; i < n; i++)
            {
                var px = weapons.Crosshair + (n > 1 ? Random.insideUnitCircle * weapons.SpreadPixels : Vector2.zero);
                var ray = cam.ViewportPointToRay(new Vector3(px.x / Screen.width, px.y / Screen.height, 0));
                var to = ray.GetPoint(70f);
                var dir = (to - from).normalized;
                var a = from + dir * 1.2f;
                float wide = n > 1 ? 0.022f : 0.035f;
                var sideA = Vector3.Cross(dir, a.normalized).normalized * wide;
                var sideB = Vector3.Cross(dir, to.normalized).normalized * wide * 5f;
                v[i * 4] = a - sideA; v[i * 4 + 1] = a + sideA; v[i * 4 + 2] = to + sideB; v[i * 4 + 3] = to - sideB;
                var hot = new Color(1f, 0.86f, 0.55f, n > 1 ? 0.55f : 0.9f);
                c[i * 4] = c[i * 4 + 1] = new Color(1f, 0.55f, 0.2f, 0f);
                c[i * 4 + 2] = c[i * 4 + 3] = hot;
                int o = i * 6, b = i * 4;
                t[o] = b; t[o + 1] = b + 1; t[o + 2] = b + 2; t[o + 3] = b; t[o + 4] = b + 2; t[o + 5] = b + 3;
            }
            tracerMesh.Clear();
            tracerMesh.SetVertices(v, 0, n * 4);
            tracerMesh.SetColors(c, 0, n * 4);
            tracerMesh.SetTriangles(t, 0, n * 6, 0);
            tracerMesh.RecalculateBounds();
            tracerLeft = 0.07f;
        }

        void UpdateEffects(float dt)
        {
            bool lit = flashLeft > 0f && mode == Mode.Hand;
            flash.gameObject.SetActive(lit);
            if (lit)
            {
                var r = rigs[shown];
                flash.position = r.Root.TransformPoint(r.Muzzle);
                flashMaterial.SetColor(TintId, new Color(1, 1, 1, Mathf.Clamp01(flashLeft / 0.035f)));
            }
            if (mode == Mode.Hand) GunModels.Material.SetFloat(FlashId, lit ? 1f : 0f);
            flashLeft -= dt;

            bool trace = tracerLeft > 0f;
            tracer.gameObject.SetActive(trace);
            if (trace) fxMaterial.SetColor(TintId, new Color(1, 1, 1, tracerLeft / 0.07f));
            tracerLeft -= dt;

            foreach (var s in shells)
            {
                if (s.Life <= 0f) continue;
                s.Life -= dt;
                if (s.Life <= 0f) { s.T.gameObject.SetActive(false); continue; }
                s.V += Vector3.down * 20f * dt;
                s.T.position += s.V * dt;
                s.T.Rotate(s.Spin * dt, Space.Self);
            }
        }
    }
}
