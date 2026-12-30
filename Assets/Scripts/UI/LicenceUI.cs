using UnityEngine;

namespace CamStrike
{
    /// <summary>Who made the game and its parts, under which licences, and where the source code is.</summary>
    public class LicenceUI : UIScreen
    {
        const string Source = "https://github.com/zubairalamsub/CamStrike";

        static readonly (string title, string text)[] Parts =
        {
            ("CamStrike", "Copyright (C) 2026 Zubair Alam. Free software under the GNU AGPL, version 3. You may share and change it under that licence. It comes with no warranty."),
            ("Finding people", "YOLOv8n model by Ultralytics, GNU AGPL, version 3. Changed to use a smaller picture."),
            ("Fonts", "Oswald (C) 2011-2012 Vernon Adams. Inter (C) 2016 The Inter Project Authors. SIL Open Font License 1.1."),
        };

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.5f, 0.6f);
            UIFactory.Header(Page, "Licences", () => UI.Show<SettingsUI>());

            var list = UIFactory.Rect("Parts", Page);
            list.anchorMin = Vector2.zero;
            list.anchorMax = Vector2.one;
            list.offsetMin = new Vector2(192, 220);
            list.offsetMax = new Vector2(-192, -200);
            UIFactory.VList(list, 32).childAlignment = TextAnchor.UpperLeft;
            foreach (var (title, text) in Parts)
            {
                var row = UIFactory.Rect(title, list);
                UIFactory.Size(row, 176);
                UIFactory.Stretch(UIFactory.Title(row, title, 46, TextAnchor.UpperLeft).rectTransform);
                UIFactory.Stretch(UIFactory.Text(row, text, 34, TextAnchor.UpperLeft, UIFactory.Dim).rectTransform, 0, 0, 0, 72);
            }

            var version = UIFactory.Text(Page, "Version " + Application.version, 30, TextAnchor.MiddleLeft, UIFactory.Dim);
            UIFactory.Place(version.rectTransform, new Vector2(0, 0), new Vector2(192, 70), new Vector2(500, 112));
            var code = UIFactory.Button(Page, "Source code", () => Application.OpenURL(Source), UIFactory.Look.Normal, 42);
            UIFactory.Place((RectTransform)code.transform, new Vector2(1, 0), new Vector2(-84, 70), new Vector2(400, 112));
            var full = UIFactory.Button(Page, "Full licence", () => Application.OpenURL(Source + "/blob/main/LICENSE"), UIFactory.Look.Quiet, 42);
            UIFactory.Place((RectTransform)full.transform, new Vector2(1, 0), new Vector2(-508, 70), new Vector2(400, 112));
        }
    }
}
