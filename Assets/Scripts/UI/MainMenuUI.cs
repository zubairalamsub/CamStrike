using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    public class MainMenuUI : UIScreen
    {
        InputField nameField;
        Text status;
        Text gunName;

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.70f, 0.56f);
            UIFactory.GunPicture(Root);

            var title = UIFactory.Title(Page, $"CAM<color={UIFactory.Hex(UIFactory.Accent)}>STRIKE</color>", 148);
            UIFactory.Place(title.rectTransform, new Vector2(0, 1), new Vector2(84, -52), new Vector2(900, 190));
            var sub = UIFactory.Text(Page, "Your phone is the weapon. The room is the map.", 32, TextAnchor.MiddleLeft, UIFactory.Dim);
            UIFactory.Place(sub.rectTransform, new Vector2(0, 1), new Vector2(90, -246), new Vector2(900, 48));

            var col = UIFactory.Rect("Menu", Page);
            UIFactory.Place(col, new Vector2(0, 0), new Vector2(84, 70), new Vector2(640, 660));
            UIFactory.VList(col, 20).childAlignment = TextAnchor.LowerLeft;

            var nameLabel = UIFactory.Text(col, "Your name", 28, TextAnchor.LowerLeft, UIFactory.Dim);
            UIFactory.Size(nameLabel, 36);
            nameField = UIFactory.Input(col, SoundSettings.PlayerName, "Type a name");
            UIFactory.Size(nameField, 88);
            nameField.characterLimit = 16;
            nameField.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) SoundSettings.PlayerName = v.Trim(); });

            UIFactory.Size(UIFactory.Button(col, "Host game", OnHost, UIFactory.Look.Primary, 54), 128);
            UIFactory.Size(UIFactory.Button(col, "Join game", OnJoin, UIFactory.Look.Normal, 54), 128);
            var row = UIFactory.Rect("Row", col);
            UIFactory.HList(row, 20);
            UIFactory.Size(row, 100).GetComponent<LayoutElement>().flexibleHeight = 0;
            UIFactory.Button(row, "Practice alone", OnPractice, UIFactory.Look.Quiet, 38);
            UIFactory.Button(row, "Settings", () => UI.Show<SettingsUI>(), UIFactory.Look.Quiet, 38);

            // The weapon you start with, under the 3D model. Tap to change it.
            var gun = UIFactory.Button(Page, "Change weapon", () => UI.Show<LoadoutUI>(), UIFactory.Look.Normal, 38);
            UIFactory.Place((RectTransform)gun.transform, new Vector2(1, 0), new Vector2(-84, 70), new Vector2(340, 100));
            gunName = UIFactory.Title(Page, "", 76, TextAnchor.MiddleRight);
            UIFactory.Place(gunName.rectTransform, new Vector2(1, 0), new Vector2(-456, 66), new Vector2(700, 108));

            status = UIFactory.Text(Page, "", 28, TextAnchor.UpperRight, UIFactory.Danger);
            UIFactory.Place(status.rectTransform, new Vector2(1, 1), new Vector2(-84, -60), new Vector2(1100, 80));
        }

        public override void OnShow()
        {
            nameField.text = SoundSettings.PlayerName;
            int w = SoundSettings.StartWeapon;
            gunName.text = Game.Library.Get(w).displayName;
            Game.Guns.Showcase(w, new Vector2(0.67f, 0.56f), 0.47f);
        }

        void Update()
        {
            status.text = Game.Detector.Status;
            status.color = Game.Detector.Loading ? UIFactory.Dim : UIFactory.Danger;
        }

        void SaveName()
        {
            if (!string.IsNullOrWhiteSpace(nameField.text)) SoundSettings.PlayerName = nameField.text.Trim();
        }

        void OnHost()
        {
            SaveName();
            UI.WithSafety(() =>
            {
                if (!Game.Match.HostGame())
                {
                    UI.Show<MainMenuUI>();
                    UI.Toast("Could not start hosting. Is another app using port " + Rules.GamePort + "?");
                    return;
                }
                Game.Discovery.StartAdvertising(SoundSettings.PlayerName);
                UI.BeginSession();
            });
        }

        void OnJoin()
        {
            SaveName();
            UI.WithSafety(() => UI.Show<JoinUI>());
        }

        void OnPractice()
        {
            SaveName();
            UI.WithSafety(() =>
            {
                Game.Match.StartPractice();
                Game.Weapons.ResetAll(SoundSettings.StartWeapon);
                UI.BeginSession();
            });
        }
    }
}
