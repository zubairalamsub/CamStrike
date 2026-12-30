using System;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Writes one line of speed figures to the log every 5 seconds. Off unless asked for:
    /// on a phone "adb shell am start -n &lt;activity&gt; --ez perf true", on a PC "-perf".
    /// </summary>
    public class PerfLog : MonoBehaviour
    {
        readonly float[] frames = new float[4096];
        int count, collections;
        float since;
        long memory, allocated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Wanted()) return;
            var go = new GameObject("PerfLog");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfLog>();
        }

        static bool Wanted()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                return intent.Call<bool>("getBooleanExtra", "perf", false);
            }
            catch (Exception) { return false; }
#else
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-perf") >= 0;
#endif
        }

        void OnEnable() { memory = GC.GetTotalMemory(false); collections = GC.CollectionCount(0); }

        void Update()
        {
            if (count < frames.Length) frames[count++] = Time.unscaledDeltaTime * 1000f;
            long now = GC.GetTotalMemory(false);
            if (now > memory) allocated += now - memory;
            memory = now;
            since += Time.unscaledDeltaTime;
            if (since < 5f || count < 10) return;

            Array.Sort(frames, 0, count);
            float sum = 0f;
            int late = 0;
            for (int i = 0; i < count; i++) { sum += frames[i]; if (frames[i] > 25f) late++; }
            var ui = GameRoot.Instance != null ? GameRoot.Instance.UI : null;
            Debug.Log($"[Perf] {(ui != null && ui.Current != null ? ui.Current.GetType().Name : "?")} {Screen.width}x{Screen.height} " +
                      $"fps {count / since:0.0}  avg {sum / count:0.00} ms  p95 {frames[(int)(count * 0.95f)]:0.00}  p99 {frames[(int)(count * 0.99f)]:0.00}  worst {frames[count - 1]:0.0}  " +
                      $"frames over 25 ms {late}/{count}  garbage {allocated / since / 1048576f:0.00} MB/s  collections {GC.CollectionCount(0) - collections}");
            count = 0;
            since = 0f;
            allocated = 0;
            collections = GC.CollectionCount(0);
        }
    }
}
