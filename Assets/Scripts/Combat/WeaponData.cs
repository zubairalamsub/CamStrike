using UnityEngine;

namespace CamStrike
{
    /// <summary>One weapon's stats. Edit the assets in Assets/Resources/Weapons to rebalance without touching code.</summary>
    [CreateAssetMenu(menuName = "CamStrike/Weapon", fileName = "Weapon")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Pistol";
        public int order;
        public Color color = new Color(0.9f, 0.9f, 0.9f);

        [Header("Damage")]
        [Tooltip("Damage per pellet that lands on the body.")]
        public float damage = 25f;
        [Tooltip("Damage multiplier for pellets that land in the head zone.")]
        public float headshotMultiplier = 2f;
        [Tooltip("Pellets per shot (shotgun > 1).")]
        public int pellets = 1;

        [Header("Handling")]
        [Tooltip("Shots per second.")]
        public float fireRate = 4f;
        [Tooltip("Hold the trigger to keep firing.")]
        public bool automatic;
        public int magazine = 12;
        public float reloadTime = 1.2f;
        [Tooltip("Spread circle radius as a fraction of screen height.")]
        public float spread = 0.01f;
        [Tooltip("How far the crosshair kicks up per shot, as a fraction of screen height.")]
        public float recoil = 0.01f;
        [Tooltip("How fast the crosshair settles back, per second.")]
        public float recoilRecovery = 6f;

        [Header("Scope")]
        public bool canScope;
        public float scopeZoom = 3f;
        [Tooltip("Spread multiplier while scoped (sniper is accurate only when scoped).")]
        public float scopedSpreadMultiplier = 0.05f;

        [Header("Feel")]
        public string fireSound = "fire_pistol";
        public float shake = 6f;
        public int vibrateMs = 25;

        public static WeaponData Create(string name, int order, float dmg, int pellets, float rate, bool auto, int mag,
            float reload, float spread, float recoil, string sound, float shake, int vibrate, Color color,
            bool scope = false, float zoom = 1f, float scopedSpread = 1f)
        {
            var w = CreateInstance<WeaponData>();
            w.name = name;
            w.displayName = name;
            w.order = order;
            w.damage = dmg;
            w.pellets = pellets;
            w.fireRate = rate;
            w.automatic = auto;
            w.magazine = mag;
            w.reloadTime = reload;
            w.spread = spread;
            w.recoil = recoil;
            w.fireSound = sound;
            w.shake = shake;
            w.vibrateMs = vibrate;
            w.color = color;
            w.canScope = scope;
            w.scopeZoom = zoom;
            w.scopedSpreadMultiplier = scopedSpread;
            return w;
        }

        /// <summary>The four starting weapons from the design (also used by the editor setup to create the assets).</summary>
        public static WeaponData[] Defaults() => new[]
        {
            Create("Pistol", 0, 25f, 1, 4f, false, 12, 1.2f, 0.012f, 0.025f, "fire_pistol", 6f, 25, new Color(0.85f, 0.85f, 0.9f)),
            Create("Shotgun", 1, 10f, 8, 1.2f, false, 6, 2.5f, 0.09f, 0.06f, "fire_shotgun", 16f, 60, new Color(0.95f, 0.6f, 0.3f)),
            Create("Rifle", 2, 12f, 1, 10f, true, 30, 2.0f, 0.02f, 0.012f, "fire_rifle", 4f, 15, new Color(0.5f, 0.85f, 0.5f)),
            Create("Sniper", 3, 90f, 1, 0.7f, false, 5, 3.0f, 0.08f, 0.08f, "fire_sniper", 20f, 80, new Color(0.5f, 0.7f, 1f), true, 3f, 0.05f),
        };
    }
}
