using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Waiting room: both players and their Ready state. The camera runs so players can test their aim.</summary>
    public class LobbyUI : UIScreen
    {
        class Card { public Image Plate, Edge, StateIcon; public Text Name, State; public RawImage Gun; }

        readonly Card[] cards = new Card[Rules.MaxPlayers];
        Text info, status;
        Button readyButton;
        bool ready;
        string localIp = "";

        public override bool UsesCamera => true;

        public override void Build()
        {
            var shade = UIFactory.Image(Root, "Shade", new Color(0.04f, 0.05f, 0.06f, 0.62f));
            UIFactory.Stretch(shade.rectTransform);
            UIFactory.Header(Page, "Lobby", () => UI.EndSession());

            var settings = UIFactory.Plate(Page, "Settings", UIFactory.Raised, true);
            UIFactory.Place(settings.rectTransform, new Vector2(1, 1), new Vector2(-56, -44), new Vector2(104, 92));
            UIFactory.Clickable(settings, () => UI.Show<SettingsUI>());
            UIFactory.Icon(settings.transform, Art.Gear, 56, UIFactory.TextColor);

            info = UIFactory.Readable(UIFactory.Text(Page, "", 34, TextAnchor.MiddleRight));
            UIFactory.Place(info.rectTransform, new Vector2(1, 1), new Vector2(-196, -44), new Vector2(1200, 92));

            for (int i = 0; i < cards.Length; i++) cards[i] = BuildCard(i);
            var vs = UIFactory.Title(Page, "vs", 60, TextAnchor.MiddleCenter, UIFactory.Dim);
            UIFactory.Place(vs.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(160, 100));

            status = UIFactory.Readable(UIFactory.Text(Page, "", 36));
            UIFactory.Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 226), new Vector2(1700, 60));
            readyButton = UIFactory.Button(Page, "Ready", ToggleReady, UIFactory.Look.Primary, 58);
            UIFactory.Place((RectTransform)readyButton.transform, new Vector2(0.5f, 0f), new Vector2(0, 64), new Vector2(560, 136));
        }

        Card BuildCard(int i)
        {
            var c = new Card();
            c.Plate = UIFactory.Plate(Page, "Player", UIFactory.Surface);
            var rt = c.Plate.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(i == 0 ? 1 : 0, 0.5f);
            rt.anchoredPosition = new Vector2(i == 0 ? -90 : 90, 50);
            rt.sizeDelta = new Vector2(740, 380);
            c.Edge = UIFactory.PlateLine(rt, UIFactory.Good);

            c.Gun = UIFactory.GunIcon(rt, 0, new Color(1, 1, 1, 0.9f));
            UIFactory.Place(c.Gun.rectTransform, new Vector2(1, 1), new Vector2(-44, -48), new Vector2(384, 132));
            c.Name = UIFactory.Title(rt, "", 62);
            UIFactory.Place(c.Name.rectTransform, new Vector2(0, 0), new Vector2(48, 96), new Vector2(640, 84));
            c.StateIcon = UIFactory.Icon(rt, Art.Check, 40, UIFactory.Good);
            UIFactory.Place(c.StateIcon.rectTransform, new Vector2(0, 0), new Vector2(48, 44), new Vector2(40, 40));
            c.State = UIFactory.Text(rt, "", 34, TextAnchor.MiddleLeft);
            UIFactory.Place(c.State.rectTransform, new Vector2(0, 0), new Vector2(48, 38), new Vector2(640, 52));
            return c;
        }

        public override void OnShow()
        {
            var me = Game.Match.Local;
            ready = me != null && me.Ready;
            localIp = LanDiscovery.LocalIp();
        }

        void ToggleReady()
        {
            ready = !ready;
            Game.Match.SetReady(ready);
        }

        void Update()
        {
            var m = Game.Match;
            Game.Overlay.Crosshair = new Vector2(Screen.width, Screen.height) * 0.5f;
            info.text = Game.Conn.IsHost ? $"You are the host. Your IP address: <color={UIFactory.Hex(UIFactory.Accent)}>{localIp}</color>" : "Connected to the host";

            Fill(cards[0], m.Local, true);
            Fill(cards[1], m.Opponent, false);

            var me = m.Local;
            if (me != null) ready = me.Ready;
            // Once you are ready the big yellow button steps back and becomes the way to undo it.
            var label = UIFactory.Label(readyButton);
            label.text = ready ? "Not ready" : "Ready";
            label.color = ready ? UIFactory.TextColor : UIFactory.Ink;
            ((Image)readyButton.targetGraphic).color = ready ? UIFactory.Raised : UIFactory.Accent;

            bool full = m.Players.Count >= Rules.MaxPlayers;
            status.color = UIFactory.TextColor;
            status.text = !full ? (Game.Conn.IsHost ? "Ask the other player to tap Join game." : "Waiting for players...")
                : ready ? "Waiting for the other player to be ready." : "Tap Ready when you are both in position.";
            string problem = !Game.Detector.Ready && !Game.Detector.Loading ? Game.Detector.Status : Game.Feed.Status;
            if (problem.Length > 0)
            {
                status.text = problem;
                status.color = UIFactory.Accent;
            }
        }

        void Fill(Card c, PlayerState p, bool local)
        {
            bool here = p != null, isReady = here && p.Ready;
            c.Name.text = here ? p.Name : "Open slot";
            c.Name.color = here ? UIFactory.TextColor : UIFactory.Dim;
            c.State.text = !here ? "Waiting for a player" : isReady ? "Ready" : local ? "You, not ready yet" : "Not ready yet";
            c.State.color = isReady ? UIFactory.Good : UIFactory.Dim;
            c.StateIcon.enabled = isReady;
            c.State.rectTransform.anchoredPosition = new Vector2(isReady ? 104 : 48, 38);
            c.Edge.enabled = isReady;
            c.Gun.enabled = here;
            if (here) c.Gun.texture = Game.Guns.Icon(p.Weapon);
        }
    }
}
