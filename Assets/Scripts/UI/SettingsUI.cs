using System;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Sound options (master/effects/music volume, mute), vibration, hit sounds and detection boxes.</summary>
    public class SettingsUI : UIScreen
    {
        Slider master, sfx, music;
        Text masterValue, sfxValue, musicValue;
        Switch mute, vibrate, hitSound, boxes;

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.5f, 0.6f);
            UIFactory.Header(Page, "Settings", () => UI.Back());

            var sound = Section("Sound", 0f, 0.5f, 84, 20);
            master = SliderRow(sound, "Overall volume", SoundSettings.Master, v => SoundSettings.Master = v, out masterValue);
            sfx = SliderRow(sound, "Weapons and effects", SoundSettings.Sfx, v => { SoundSettings.Sfx = v; Preview(); }, out sfxValue);
            music = SliderRow(sound, "Music", SoundSettings.Music, v => SoundSettings.Music = v, out musicValue);
            mute = ToggleRow(sound, "Mute everything", () => SoundSettings.Mute = !SoundSettings.Mute);

            var play = Section("In a match", 0.5f, 1f, 20, 84);
            hitSound = ToggleRow(play, "Sound when you hit", () => SoundSettings.HitMarkerSound = !SoundSettings.HitMarkerSound);
            vibrate = ToggleRow(play, "Vibration", () =>
            {
                SoundSettings.Vibration = !SoundSettings.Vibration;
                Haptics.Vibrate(60);
            });
            boxes = ToggleRow(play, "Frame people in view", () => SoundSettings.ShowBoxes = !SoundSettings.ShowBoxes);

            var licences = UIFactory.Button(play.parent, "Licences and source code", () => UI.Show<LicenceUI>(), UIFactory.Look.Quiet, 38);
            UIFactory.Place((RectTransform)licences.transform, new Vector2(0, 0), new Vector2(52, 44), new Vector2(620, 100));
        }

        RectTransform Section(string title, float from, float to, float padLeft, float padRight)
        {
            var card = UIFactory.Plate(Page, title, UIFactory.Surface);
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(from, 0);
            rt.anchorMax = new Vector2(to, 1);
            rt.offsetMin = new Vector2(padLeft, 70);
            rt.offsetMax = new Vector2(-padRight, -190);
            var col = UIFactory.Stretch(UIFactory.Rect("Rows", rt), 52, 40, 52, 40);
            UIFactory.VList(col, 24).childAlignment = TextAnchor.UpperLeft;
            UIFactory.Size(UIFactory.Title(col, title, 50, TextAnchor.UpperLeft), 74);
            return col;
        }

        float nextPreview;

        void Preview()
        {
            if (Time.unscaledTime < nextPreview) return;
            nextPreview = Time.unscaledTime + 0.3f;
            AudioManager.Play("fire_pistol");
        }

        Slider SliderRow(Transform parent, string label, float value, Action<float> onChange, out Text valueText)
        {
            var row = UIFactory.Rect(label, parent);
            UIFactory.Size(row, 128);
            var name = UIFactory.Text(row, label, 36, TextAnchor.UpperLeft);
            UIFactory.Stretch(name.rectTransform);
            var number = valueText = UIFactory.Title(row, "", 38, TextAnchor.UpperRight, UIFactory.Dim);
            UIFactory.Stretch(number.rectTransform);
            var s = UIFactory.Slider(row, value, v => { onChange(v); number.text = Percent(v); });
            var rt = (RectTransform)s.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1, 0);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(0, 76);
            return s;
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        Switch ToggleRow(Transform parent, string label, Action onClick)
        {
            var row = UIFactory.Rect(label, parent);
            UIFactory.Size(row, 92);
            var name = UIFactory.Text(row, label, 36, TextAnchor.MiddleLeft);
            UIFactory.Stretch(name.rectTransform);
            var s = Switch.Create(row, () => { onClick(); Refresh(false); });
            UIFactory.Place((RectTransform)s.transform, new Vector2(1, 0.5f), Vector2.zero, new Vector2(124, 64));
            return s;
        }

        public override void OnShow()
        {
            master.SetValueWithoutNotify(SoundSettings.Master);
            sfx.SetValueWithoutNotify(SoundSettings.Sfx);
            music.SetValueWithoutNotify(SoundSettings.Music);
            masterValue.text = Percent(SoundSettings.Master);
            sfxValue.text = Percent(SoundSettings.Sfx);
            musicValue.text = Percent(SoundSettings.Music);
            Refresh(true);
        }

        void Refresh(bool instant)
        {
            mute.Set(SoundSettings.Mute, instant);
            hitSound.Set(SoundSettings.HitMarkerSound, instant);
            vibrate.Set(SoundSettings.Vibration, instant);
            boxes.Set(SoundSettings.ShowBoxes, instant);
        }
    }
}
