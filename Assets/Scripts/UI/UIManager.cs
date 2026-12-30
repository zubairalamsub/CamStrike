using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>Base for each full-screen page (menu, lobby, HUD...). Pages build their widgets in code.</summary>
    public abstract class UIScreen : MonoBehaviour
    {
        protected static GameRoot Game => GameRoot.Instance;
        protected static UIManager UI => GameRoot.Instance.UI;
        public RectTransform Root => (RectTransform)transform;

        RectTransform page;
        /// <summary>Notch-safe area for content. Create full-screen backgrounds on Root before first using this.</summary>
        protected RectTransform Page
        {
            get
            {
                if (page != null) return page;
                page = UIFactory.Rect("Page", Root);
                page.gameObject.AddComponent<SafeArea>();
                return page;
            }
        }

        /// <summary>Camera feed visible (and person detection running) while this page is shown.</summary>
        public virtual bool UsesCamera => false;

        public abstract void Build();
        public virtual void OnShow() { }
        public virtual void OnHide() { }
    }

    /// <summary>Switches pages, follows the match phase while in a game, and shows short messages.</summary>
    public class UIManager : MonoBehaviour
    {
        static GameRoot Game => GameRoot.Instance;

        public Canvas Canvas { get; private set; }

        readonly Dictionary<Type, UIScreen> screens = new Dictionary<Type, UIScreen>();
        UIScreen current;
        Text toast;
        Image toastPlate;
        CanvasGroup fade;
        float toastUntil;
        bool safetyAccepted;

        /// <summary>True between Host/Join/Practice and Leave.</summary>
        public bool InSession { get; private set; }
        public UIScreen Current => current;

        public void Init(Canvas canvas)
        {
            Canvas = canvas;
            Add<MainMenuUI>();
            Add<SafetyUI>();
            Add<JoinUI>();
            Add<LobbyUI>();
            Add<HudUI>();
            Add<ResultsUI>();
            Add<SettingsUI>();
            Add<LicenceUI>();
            Add<LoadoutUI>();

            toastPlate = UIFactory.Plate(canvas.transform, "Toast", new Color(0.055f, 0.067f, 0.078f, 0.94f));
            UIFactory.Place(toastPlate.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 56), new Vector2(900, 96));
            toast = UIFactory.Text(toastPlate.transform, "", 34);
            UIFactory.Stretch(toast.rectTransform, 40, 0, 40, 0);
            toast.horizontalOverflow = HorizontalWrapMode.Overflow;
            toastPlate.gameObject.SetActive(false);

            Game.Match.StateChanged += OnMatchState;
            Game.Conn.ConnectionLost += OnConnectionLost;

            Show<MainMenuUI>();
        }

        T Add<T>() where T : UIScreen
        {
            var rt = UIFactory.Rect(typeof(T).Name, Canvas.transform);
            UIFactory.Stretch(rt);
            var s = rt.gameObject.AddComponent<T>();
            s.Build();
            rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.SetActive(false);
            screens[typeof(T)] = s;
            return s;
        }

        public T Get<T>() where T : UIScreen => (T)screens[typeof(T)];

        public void Show<T>() where T : UIScreen => Show(screens[typeof(T)]);

        void Show(UIScreen next)
        {
            if (current == next) return;
            if (current != null)
            {
                current.OnHide();
                current.gameObject.SetActive(false);
            }
            current = next;
            current.gameObject.SetActive(true);
            current.transform.SetAsLastSibling();
            toastPlate.transform.SetAsLastSibling();
            fade = current.GetComponent<CanvasGroup>();
            fade.alpha = 0f;

            if (current.UsesCamera) Game.Feed.StartCamera();
            else Game.Feed.StopCamera();
            Game.Detector.Active = current.UsesCamera;
            AudioManager.PlayMusic(!(current is HudUI));
            Game.Guns.Hide(); // pages that show a weapon turn it back on
            current.OnShow();
        }

        public void Toast(string message, float seconds = 3f)
        {
            toast.text = message;
            toastPlate.rectTransform.sizeDelta = new Vector2(Mathf.Min(1800f, toast.preferredWidth + 110f), 96);
            toastPlate.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + seconds;
        }

        void Update()
        {
            if (toastPlate.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastPlate.gameObject.SetActive(false);
            if (fade != null && fade.alpha < 1f) fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, Time.deltaTime * 7f);
        }

        /// <summary>Shows the safety notice once per launch, then continues.</summary>
        public void WithSafety(Action next)
        {
            if (safetyAccepted) { next(); return; }
            Get<SafetyUI>().Continue = () =>
            {
                safetyAccepted = true;
                next();
            };
            Show<SafetyUI>();
        }

        public void BeginSession()
        {
            InSession = true;
            Route();
        }

        public void EndSession(string message = null)
        {
            InSession = false;
            Game.Match.Leave();
            Game.Discovery.StopAll();
            Show<MainMenuUI>();
            if (!string.IsNullOrEmpty(message)) Toast(message, 4f);
        }

        /// <summary>Back from Settings/Loadout: to the game if one is running, else the main menu.</summary>
        public void Back()
        {
            if (InSession) Route(force: true);
            else Show<MainMenuUI>();
        }

        void OnMatchState()
        {
            if (!InSession) return;
            if (current is SettingsUI || current is LicenceUI) return; // stay in settings; Back() returns to the right page
            Route();
        }

        void Route(bool force = false)
        {
            var m = Game.Match;
            bool connected = m.Practice || Game.Conn.IsHost || m.Players.Count > 0;
            if (!connected)
            {
                if (force) Show<JoinUI>();
                return; // still connecting, JoinUI shows progress
            }
            switch (m.Phase)
            {
                case MatchPhase.Lobby: Show<LobbyUI>(); break;
                case MatchPhase.Countdown:
                case MatchPhase.Playing: Show<HudUI>(); break;
                case MatchPhase.Results: Show<ResultsUI>(); break;
            }
        }

        void OnConnectionLost(string reason)
        {
            if (!InSession) return;
            EndSession(reason);
        }
    }
}
