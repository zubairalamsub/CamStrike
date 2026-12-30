using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// The four weapons, modelled in code. They are original designs, not copies of real products.
    /// Axes: z = muzzle, y = up, x = right; one unit is 10 cm; the origin is just above the grip.
    /// </summary>
    public static class GunModels
    {
        static readonly Color Black = new Color(0.075f, 0.080f, 0.090f);
        static readonly Color Polymer = new Color(0.130f, 0.138f, 0.150f);
        static readonly Color Steel = new Color(0.270f, 0.285f, 0.310f);
        static readonly Color Bright = new Color(0.560f, 0.580f, 0.610f);
        static readonly Color Bore = new Color(0.010f, 0.010f, 0.012f);
        static readonly Color Olive = new Color(0.270f, 0.300f, 0.200f);
        static readonly Color Sand = new Color(0.600f, 0.500f, 0.350f);
        static readonly Color Walnut = new Color(0.360f, 0.185f, 0.085f);
        static readonly Color Signal = new Color(1.000f, 0.800f, 0.080f);
        static readonly Color Beam = new Color(1.000f, 0.200f, 0.120f);
        static readonly Color Lens = new Color(0.120f, 0.200f, 0.330f);
        static readonly Color ShellRed = new Color(0.700f, 0.090f, 0.070f);

        static Material material;

        public static Material Material
        {
            get
            {
                if (material == null) material = new Material(Resources.Load<Shader>("Shaders/CamStrikeGun"));
                return material;
            }
        }

        /// <summary>Weapon order matches the weapon list: pistol, shotgun, rifle, sniper.</summary>
        public static GunRig Build(int index, Transform parent, int layer)
        {
            GunRig rig;
            switch (index)
            {
                case 1: rig = Shotgun(parent); break;
                case 2: rig = Rifle(parent); break;
                case 3: rig = Sniper(parent); break;
                default: rig = Pistol(parent); break;
            }
            foreach (var t in rig.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            return rig;
        }

        static Transform Node(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Part(string name, Transform parent, MeshBuilder b, Vector3 pivot = default)
        {
            var t = Node(name, parent);
            t.localPosition = pivot;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = b.Build(name);
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        static MeshBuilder At(Vector3 pivot) => new MeshBuilder { Transform = Matrix4x4.Translate(-pivot) };

        static void Sides(MeshBuilder b, float x, float y, float z, float sy, float sz, float depth = 0.02f)
        {
            b.Box(x, y, z, depth, sy, sz, 0.004f);
            b.Box(-x, y, z, depth, sy, sz, 0.004f);
        }

        static Transform MakeTrigger(Transform root, float y, float z)
        {
            var pivot = new Vector3(0, y, z);
            var b = At(pivot).Paint(Steel, 0.8f);
            b.Profile(0.07f, 0.01f, z - 0.06f, y, z + 0.06f, y, z + 0.05f, y - 0.14f, z + 0.10f, y - 0.27f, z + 0.03f, y - 0.27f, z - 0.05f, y - 0.14f);
            return Part("Trigger", root, b, pivot);
        }

        static void TriggerGuard(MeshBuilder b, float yTop, float z0, float z1, float drop)
        {
            b.Profile(0.10f, 0.012f, z0, yTop - drop, z1 - 0.08f, yTop - drop, z1, yTop - drop + 0.09f, z1 + 0.02f, yTop,
                z1 - 0.05f, yTop, z1 - 0.06f, yTop - drop + 0.12f, z1 - 0.11f, yTop - drop + 0.055f, z0, yTop - drop + 0.055f);
        }

        // ------------------------------------------------------------------ pistol

        static GunRig Pistol(Transform parent)
        {
            var root = Node("Pistol", parent);
            var rig = new GunRig
            {
                Root = root, Cycle = GunRig.Action.Slide, SlideTravel = 0.46f,
                Muzzle = new Vector3(0, 0.56f, 1.62f), Eject = new Vector3(0.12f, 0.72f, 0.35f),
                HandPosition = new Vector3(0.98f, -1.22f, 3.55f), Centre = new Vector3(0, 0.12f, 0.35f), Length = 2.4f, FlashSize = 0.8f,
            };

            var b = new MeshBuilder();
            b.Paint(Polymer, 0.10f);
            b.Profile(0.27f, 0.035f, -0.60f, 0.32f, 1.28f, 0.32f, 1.28f, 0.14f, 1.20f, 0.05f, 0.66f, 0.05f, 0.58f, 0.00f, 0.12f, 0.00f, -0.20f, 0.02f, -0.62f, 0.10f, -0.74f, 0.20f);
            b.Profile(0.29f, 0.060f, -0.60f, 0.14f, 0.12f, 0.06f, 0.06f, -0.16f, -0.02f, -0.62f, -0.14f, -1.02f, -0.70f, -1.02f, -0.64f, -0.66f, -0.52f, -0.24f);
            TriggerGuard(b, 0.04f, 0.04f, 0.62f, 0.34f);
            // grip panels: stacked ridges
            b.Paint(Black, 0.05f);
            for (int i = 0; i < 8; i++)
            {
                float y = -0.24f - i * 0.085f, z = -0.29f - i * 0.022f;
                Sides(b, 0.148f, y, z, 0.045f, 0.36f, 0.018f);
            }
            // barrel, seen through the port and at the front
            b.Paint(Bright, 0.95f);
            b.Lathe(0, 0.56f, 18, -0.10f, 0.095f, 1.36f, 0.095f, 1.38f, 0.085f, 1.38f, 0.055f);
            b.Paint(Bore).Lathe(0, 0.56f, 14, 1.375f, 0.055f, 1.375f, 0f);
            // compensator
            b.Paint(Steel, 0.75f);
            b.Profile(0.29f, 0.04f, 1.36f, 0.34f, 1.62f, 0.34f, 1.62f, 0.76f, 1.36f, 0.76f);
            b.Paint(Bore);
            b.Box(0, 0.765f, 1.45f, 0.15f, 0.012f, 0.05f, 0.002f);
            b.Box(0, 0.765f, 1.54f, 0.15f, 0.012f, 0.05f, 0.002f);
            b.Lathe(0, 0.56f, 16, 1.6225f, 0.085f, 1.6225f, 0f);
            // laser module under the barrel
            b.Paint(Black, 0.35f);
            b.Profile(0.22f, 0.03f, 0.74f, 0.05f, 1.26f, 0.05f, 1.26f, -0.13f, 1.18f, -0.19f, 0.80f, -0.19f, 0.74f, -0.12f);
            b.Paint(Signal, 0.1f, 0.35f); Sides(b, 0.111f, -0.06f, 1.00f, 0.035f, 0.30f, 0.008f);
            b.Paint(Beam, 0f, 1f).Lathe(0, -0.06f, 12, 1.262f, 0.045f, 1.262f, 0f);
            b.Paint(Steel, 0.8f).Pin(0.17f, 0.20f, 0.035f, 0.29f).Pin(0.17f, -0.38f, 0.035f, 0.29f);
            Part("Frame", root, b);

            var s = new MeshBuilder();
            s.Paint(Steel, 0.80f);
            s.Profile(0.29f, 0.045f, -0.66f, 0.35f, 1.34f, 0.35f, 1.34f, 0.70f, 1.27f, 0.78f, 0.62f, 0.78f, 0.56f, 0.73f, 0.06f, 0.73f, 0.00f, 0.78f, -0.58f, 0.78f, -0.66f, 0.70f);
            s.Paint(Black, 0.55f);
            for (int i = 0; i < 6; i++) Sides(s, 0.146f, 0.54f, -0.56f + i * 0.075f, 0.30f, 0.032f, 0.012f);
            for (int i = 0; i < 4; i++) Sides(s, 0.146f, 0.54f, 0.98f + i * 0.075f, 0.30f, 0.032f, 0.012f);
            s.Paint(Bore).Box(0.05f, 0.735f, 0.31f, 0.20f, 0.02f, 0.46f, 0.004f);
            s.Box(0.147f, 0.62f, 0.31f, 0.012f, 0.18f, 0.46f, 0.002f);
            s.Paint(Signal, 0.2f, 0.25f); Sides(s, 0.147f, 0.44f, 0.42f, 0.03f, 0.62f, 0.008f);
            // sights
            s.Paint(Black, 0.2f);
            s.Box(0.075f, 0.83f, -0.50f, 0.06f, 0.10f, 0.12f, 0.01f).Box(-0.075f, 0.83f, -0.50f, 0.06f, 0.10f, 0.12f, 0.01f).Box(0, 0.795f, -0.50f, 0.21f, 0.04f, 0.12f, 0.01f);
            s.Box(0, 0.83f, 1.20f, 0.05f, 0.11f, 0.12f, 0.01f);
            s.Paint(new Color(0.45f, 1f, 0.35f), 0f, 1f);
            s.Box(0.075f, 0.845f, -0.562f, 0.03f, 0.03f, 0.006f, 0f).Box(-0.075f, 0.845f, -0.562f, 0.03f, 0.03f, 0.006f, 0f).Box(0, 0.85f, 1.138f, 0.03f, 0.03f, 0.006f, 0f);
            rig.Slide = Part("Slide", root, s);

            var m = new MeshBuilder();
            m.Paint(Steel, 0.7f).Profile(0.19f, 0.02f, -0.50f, 0.05f, -0.04f, 0.05f, -0.20f, -1.02f, -0.66f, -1.02f);
            m.Paint(Black, 0.1f).Profile(0.31f, 0.04f, -0.76f, -1.03f, -0.08f, -1.03f, -0.10f, -1.16f, -0.74f, -1.16f);
            rig.Magazine = Part("Magazine", root, m);
            rig.Trigger = MakeTrigger(root, 0.05f, 0.30f);
            return rig;
        }

        // ------------------------------------------------------------------ rifle

        static GunRig Rifle(Transform parent)
        {
            var root = Node("Rifle", parent);
            var rig = new GunRig
            {
                Root = root, Cycle = GunRig.Action.Slide, SlideTravel = 0.42f,
                Muzzle = new Vector3(0, 0.52f, 5.95f), Eject = new Vector3(0.20f, 0.60f, 0.75f),
                HandPosition = new Vector3(1.10f, -1.42f, 3.30f), Centre = new Vector3(0, 0.05f, 1.55f), Length = 8.9f, FlashSize = 1.15f,
            };

            var b = new MeshBuilder();
            // receivers
            b.Paint(Olive, 0.25f);
            b.Profile(0.34f, 0.045f, -0.72f, 0.30f, -0.72f, 0.08f, -0.55f, 0.02f, 0.38f, -0.02f, 0.46f, -0.34f, 1.24f, -0.40f, 1.34f, 0.02f, 1.38f, 0.30f);
            b.Profile(0.37f, 0.055f, -0.78f, 0.30f, 1.40f, 0.30f, 1.40f, 0.80f, -0.58f, 0.80f, -0.78f, 0.66f);
            b.Paint(Black, 0.4f);
            b.Pin(0.17f, -0.52f, 0.045f, 0.36f).Pin(0.17f, 1.22f, 0.045f, 0.36f).Pin(0.08f, 0.10f, 0.035f, 0.35f);
            b.Box(-0.18f, 0.13f, -0.22f, 0.04f, 0.05f, 0.20f, 0.01f); // selector
            b.Box(-0.18f, 0.10f, 0.62f, 0.03f, 0.10f, 0.14f, 0.01f);  // bolt catch
            // handguard with cooling slots
            b.Paint(Polymer, 0.18f);
            b.Profile(0.42f, 0.11f, 1.42f, 0.20f, 4.10f, 0.20f, 4.22f, 0.30f, 4.22f, 0.74f, 4.12f, 0.84f, 1.42f, 0.84f);
            b.Paint(Bore, 0f);
            for (int i = 0; i < 5; i++)
            {
                float z = 1.78f + i * 0.50f;
                b.Profile(0.426f, 0f, z, 0.44f, z + 0.30f, 0.44f, z + 0.36f, 0.60f, z + 0.06f, 0.60f);
            }
            b.Paint(Signal, 0.1f, 0.30f); Sides(b, 0.211f, 0.36f, 3.95f, 0.05f, 0.14f, 0.008f);
            b.Paint(Black, 0.35f).Rail(0.82f, -0.55f, 4.10f, 0.22f);
            // barrel, gas block and muzzle brake
            b.Paint(Steel, 0.85f).Lathe(0, 0.52f, 18, 4.15f, 0.12f, 4.40f, 0.12f, 4.42f, 0.085f, 5.38f, 0.080f);
            b.Paint(Black, 0.6f).Lathe(0, 0.52f, 18, 5.34f, 0f, 5.34f, 0.125f, 5.48f, 0.125f, 5.49f, 0.095f, 5.55f, 0.095f, 5.56f, 0.13f, 5.66f, 0.13f, 5.67f, 0.095f, 5.73f, 0.095f, 5.74f, 0.13f, 5.92f, 0.13f, 5.94f, 0.115f, 5.94f, 0.065f);
            b.Paint(Bore).Lathe(0, 0.52f, 14, 5.935f, 0.066f, 5.935f, 0f);
            // grip
            b.Paint(Polymer, 0.08f);
            b.Profile(0.27f, 0.065f, -0.42f, 0.06f, 0.10f, 0.02f, 0.02f, -0.22f, -0.12f, -0.62f, -0.26f, -1.06f, -0.74f, -1.08f, -0.66f, -0.74f, -0.52f, -0.34f);
            b.Paint(Black, 0.05f);
            for (int i = 0; i < 7; i++) Sides(b, 0.137f, -0.36f - i * 0.09f, -0.26f - i * 0.026f, 0.045f, 0.32f, 0.018f);
            TriggerGuard(b, 0.02f, 0.02f, 0.44f, 0.32f);
            // buffer tube and stock
            b.Paint(Black, 0.5f).Lathe(0, 0.50f, 16, -2.40f, 0f, -2.40f, 0.145f, -0.88f, 0.145f, -0.86f, 0.20f, -0.72f, 0.20f);
            b.Paint(Polymer, 0.10f);
            b.Profile(0.30f, 0.06f, -1.42f, 0.74f, -2.58f, 0.78f, -2.72f, 0.70f, -2.72f, -0.62f, -2.50f, -0.66f, -2.26f, -0.20f, -1.62f, 0.18f, -1.42f, 0.28f);
            b.Paint(Bore).Profile(0.306f, 0f, -1.72f, 0.24f, -2.20f, -0.02f, -2.42f, -0.36f, -2.52f, -0.36f, -2.52f, 0.24f);
            b.Paint(Black, 0f).Profile(0.31f, 0.05f, -2.70f, 0.74f, -2.84f, 0.70f, -2.84f, -0.62f, -2.70f, -0.64f);
            // angled foregrip
            b.Paint(Black, 0.08f).Profile(0.24f, 0.05f, 2.30f, 0.20f, 3.42f, 0.20f, 3.36f, 0.08f, 3.00f, -0.06f, 2.62f, -0.36f, 2.46f, -0.34f);
            // laser unit on the left of the rail
            b.Paint(Black, 0.4f).Box(-0.27f, 0.72f, 3.55f, 0.16f, 0.18f, 0.66f, 0.03f);
            b.Paint(Beam, 0f, 1f).Lathe(-0.27f, 0.72f, 12, 3.885f, 0.045f, 3.885f, 0f);
            // red-dot sight
            b.Paint(Black, 0.35f);
            b.Profile(0.26f, 0.03f, -0.10f, 0.92f, 0.62f, 0.92f, 0.62f, 1.02f, 0.54f, 1.08f, -0.06f, 1.08f, -0.10f, 1.02f);
            b.Box(0.15f, 1.28f, 0.42f, 0.05f, 0.46f, 0.22f, 0.015f).Box(-0.15f, 1.28f, 0.42f, 0.05f, 0.46f, 0.22f, 0.015f).Box(0, 1.50f, 0.42f, 0.35f, 0.05f, 0.22f, 0.015f);
            b.Paint(Beam, 0f, 1f).Box(0, 1.27f, 0.44f, 0.035f, 0.035f, 0.004f, 0f);
            b.Paint(Bore).Box(0.187f, 0.57f, 0.70f, 0.012f, 0.22f, 0.66f, 0.002f);
            Part("Body", root, b);

            var s = new MeshBuilder();
            s.Paint(Bright, 0.95f).Box(0.188f, 0.57f, 0.78f, 0.03f, 0.15f, 0.44f, 0.01f);
            s.Paint(Black, 0.5f).Box(0, 0.72f, -0.80f, 0.44f, 0.07f, 0.14f, 0.02f); // charging handle
            s.Box(-0.24f, 0.72f, -0.76f, 0.10f, 0.08f, 0.20f, 0.02f);
            rig.Slide = Part("Bolt", root, s);

            var m = new MeshBuilder();
            m.Paint(Polymer, 0.12f);
            m.Profile(0.23f, 0.035f, 0.52f, -0.10f, 1.18f, -0.14f, 1.22f, -0.60f, 1.32f, -1.05f, 1.50f, -1.56f, 0.94f, -1.74f, 0.72f, -1.18f, 0.58f, -0.62f);
            m.Paint(Black, 0.08f);
            m.Profile(0.245f, 0.01f, 0.66f, -0.70f, 1.16f, -0.72f, 1.18f, -0.78f, 0.67f, -0.76f);
            m.Profile(0.245f, 0.01f, 0.72f, -0.95f, 1.23f, -0.97f, 1.25f, -1.03f, 0.74f, -1.01f);
            m.Profile(0.245f, 0.01f, 0.81f, -1.20f, 1.32f, -1.24f, 1.34f, -1.30f, 0.83f, -1.26f);
            m.Profile(0.28f, 0.03f, 0.90f, -1.66f, 1.52f, -1.48f, 1.56f, -1.60f, 0.94f, -1.80f);
            m.Paint(Signal, 0f, 0.4f); Sides(m, 0.118f, -0.54f, 0.90f, 0.06f, 0.20f, 0.008f);
            rig.Magazine = Part("Magazine", root, m);
            rig.Trigger = MakeTrigger(root, 0.03f, 0.20f);
            return rig;
        }

        // ------------------------------------------------------------------ shotgun

        static GunRig Shotgun(Transform parent)
        {
            var root = Node("Shotgun", parent);
            var rig = new GunRig
            {
                Root = root, Cycle = GunRig.Action.Pump, SlideTravel = 0.85f,
                Muzzle = new Vector3(0, 0.62f, 5.72f), Eject = new Vector3(0.24f, 0.46f, 0.70f),
                HandPosition = new Vector3(1.12f, -1.36f, 3.25f), Centre = new Vector3(0, 0.10f, 1.35f), Length = 8.9f,
                ShellColor = ShellRed, FlashSize = 1.6f,
            };

            var b = new MeshBuilder();
            b.Paint(Steel, 0.70f);
            b.Profile(0.40f, 0.075f, -0.72f, 0.02f, 1.46f, 0.02f, 1.62f, 0.14f, 1.62f, 0.72f, 1.48f, 0.82f, -0.28f, 0.82f, -0.80f, 0.60f, -0.80f, 0.14f);
            b.Paint(Bore).Box(0.201f, 0.46f, 0.68f, 0.014f, 0.24f, 0.72f, 0.002f);
            b.Box(0, 0.015f, 0.95f, 0.24f, 0.014f, 0.74f, 0.002f); // loading port
            b.Paint(Bright, 0.9f).Pin(0.20f, -0.36f, 0.045f, 0.42f).Pin(0.20f, 0.18f, 0.045f, 0.42f);
            b.Paint(Black, 0.3f).Rail(0.84f, -0.18f, 1.34f, 0.20f);
            // barrel and magazine tube
            b.Paint(Steel, 0.92f).Lathe(0, 0.62f, 22, 1.58f, 0.18f, 1.86f, 0.18f, 1.90f, 0.145f, 5.60f, 0.135f, 5.60f, 0.155f, 5.72f, 0.155f, 5.72f, 0.115f);
            b.Paint(Bore).Lathe(0, 0.62f, 18, 5.715f, 0.116f, 5.715f, 0f);
            b.Paint(Steel, 0.85f).Lathe(0, 0.29f, 20, 1.58f, 0.125f, 4.86f, 0.125f, 4.88f, 0.15f, 5.10f, 0.15f, 5.14f, 0.11f, 5.14f, 0f);
            b.Paint(Black, 0.5f).Profile(0.34f, 0.04f, 4.52f, 0.14f, 4.72f, 0.14f, 4.72f, 0.80f, 4.52f, 0.80f);
            // heat shield on top of the barrel
            b.Paint(Black, 0.45f);
            for (int i = 0; i < 7; i++) b.Box(0, 0.775f, 2.15f + i * 0.33f, 0.20f, 0.035f, 0.22f, 0.012f);
            b.Paint(Signal, 0f, 1f).Lathe(0, 0.80f, 10, 5.50f, 0f, 5.50f, 0.035f, 5.62f, 0.035f, 5.62f, 0f);
            // walnut stock and grip
            b.Paint(Walnut, 0.16f);
            b.Profile(0.30f, 0.085f, -0.74f, 0.62f, -1.16f, 0.42f, -1.60f, 0.38f, -2.86f, 0.40f, -2.86f, -0.70f, -2.66f, -0.74f, -1.62f, -0.16f, -1.40f, -0.30f, -1.26f, -0.74f, -0.86f, -0.72f, -0.76f, -0.34f, -0.56f, 0.04f);
            b.Paint(new Color(0.20f, 0.10f, 0.045f), 0.1f);
            for (int i = 0; i < 5; i++) Sides(b, 0.151f, -0.18f - i * 0.09f, -0.93f - i * 0.022f, 0.035f, 0.26f, 0.010f);
            b.Paint(Black, 0f).Profile(0.31f, 0.06f, -2.84f, 0.42f, -3.04f, 0.38f, -3.04f, -0.68f, -2.84f, -0.72f);
            TriggerGuard(b, 0.03f, -0.52f, 0.12f, 0.34f);
            // spare shells on the left side
            b.Paint(Black, 0.1f).Box(-0.215f, 0.34f, 0.68f, 0.04f, 0.16f, 0.92f, 0.02f);
            for (int i = 0; i < 5; i++)
            {
                float z = 0.32f + i * 0.18f;
                b.Transform = Matrix4x4.TRS(new Vector3(-0.29f, 0.12f, z), Quaternion.Euler(-90, 0, 0), Vector3.one);
                b.Paint(new Color(0.86f, 0.64f, 0.28f), 0.9f).Lathe(0, 0, 12, 0f, 0f, 0f, 0.085f, 0.03f, 0.085f, 0.03f, 0.075f, 0.14f, 0.075f);
                b.Paint(ShellRed, 0.12f).Lathe(0, 0, 12, 0.14f, 0.074f, 0.50f, 0.074f, 0.53f, 0.05f, 0.53f, 0f);
            }
            b.Transform = Matrix4x4.identity;
            Part("Body", root, b);

            var p = new MeshBuilder();
            p.Paint(Walnut, 0.18f);
            p.Profile(0.48f, 0.12f, 2.06f, 0.10f, 2.20f, 0.02f, 3.86f, 0.02f, 4.02f, 0.12f, 4.02f, 0.44f, 3.88f, 0.52f, 2.18f, 0.52f, 2.06f, 0.44f);
            p.Paint(new Color(0.17f, 0.085f, 0.04f), 0.05f);
            for (int i = 0; i < 9; i++) p.Profile(0.488f, 0.10f, 2.36f + i * 0.165f, 0.01f, 2.43f + i * 0.165f, 0.01f, 2.43f + i * 0.165f, 0.46f, 2.36f + i * 0.165f, 0.46f);
            p.Paint(Steel, 0.85f).Box(0.13f, 0.30f, 1.80f, 0.04f, 0.10f, 0.60f, 0.01f).Box(-0.13f, 0.30f, 1.80f, 0.04f, 0.10f, 0.60f, 0.01f);
            rig.Slide = Part("Pump", root, p);
            rig.Trigger = MakeTrigger(root, 0.03f, -0.18f);
            return rig;
        }

        // ------------------------------------------------------------------ sniper

        static GunRig Sniper(Transform parent)
        {
            var root = Node("Sniper", parent);
            var rig = new GunRig
            {
                Root = root, Cycle = GunRig.Action.Bolt, SlideTravel = 0.70f,
                Muzzle = new Vector3(0, 0.62f, 7.95f), Eject = new Vector3(0.20f, 0.72f, 0.70f),
                HandPosition = new Vector3(1.16f, -1.62f, 3.20f), Centre = new Vector3(0, 0.25f, 2.35f), Length = 11.4f, FlashSize = 1.5f,
            };

            var b = new MeshBuilder();
            // chassis
            b.Paint(Sand, 0.10f);
            b.Profile(0.42f, 0.085f, -0.72f, 0.50f, -0.72f, 0.16f, -0.44f, 0.02f, 0.36f, -0.02f, 0.44f, -0.20f, 1.36f, -0.24f, 1.48f, 0.00f, 3.92f, 0.12f, 4.10f, 0.22f, 4.10f, 0.50f);
            b.Paint(Bore);
            for (int i = 0; i < 4; i++)
            {
                float z = 2.02f + i * 0.48f;
                b.Profile(0.426f, 0f, z, 0.22f, z + 0.28f, 0.23f, z + 0.34f, 0.38f, z + 0.06f, 0.38f);
            }
            b.Paint(Black, 0.4f).Pin(0.28f, -0.50f, 0.05f, 0.44f).Pin(0.28f, 1.66f, 0.05f, 0.44f);
            // action and fluted barrel
            b.Paint(Steel, 0.85f).Lathe(0, 0.62f, 22, -0.92f, 0f, -0.92f, 0.13f, -0.86f, 0.17f, 1.72f, 0.17f, 1.76f, 0.20f, 1.98f, 0.20f, 2.02f, 0.155f, 2.70f, 0.135f, 7.20f, 0.10f);
            b.Paint(Black, 0.5f);
            for (int k = 0; k < 6; k++)
            {
                float a = (k + 0.5f) * Mathf.PI / 3f;
                b.Box(Mathf.Cos(a) * 0.112f, 0.62f + Mathf.Sin(a) * 0.112f, 4.70f, 0.035f, 0.035f, 3.40f, 0.008f);
            }
            b.Paint(Bore).Box(0.15f, 0.72f, 0.66f, 0.10f, 0.12f, 0.78f, 0.004f);
            // muzzle brake
            b.Paint(Black, 0.55f);
            b.Profile(0.36f, 0.05f, 7.16f, 0.46f, 7.95f, 0.46f, 7.95f, 0.78f, 7.16f, 0.78f);
            b.Paint(Bore);
            for (int i = 0; i < 3; i++) b.Profile(0.366f, 0f, 7.30f + i * 0.20f, 0.52f, 7.40f + i * 0.20f, 0.52f, 7.36f + i * 0.20f, 0.72f, 7.26f + i * 0.20f, 0.72f);
            b.Lathe(0, 0.62f, 14, 7.952f, 0.085f, 7.952f, 0f);
            // skeleton stock with cheek rest
            b.Paint(Sand, 0.10f);
            b.Profile(0.26f, 0.05f, -0.70f, 0.48f, -0.70f, 0.20f, -2.96f, 0.16f, -2.96f, 0.44f);
            b.Profile(0.24f, 0.05f, -2.98f, 0.20f, -2.98f, -0.86f, -2.70f, -0.90f, -2.62f, -0.50f, -1.60f, -0.02f, -1.40f, 0.20f, -1.72f, 0.20f, -2.58f, -0.26f, -2.68f, 0.20f);
            b.Paint(Black, 0.06f);
            b.Profile(0.32f, 0.09f, -1.10f, 0.40f, -2.50f, 0.38f, -2.44f, 0.72f, -1.20f, 0.72f);
            b.Profile(0.32f, 0.05f, -2.96f, 0.50f, -3.14f, 0.46f, -3.14f, -0.84f, -2.96f, -0.88f);
            // grip
            b.Profile(0.28f, 0.07f, -0.46f, 0.08f, 0.04f, 0.02f, 0.00f, -0.22f, -0.12f, -0.62f, -0.22f, -1.06f, -0.70f, -1.10f, -0.66f, -0.72f, -0.56f, -0.30f);
            TriggerGuard(b, 0.02f, -0.02f, 0.44f, 0.32f);
            // scope
            b.Paint(Black, 0.42f);
            b.Lathe(0, 1.20f, 26, -0.98f, 0.20f, -0.98f, 0.255f, -0.60f, 0.255f, -0.52f, 0.235f, -0.30f, 0.165f, 1.55f, 0.165f, 1.95f, 0.29f, 2.55f, 0.30f, 2.62f, 0.30f, 2.62f, 0.25f, 2.50f, 0.25f);
            b.Paint(Lens, 0.9f, 0.25f).Lathe(0, 1.20f, 22, 2.52f, 0.25f, 2.52f, 0f);
            b.Lathe(0, 1.20f, 22, -0.95f, 0f, -0.95f, 0.205f);
            b.Paint(Signal, 0f, 0.35f).Lathe(0, 1.20f, 26, 2.40f, 0.304f, 2.46f, 0.304f);
            b.Paint(Black, 0.3f);
            b.Transform = Matrix4x4.TRS(new Vector3(0, 1.20f, 0.62f), Quaternion.Euler(-90, 0, 0), Vector3.one);
            b.Lathe(0, 0, 14, 0.10f, 0.12f, 0.24f, 0.12f, 0.25f, 0.105f, 0.34f, 0.105f, 0.34f, 0f);
            b.Transform = Matrix4x4.TRS(new Vector3(0, 1.20f, 0.62f), Quaternion.Euler(0, -90, 0), Vector3.one);
            b.Lathe(0, 0, 14, 0.10f, 0.12f, 0.24f, 0.12f, 0.25f, 0.105f, 0.32f, 0.105f, 0.32f, 0f);
            b.Transform = Matrix4x4.identity;
            b.Paint(Steel, 0.6f);
            b.Box(0, 0.98f, 0.05f, 0.24f, 0.36f, 0.20f, 0.03f).Box(0, 0.98f, 1.22f, 0.24f, 0.36f, 0.20f, 0.03f);
            b.Paint(Black, 0.35f).Rail(0.81f, -0.45f, 1.70f, 0.22f);
            // folded bipod
            b.Paint(Black, 0.45f).Box(0, 0.10f, 3.78f, 0.34f, 0.14f, 0.24f, 0.03f);
            b.Lathe(0.13f, 0.00f, 10, 1.95f, 0f, 1.95f, 0.06f, 2.15f, 0.06f, 2.16f, 0.04f, 3.80f, 0.04f);
            b.Lathe(-0.13f, 0.00f, 10, 1.95f, 0f, 1.95f, 0.06f, 2.15f, 0.06f, 2.16f, 0.04f, 3.80f, 0.04f);
            Part("Body", root, b);

            // bolt: turns around the action's axis, then slides back
            var pivot = new Vector3(0, 0.62f, -0.40f);
            var s = At(pivot);
            s.Paint(Bright, 0.95f).Lathe(0, 0.62f, 16, -1.10f, 0f, -1.10f, 0.09f, -0.60f, 0.11f, 0.90f, 0.11f);
            s.Transform = Matrix4x4.Translate(-pivot) * Matrix4x4.TRS(new Vector3(0, 0.62f, -0.30f), Quaternion.Euler(0, 90, 0) * Quaternion.Euler(28, 0, 0), Vector3.one);
            s.Lathe(0, 0, 12, 0.10f, 0.045f, 0.46f, 0.038f);
            s.Paint(Black, 0.3f).Lathe(0, 0, 14, 0.42f, 0f, 0.44f, 0.06f, 0.52f, 0.095f, 0.62f, 0.095f, 0.70f, 0.055f, 0.71f, 0f);
            rig.Slide = Part("Bolt", root, s, pivot);

            var m = new MeshBuilder();
            m.Paint(Black, 0.25f).Profile(0.26f, 0.035f, 0.50f, -0.10f, 1.30f, -0.12f, 1.34f, -0.66f, 0.56f, -0.70f);
            m.Profile(0.29f, 0.03f, 0.52f, -0.68f, 1.38f, -0.64f, 1.38f, -0.74f, 0.52f, -0.78f);
            m.Paint(Signal, 0f, 0.3f); Sides(m, 0.132f, -0.44f, 0.92f, 0.05f, 0.34f, 0.008f);
            rig.Magazine = Part("Magazine", root, m);
            rig.Trigger = MakeTrigger(root, 0.03f, 0.18f);
            return rig;
        }
    }
}
