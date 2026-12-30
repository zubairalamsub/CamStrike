using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Lists games found on this Wi-Fi/hotspot, with manual IP entry as a fallback.</summary>
    public class JoinUI : UIScreen
    {
        RectTransform list;
        Text status;
        InputField ipField;
        readonly List<Button> hostButtons = new List<Button>();
        float nextRefresh;
        bool connecting;
        float connectStarted;

        public override void Build()
        {
            UIFactory.Backdrop(Root, 0.3f, 0.5f);
            UIFactory.Header(Page, "Join a game", Cancel);

            // Left: games found on this network.
            var left = Column(0f, 0.58f, 84, 30);
            status = UIFactory.Text(left, "", 32, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Place(status.rectTransform, new Vector2(0, 1), new Vector2(0, -186), new Vector2(1150, 80));
            list = UIFactory.Rect("Hosts", left);
            UIFactory.Stretch(list, 0, 60, 0, 280);
            UIFactory.VList(list, 18).childAlignment = TextAnchor.UpperLeft;

            // Right: type the address by hand.
            var right = Column(0.58f, 1f, 30, 84);
            var card = UIFactory.Plate(right, "Manual", UIFactory.Surface);
            UIFactory.Stretch(card.rectTransform, 0, 0, 0, 0);
            card.rectTransform.anchorMin = new Vector2(0, 1);
            card.rectTransform.offsetMin = new Vector2(0, -760);
            card.rectTransform.offsetMax = new Vector2(0, -186);
            var inner = UIFactory.Stretch(UIFactory.Rect("Inner", card.transform), 48, 44, 48, 40);
            UIFactory.VList(inner, 22).childAlignment = TextAnchor.UpperLeft;
            UIFactory.Size(UIFactory.Title(inner, "Game not listed?", 46), 62);
            UIFactory.Size(UIFactory.Text(inner, "Type the IP address shown in the host's lobby. Both phones need the same Wi-Fi, or one phone's hotspot.", 30, TextAnchor.UpperLeft, UIFactory.Dim), 130);
            ipField = UIFactory.Input(inner, PlayerPrefs.GetString("cs.lastip", ""), "192.168.43.1");
            UIFactory.Size(ipField, 92);
            UIFactory.Size(UIFactory.Button(inner, "Connect", () => Connect(ipField.text.Trim(), Rules.GamePort), UIFactory.Look.Normal, 44), 108);
        }

        RectTransform Column(float from, float to, float padLeft, float padRight)
        {
            var rt = UIFactory.Rect("Column", Page);
            rt.anchorMin = new Vector2(from, 0);
            rt.anchorMax = new Vector2(to, 1);
            rt.offsetMin = new Vector2(padLeft, 0);
            rt.offsetMax = new Vector2(-padRight, 0);
            return rt;
        }

        public override void OnShow()
        {
            connecting = false;
            status.text = "Searching for games...";
            Game.Discovery.StartListening();
            Rebuild();
        }

        public override void OnHide()
        {
            if (!connecting) Game.Discovery.StopAll();
        }

        void Update()
        {
            if (connecting)
            {
                int dots = 1 + (int)(Time.unscaledTime * 2) % 3;
                status.text = "Connecting" + new string('.', dots) + $"  {Time.unscaledTime - connectStarted:0} s";
                return;
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.5f;
            Rebuild();
        }

        void Rebuild()
        {
            var hosts = Game.Discovery.Hosts.ToList();
            while (hostButtons.Count < hosts.Count)
            {
                var b = UIFactory.Button(list, "", null, UIFactory.Look.Primary, 46);
                var l = UIFactory.Label(b);
                l.alignment = TextAnchor.MiddleLeft;
                UIFactory.Stretch(l.rectTransform, 40, 0, 40, 4);
                UIFactory.Size(b, 124);
                hostButtons.Add(b);
            }
            for (int i = 0; i < hostButtons.Count; i++)
            {
                var b = hostButtons[i];
                bool on = i < hosts.Count;
                b.gameObject.SetActive(on);
                if (!on) continue;
                var host = hosts[i];
                UIFactory.Label(b).text = $"{host.Name}'s game   <size=32>{host.Address}</size>";
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => Connect(host.Address, host.Port));
            }
            if (!connecting)
                status.text = hosts.Count == 0
                    ? (Game.Discovery.IsListening ? "Searching this Wi-Fi. Ask the other player to tap Host game." : "Can't search on this network. Type the host's IP address instead.")
                    : "Tap a game to join.";
        }

        void Connect(string ip, ushort port)
        {
            if (string.IsNullOrEmpty(ip)) { UI.Toast("Type the IP shown on the host's lobby screen."); return; }
            if (!System.Net.IPAddress.TryParse(ip, out _)) { UI.Toast("That doesn't look like an IP address."); return; }
            PlayerPrefs.SetString("cs.lastip", ip);
            Game.Discovery.StopAll();
            if (!Game.Match.JoinGame(ip, port))
            {
                UI.Toast("Could not start connecting.");
                return;
            }
            connecting = true;
            connectStarted = Time.unscaledTime;
            UI.BeginSession(); // moves to the lobby as soon as the host's first update arrives
        }

        void Cancel()
        {
            if (connecting) { connecting = false; UI.EndSession(); return; }
            Game.Discovery.StopAll();
            UI.Show<MainMenuUI>();
        }
    }
}
