using System;
using UnityEngine;

namespace CamStrike
{
    /// <summary>Player options saved in PlayerPrefs: sound volumes, mute, vibration and a few display toggles.</summary>
    public static class SoundSettings
    {
        public static event Action Changed;

        public static float Master { get => Get("cs.master", 1f); set => Set("cs.master", value); }
        public static float Sfx { get => Get("cs.sfx", 0.9f); set => Set("cs.sfx", value); }
        public static float Music { get => Get("cs.music", 0.4f); set => Set("cs.music", value); }
        public static bool Mute { get => GetBool("cs.mute", false); set => SetBool("cs.mute", value); }
        public static bool Vibration { get => GetBool("cs.vibrate", true); set => SetBool("cs.vibrate", value); }
        public static bool HitMarkerSound { get => GetBool("cs.hitsound", true); set => SetBool("cs.hitsound", value); }
        public static bool ShowBoxes { get => GetBool("cs.boxes", true); set => SetBool("cs.boxes", value); }

        public static string PlayerName
        {
            get => PlayerPrefs.GetString("cs.name", "Player" + UnityEngine.Random.Range(10, 99));
            set { PlayerPrefs.SetString("cs.name", value); PlayerPrefs.Save(); }
        }

        public static int StartWeapon
        {
            get => PlayerPrefs.GetInt("cs.weapon", 0);
            set { PlayerPrefs.SetInt("cs.weapon", value); PlayerPrefs.Save(); }
        }

        /// <summary>Final volume for sound effects, after master and mute.</summary>
        public static float SfxVolume => Mute ? 0f : Master * Sfx;
        /// <summary>Final volume for music, after master and mute.</summary>
        public static float MusicVolume => Mute ? 0f : Master * Music;

        static float Get(string key, float def) => PlayerPrefs.GetFloat(key, def);
        static bool GetBool(string key, bool def) => PlayerPrefs.GetInt(key, def ? 1 : 0) == 1;

        static void Set(string key, float v)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(v));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void SetBool(string key, bool v)
        {
            PlayerPrefs.SetInt(key, v ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
