using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>End of match: who won, the numbers for both players, and a rematch.</summary>
    public class ResultsUI : UIScreen
    {
        static readonly string[] Heads = { "Kills", "Deaths", "Accuracy", "Headshots" };
        const float FirstColumn = 0.415f, ColumnStep = 0.1425f;

        class Row { public Image Plate; public Text Name; public Text[] Cells; }

        Text title, reason, waiting;
        readonly List<Row> rows = new List<Row>();
        Button rematch;

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.5f, 0.75f);

            title = UIFactory.Title(Page, "", 170);
            UIFactory.Place(title.rectTransform, new Vector2(0, 1), new Vector2(84, -44), new Vector2(1400, 220));
            reason = UIFactory.Text(Page, "", 36, TextAnchor.MiddleLeft, UIFactory.Dim);
            UIFactory.Place(reason.rectTransform, new Vector2(0, 1), new Vector2(92, -266), new Vector2(1600, 56));

            var table = UIFactory.Rect("Table", Page);
            table.anchorMin = new Vector2(0, 1);
            table.anchorMax = new Vector2(1, 1);
            table.offsetMin = new Vector2(84, -790);
            table.offsetMax = new Vector2(-84, -360);
            for (int i = 0; i < Heads.Length; i++)
                Cell(UIFactory.Text(table, Heads[i], 30, TextAnchor.MiddleRight, UIFactory.Dim), i, 1f, -48, 48);
            for (int r = 0; r < Rules.MaxPlayers; r++)
            {
                var row = new Row { Plate = UIFactory.Plate(table, "Row", UIFactory.Surface), Cells = new Text[Heads.Length] };
                var rt = row.Plate.rectTransform;
                rt.anchorMin = new Vector2(0, 1);
                rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(0, -216 - r * 176);
                rt.offsetMax = new Vector2(0, -60 - r * 176);
                row.Name = UIFactory.Title(rt, "", 58);
                UIFactory.Stretch(row.Name.rectTransform, 48, 0, 0, 4);
                for (int i = 0; i < Heads.Length; i++)
                {
                    row.Cells[i] = UIFactory.Title(rt, "", i == 0 ? 84 : 58, TextAnchor.MiddleRight);
                    Cell(row.Cells[i], i, 0.5f, -78, 156);
                }
                rows.Add(row);
            }

            rematch = UIFactory.Button(Page, "Rematch", () => Game.Match.Rematch(), UIFactory.Look.Primary, 54);
            UIFactory.Place((RectTransform)rematch.transform, new Vector2(1, 0), new Vector2(-84, 70), new Vector2(460, 128));
            var menu = UIFactory.Button(Page, "Main menu", () => UI.EndSession(), UIFactory.Look.Quiet, 44);
            UIFactory.Place((RectTransform)menu.transform, new Vector2(0, 0), new Vector2(84, 70), new Vector2(380, 128));
            waiting = UIFactory.Text(Page, "Waiting for the host to start a rematch", 34, TextAnchor.MiddleRight, UIFactory.Dim);
            UIFactory.Place(waiting.rectTransform, new Vector2(1, 0), new Vector2(-84, 70), new Vector2(900, 128));
        }

        static void Cell(Text t, int column, float anchorY, float y, float height)
        {
            var rt = t.rectTransform;
            float x = FirstColumn + ColumnStep * column;
            rt.anchorMin = new Vector2(x, anchorY);
            rt.anchorMax = new Vector2(x + ColumnStep - 0.02f, anchorY);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(0, y);
            rt.sizeDelta = new Vector2(0, height);
        }

        public override void OnShow()
        {
            var m = Game.Match;
            bool tie = m.WinnerId == ulong.MaxValue;
            bool won = !tie && m.WinnerId == m.LocalId;
            title.text = tie ? "Draw" : won ? "You won" : "You lost";
            title.color = won ? UIFactory.Accent : UIFactory.TextColor;
            reason.text = m.EndReason;
            AudioManager.Play(won || tie ? "win" : "lose");

            bool host = Game.Conn.IsHost || m.Practice;
            rematch.gameObject.SetActive(host);
            waiting.gameObject.SetActive(!host);
        }

        void Update()
        {
            var m = Game.Match;
            var order = m.Players.OrderByDescending(p => p.Kills).ToList();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                r.Plate.gameObject.SetActive(i < order.Count);
                if (i >= order.Count) continue;
                var p = order[i];
                bool winner = p.Id == m.WinnerId;
                r.Plate.color = winner ? UIFactory.Accent : UIFactory.Surface;
                var ink = winner ? UIFactory.Ink : UIFactory.TextColor;
                r.Name.text = p.Name + (p.Id == m.LocalId ? "  <size=36>(you)</size>" : "");
                r.Name.color = ink;
                r.Cells[0].text = p.Kills.ToString();
                r.Cells[1].text = p.Deaths.ToString();
                r.Cells[2].text = Mathf.RoundToInt(p.Accuracy * 100f) + "%";
                r.Cells[3].text = p.Headshots.ToString();
                foreach (var c in r.Cells) c.color = ink;
            }
        }
    }
}
