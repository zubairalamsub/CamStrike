using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CamStrike
{
    /// <summary>Plays sound effects and music, using the volumes from <see cref="SoundSettings"/>.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        /// <summary>One sound can have several takes (name_1, name_2...) so that repeats never sound identical.</summary>
        class Takes { public AudioClip[] Clips; public int Last = -1; }

        const int VoiceCount = 20;
        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        readonly float[] voiceVolume = new float[VoiceCount];
        int nextVoice;
        AudioSource music;
        AudioSource heartbeat;
        readonly Dictionary<string, Takes> takes = new Dictionary<string, Takes>();

#if UNITY_STANDALONE
        /// <summary>For the trailer recorder: clip name, volume, pitch, delay in seconds.</summary>
        public static System.Action<string, float, float, float> Played;
#endif

        void Awake()
        {
            Instance = this;
            // Every sound gets a voice of its own: a shot rings out in full under the next one, at its own pitch.
            for (int i = 0; i < VoiceCount; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
            }
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            heartbeat = gameObject.AddComponent<AudioSource>();
            heartbeat.loop = true;
            heartbeat.playOnAwake = false;
            SoundSettings.Changed += Apply;
            Apply();
            StartCoroutine(Preload());
        }

        /// <summary>Loads the sounds a match needs, one per frame, so no shot ever waits for its file.</summary>
        IEnumerator Preload()
        {
            string[] names =
            {
                "click", "fire_pistol", "fire_shotgun", "fire_rifle", "fire_sniper", "mag_out", "mag_in", "rack", "shell_in", "pump", "bolt",
                "empty", "switch", "casing", "hull", "hit", "headshot", "damage", "glass", "kill", "death", "beep", "go", "heartbeat",
            };
            foreach (var n in names) { Load(n); yield return null; }
        }

        void OnDestroy() => SoundSettings.Changed -= Apply;

        void Apply()
        {
            for (int i = 0; i < VoiceCount; i++) voices[i].volume = SoundSettings.SfxVolume * voiceVolume[i];
            heartbeat.volume = SoundSettings.SfxVolume * 0.8f;
            music.volume = SoundSettings.MusicVolume;
        }

        /// <summary>Resources/Sounds/&lt;name&gt;, or its takes &lt;name&gt;_1, &lt;name&gt;_2 ...</summary>
        Takes Load(string name)
        {
            if (takes.TryGetValue(name, out var t)) return t;
            var found = new List<AudioClip>();
            var single = Resources.Load<AudioClip>("Sounds/" + name);
            if (single != null) found.Add(single);
            else
                for (int i = 1; ; i++)
                {
                    var c = Resources.Load<AudioClip>($"Sounds/{name}_{i}");
                    if (c == null) break;
                    found.Add(c);
                }
            if (found.Count == 0) Debug.LogWarning("[Audio] No sound called " + name);
            t = new Takes { Clips = found.ToArray() };
            takes[name] = t;
            return t;
        }

        AudioClip Next(string name)
        {
            var t = Load(name);
            int n = t.Clips.Length;
            if (n == 0) return null;
            // Any take but the one just heard.
            t.Last = n == 1 ? 0 : t.Last < 0 ? Random.Range(0, n) : (t.Last + Random.Range(1, n)) % n;
            return t.Clips[t.Last];
        }

        public static void Play(string name, float volume = 1f, float pitchJitter = 0f) => PlayLater(name, 0f, volume, pitchJitter);

        public static void PlayLater(string name, float delay, float volume = 1f, float pitchJitter = 0f)
        {
            if (Instance == null || string.IsNullOrEmpty(name) || SoundSettings.SfxVolume <= 0f) return;
            var clip = Instance.Next(name);
            if (clip == null) return;
            var v = Instance.FreeVoice(volume);
            v.clip = clip;
            v.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            v.volume = SoundSettings.SfxVolume * volume;
            if (delay > 0f) v.PlayDelayed(delay); else v.Play();
#if UNITY_STANDALONE
            Played?.Invoke(clip.name, volume, v.pitch, delay);
#endif
        }

        /// <summary>A silent voice if there is one, otherwise the one that has been going longest.</summary>
        AudioSource FreeVoice(float volume)
        {
            int pick = nextVoice;
            for (int k = 0; k < VoiceCount; k++)
            {
                int i = (nextVoice + k) % VoiceCount;
                if (!voices[i].isPlaying) { pick = i; break; }
            }
            nextVoice = (pick + 1) % VoiceCount;
            voiceVolume[pick] = volume;
            return voices[pick];
        }

        public static void PlayMusic(bool on)
        {
            if (Instance == null) return;
            var m = Instance.music;
            if (on && !m.isPlaying) { if (m.clip == null) m.clip = Instance.Next("music"); m.Play(); }
            else if (!on && m.isPlaying) m.Stop();
        }

        public static void Heartbeat(bool on)
        {
            if (Instance == null) return;
            var h = Instance.heartbeat;
            if (on && !h.isPlaying) { if (h.clip == null) h.clip = Instance.Next("heartbeat"); h.Play(); }
            else if (!on && h.isPlaying) h.Stop();
        }
    }
}
