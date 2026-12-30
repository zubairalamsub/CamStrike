using System;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// The gun in your hands: trigger, fire rate, ammo, reload, recoil, spread and the sniper scope.
    /// Each shot is checked against the people the camera sees and reported to the host.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        CameraFeed feed;
        MatchManager match;
        WeaponLibrary library;
        HitResolver resolver;

        int current;
        int[] ammo;
        bool triggerHeld;
        bool triggerPressed;
        float nextFire;
        float reloadEnd;
        Vector2 recoil;

        public event Action<WeaponData> Fired;
        /// <summary>Instant local feedback before the host confirms: zone and pellets that hit.</summary>
        public event Action<HitZone, int> LocalHit;
        /// <summary>Each bullet or pellet that lands on someone: screen point, zone, first of this shot, pellets per shot.</summary>
        public event Action<Vector2, HitZone, bool, int> Struck;
        public event Action StateChanged;

        public WeaponData Current => library.Get(current);
        public int CurrentIndex => current;
        public int Ammo => ammo[current];
        public int AmmoOf(int index) => ammo[index];
        public bool Reloading { get; private set; }
        public float ReloadProgress => Reloading ? 1f - Mathf.Clamp01((reloadEnd - Time.time) / Current.reloadTime) : 1f;
        public bool Scoped { get; private set; }
        public Vector2 Crosshair => new Vector2(Screen.width, Screen.height) * 0.5f + recoil;
        /// <summary>Spread circle radius in screen pixels for the current weapon and scope state.</summary>
        public float SpreadPixels => Current.spread * Screen.height * (Scoped ? Current.scopedSpreadMultiplier : 1f);

        bool CanShoot => match != null && match.Phase == MatchPhase.Playing && match.Local != null && match.Local.Alive;

        public void Init(WeaponLibrary lib, CameraFeed cameraFeed, PersonDetector detector, MatchManager matchManager)
        {
            library = lib;
            feed = cameraFeed;
            match = matchManager;
            resolver = new HitResolver(cameraFeed, detector);
            ammo = new int[lib.Count];
            ResetAll(SoundSettings.StartWeapon);
            match.EventReceived += OnGameEvent;
        }

        void OnDestroy()
        {
            if (match != null) match.EventReceived -= OnGameEvent;
        }

        void OnGameEvent(GameEvent e)
        {
            // Fresh magazines after respawn or at the start of a match.
            if (e.Type == GameEventType.MatchStart || (e.Type == GameEventType.Respawn && e.Victim == match.LocalId))
                ResetAll(current);
            if (e.Type == GameEventType.Kill && e.Victim == match.LocalId)
                SetScope(false);
        }

        public void ResetAll(int weapon)
        {
            for (int i = 0; i < ammo.Length; i++) ammo[i] = library.Get(i).magazine;
            current = Mathf.Clamp(weapon, 0, library.Count - 1);
            Reloading = false;
            triggerHeld = triggerPressed = false;
            recoil = Vector2.zero;
            SetScope(false);
            StateChanged?.Invoke();
        }

        public void TriggerDown()
        {
            triggerHeld = true;
            triggerPressed = true;
        }

        public void TriggerUp() => triggerHeld = false;

        public void Select(int index)
        {
            index = Mathf.Clamp(index, 0, library.Count - 1);
            if (index == current) return;
            current = index;
            Reloading = false;
            SetScope(false);
            nextFire = Time.time + 0.25f;
            AudioManager.Play("switch");
            match.SetWeapon(index);
            if (ammo[current] == 0) Reload();
            StateChanged?.Invoke();
        }

        public void Reload()
        {
            if (Reloading || ammo[current] >= Current.magazine) return;
            Reloading = true;
            reloadEnd = Time.time + Current.reloadTime;
            SetScope(false);
            StateChanged?.Invoke();
        }

        public void ToggleScope() => SetScope(!Scoped);

        public void SetScope(bool on)
        {
            if (on && (!Current.canScope || Reloading || !CanShoot)) on = false;
            if (Scoped == on) return;
            Scoped = on;
            if (feed != null) feed.SetZoom(on ? Current.scopeZoom : 1f);
            AudioManager.Play("click", 0.6f);
            StateChanged?.Invoke();
        }

        void Update()
        {
            if (ammo == null) return;
            float dt = Time.deltaTime;
            recoil *= Mathf.Exp(-Current.recoilRecovery * dt);

            if (Reloading && Time.time >= reloadEnd)
            {
                Reloading = false;
                ammo[current] = Current.magazine;
                StateChanged?.Invoke();
            }

            if (!CanShoot)
            {
                triggerPressed = false;
                if (Scoped) SetScope(false);
                return;
            }

            if (triggerPressed || (triggerHeld && Current.automatic)) TryFire();
            triggerPressed = false;
        }

        void TryFire()
        {
            if (Reloading || Time.time < nextFire) return;
            var w = Current;
            if (ammo[current] <= 0)
            {
                nextFire = Time.time + 0.25f;
                AudioManager.Play("empty");
                Reload();
                return;
            }

            ammo[current]--;
            nextFire = Time.time + 1f / w.fireRate;

            // Each pellet lands somewhere inside the spread circle around the crosshair.
            int pellets = Mathf.Max(1, w.pellets);
            int body = 0, head = 0;
            var aim = Crosshair;
            float radius = SpreadPixels;
            for (int i = 0; i < pellets; i++)
            {
                var point = aim + UnityEngine.Random.insideUnitCircle * radius;
                var zone = resolver.Test(point);
                if (zone == HitZone.None) continue;
                Struck?.Invoke(point, zone, head + body == 0, pellets);
                if (zone == HitZone.Head) head++; else body++;
            }

            match.Fire(current, body, head);

            // Feel: sound, kick, shake, buzz.
            AudioManager.Play(w.fireSound, 0.78f, 0.025f);
            float kick = w.recoil * Screen.height * (Scoped ? 0.5f : 1f);
            recoil += new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f) * kick, kick);
            recoil = Vector2.ClampMagnitude(recoil, Screen.height * 0.15f);
            feed.Shake(w.shake);
            Haptics.Vibrate(w.vibrateMs);
            Fired?.Invoke(w);

            if (body + head > 0)
                LocalHit?.Invoke(head > 0 ? HitZone.Head : HitZone.Body, body + head);

            if (ammo[current] == 0) Reload();
            StateChanged?.Invoke();
        }
    }
}
