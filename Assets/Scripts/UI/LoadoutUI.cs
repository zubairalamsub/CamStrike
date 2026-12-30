using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>
    /// Pick the weapon you start with: the 3D model (turn it with a finger), its numbers compared with the
    /// other weapons, and a strip to switch between them. You can still change weapon during a match.
    /// </summary>
    public class LoadoutUI : UIScreen
    {
        class Slot { public Image Plate; public RawImage Icon; public Text Name; }
        class Bar { public RectTransform Fill; public Text Value; public float Shown, Target; }

        readonly List<Slot> slots = new List<Slot>();
        readonly Bar[] bars = new Bar[5];
        Text title, note;

        static readonly string[] Notes =
        {
            "Quick and accurate. Every shot goes where you point.",
            "Eight pellets in a wide circle. Get close and fill the circle.",
            "Hold to keep firing. Short bursts keep it on target.",
            "One shot is almost a knockout. Use the scope: it is wild without it.",
        };

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.35f, 0.58f);
            UIFactory.GunPicture(Root);
            var drag = UIFactory.Image(Root, "Drag", Color.clear, true);
            UIFactory.Stretch(drag.rectTransform);
            drag.gameObject.AddComponent<DragArea>().Moved += d => Game.Guns.Drag(d);

            UIFactory.Header(Page, "Weapons", () => UI.Back());

            // Right: name and numbers.
            var card = UIFactory.Plate(Page, "Stats", UIFactory.Surface);
            UIFactory.Place(card.rectTransform, new Vector2(1, 1), new Vector2(-84, -44), new Vector2(760, 740));
            var col = UIFactory.Stretch(UIFactory.Rect("Col", card.transform), 52, 30, 52, 36);
            UIFactory.VList(col, 14).childAlignment = TextAnchor.UpperLeft;
            title = UIFactory.Size(UIFactory.Title(col, "", 88), 116);
            note = UIFactory.Size(UIFactory.Text(col, "", 31, TextAnchor.UpperLeft, UIFactory.Dim), 104);
            string[] names = { "Damage", "Fire rate", "Accuracy", "Magazine", "Reload" };
            for (int i = 0; i < names.Length; i++) bars[i] = BuildBar(col, names[i]);

            // Bottom: the four weapons.
            var strip = UIFactory.Rect("Strip", Page);
            strip.anchorMin = Vector2.zero;
            strip.anchorMax = new Vector2(1, 0);
            strip.offsetMin = new Vector2(84, 60);
            strip.offsetMax = new Vector2(-84, 244);
            UIFactory.HList(strip, 24);
            for (int i = 0; i < Game.Library.Count; i++)
            {
                int idx = i;
                var s = new Slot { Plate = UIFactory.Plate(strip, "Weapon", Color.white, true) };
                UIFactory.Clickable(s.Plate, () => Pick(idx), sound: false);
                s.Icon = UIFactory.GunIcon(s.Plate.transform, i, Color.white);
                UIFactory.Place(s.Icon.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(276, 95));
                s.Name = UIFactory.Title(s.Plate.transform, Game.Library.Get(i).displayName, 36, TextAnchor.MiddleCenter);
                UIFactory.Place(s.Name.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(300, 48));
                slots.Add(s);
            }
        }

        Bar BuildBar(Transform parent, string label)
        {
            var row = UIFactory.Rect(label, parent);
            UIFactory.Size(row, 68);
            var name = UIFactory.Text(row, label, 30, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Stretch(name.rectTransform);
            var value = UIFactory.Title(row, "", 36, TextAnchor.UpperRight);
            UIFactory.Stretch(value.rectTransform, 0, 0, 0, -8);
            var track = UIFactory.Image(row, "Track", new Color(1, 1, 1, 0.10f));
            track.rectTransform.anchorMin = Vector2.zero;
            track.rectTransform.anchorMax = new Vector2(1, 0);
            track.rectTransform.offsetMin = new Vector2(0, 4);
            track.rectTransform.offsetMax = new Vector2(0, 14);
            var fill = UIFactory.Image(track.transform, "Fill", UIFactory.Accent);
            UIFactory.Stretch(fill.rectTransform);
            return new Bar { Fill = fill.rectTransform, Value = value };
        }

        public override void OnShow() => Refresh();

        void Pick(int index)
        {
            AudioManager.Play(index == SoundSettings.StartWeapon ? "click" : "rack", 0.8f);
            SoundSettings.StartWeapon = index;
            Refresh();
        }

        void Refresh()
        {
            int sel = Mathf.Clamp(SoundSettings.StartWeapon, 0, Game.Library.Count - 1);
            var w = Game.Library.Get(sel);
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i == sel;
                slots[i].Plate.color = on ? UIFactory.Accent : UIFactory.Surface;
                slots[i].Icon.color = on ? UIFactory.Ink : UIFactory.TextColor;
                slots[i].Name.color = on ? UIFactory.Ink : UIFactory.Dim;
            }
            title.text = w.displayName;
            note.text = sel < Notes.Length ? Notes[sel] : "";

            float dmg = w.damage * Mathf.Max(1, w.pellets);
            float spread = w.canScope ? w.spread * w.scopedSpreadMultiplier : w.spread;
            Set(0, dmg / 100f, w.pellets > 1 ? $"{w.pellets} × {w.damage:0}" : $"{dmg:0}");
            Set(1, Mathf.Sqrt(w.fireRate / 12f), $"{w.fireRate:0.#} per second");
            Set(2, 1f - Mathf.Sqrt(spread / 0.12f), w.canScope ? $"{w.scopeZoom:0}× scope" : spread < 0.015f ? "High" : spread < 0.05f ? "Good" : "Wide");
            Set(3, w.magazine / 32f, $"{w.magazine} {(w.pellets > 1 ? "shells" : "rounds")}");
            Set(4, 1f - w.reloadTime / 4f, $"{w.reloadTime:0.#} s");

            Game.Guns.Showcase(sel, new Vector2(0.33f, 0.58f), 0.47f);
            if (!Game.Match.Practice && !Game.Conn.IsOnline) Game.Weapons.ResetAll(sel);
        }

        void Set(int i, float amount, string text)
        {
            bars[i].Target = Mathf.Clamp(amount, 0.04f, 1f);
            bars[i].Value.text = text;
        }

        void Update()
        {
            foreach (var b in bars)
            {
                b.Shown = Mathf.Lerp(b.Shown, b.Target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                b.Fill.anchorMax = new Vector2(b.Shown, 1);
            }
        }
    }
}
