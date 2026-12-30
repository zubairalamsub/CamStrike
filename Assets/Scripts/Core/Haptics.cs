using UnityEngine;

namespace CamStrike
{
    /// <summary>Short phone vibrations (Android vibrator service; falls back to Unity's long buzz).</summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool failed;
#endif

        public static void Vibrate(int ms)
        {
            if (!SoundSettings.Vibration || ms <= 0) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (failed) { if (ms >= 200) Handheld.Vibrate(); return; }
            try
            {
                if (vibrator == null)
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                vibrator.Call("vibrate", (long)ms);
            }
            catch
            {
                failed = true;
                Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (ms >= 60) Handheld.Vibrate();
#endif
        }
        // Note: the Handheld.Vibrate() reference above also makes Unity add the VIBRATE permission to the Android build.
    }
}
