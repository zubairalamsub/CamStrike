using System;
using UnityEngine;

namespace CamStrike
{
    /// <summary>One-time notice before playing: this game is played by pointing a phone at a real person.</summary>
    public class SafetyUI : UIScreen
    {
        public Action Continue;

        static readonly string[] Rules =
        {
            "Play only with people who agreed to play.",
            "Pick an open, safe space and watch where you walk.",
            "Aim only at the other player, never at strangers.",
            "Stay away from roads, stairs, water and crowds.",
            "Use only the phone. No props that look like real guns.",
        };

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.5f, 0.6f);
            UIFactory.Header(Page, "Before you play", () => UI.Show<MainMenuUI>());

            var list = UIFactory.Rect("Rules", Page);
            UIFactory.Place(list, new Vector2(0, 1), new Vector2(192, -200), new Vector2(1500, 600));
            UIFactory.VList(list, 28).childAlignment = TextAnchor.UpperLeft;
            foreach (var rule in Rules)
            {
                var row = UIFactory.Rect("Rule", list);
                UIFactory.Size(row, 84);
                var mark = UIFactory.Plate(row, "Mark", UIFactory.Raised, small: true);
                UIFactory.Place(mark.rectTransform, new Vector2(0, 0.5f), Vector2.zero, new Vector2(68, 68));
                UIFactory.Icon(mark.transform, Art.Check, 42, UIFactory.Accent);
                var t = UIFactory.Text(row, rule, 42, TextAnchor.MiddleLeft);
                UIFactory.Stretch(t.rectTransform, 104, 0, 0, 0);
            }

            var go = UIFactory.Button(Page, "I understand", () =>
            {
                var next = Continue;
                Continue = null;
                next?.Invoke();
            }, UIFactory.Look.Primary, 54);
            UIFactory.Place((RectTransform)go.transform, new Vector2(1, 0), new Vector2(-84, 70), new Vector2(520, 128));
        }
    }
}
