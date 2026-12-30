using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CamStrike
{
    /// <summary>
    /// Builds the whole game at start-up: network, match rules, camera, detector, weapon, audio and UI.
    /// It creates itself in any scene, so pressing Play always works.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        public ConnectionManager Conn { get; private set; }
        public MatchManager Match { get; private set; }
        public LanDiscovery Discovery { get; private set; }
        public CameraFeed Feed { get; private set; }
        public PersonDetector Detector { get; private set; }
        public CameraMotion Motion { get; private set; }
        public DetectionOverlay Overlay { get; private set; }
        public WeaponController Weapons { get; private set; }
        public HitFx Hits { get; private set; }
        public WeaponLibrary Library { get; private set; }
        public GunView Guns { get; private set; }
        public UIManager UI { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<GameRoot>() == null)
                new GameObject("CamStrike").AddComponent<GameRoot>();
        }

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;       // a 120 Hz screen must not make the game draw 120 times a second
            QualitySettings.shadows = ShadowQuality.Disable;
            Physics.simulationMode = SimulationMode.Script;   // the game has no physics
            Physics2D.simulationMode = SimulationMode2D.Script;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            Library = new WeaponLibrary();

            // A camera that clears to black; all visuals are UI on top of it.
            if (Camera.main == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                var cam = camGo.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 0;
                DontDestroyOnLoad(camGo);
            }

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(es);
            }

            gameObject.AddComponent<AudioManager>();

            // NetworkManager wants its own root object.
            var netGo = new GameObject("Network");
            DontDestroyOnLoad(netGo);
            Conn = netGo.AddComponent<ConnectionManager>();
            Discovery = gameObject.AddComponent<LanDiscovery>();

            Match = gameObject.AddComponent<MatchManager>();
            Match.Init(Conn, Library);

            // Camera layer: a pixel-exact canvas behind everything.
            var camCanvas = UIFactory.Canvas("CameraCanvas", -10, false);
            camCanvas.transform.SetParent(transform, false);
            camCanvas.GetComponent<GraphicRaycaster>().enabled = false;
            var viewRt = UIFactory.Rect("CameraView", camCanvas.transform);
            viewRt.anchorMin = viewRt.anchorMax = viewRt.pivot = new Vector2(0.5f, 0.5f);
            var view = viewRt.gameObject.AddComponent<RawImage>();
            view.raycastTarget = false;
            view.enabled = false;
            var boxLayer = UIFactory.Stretch(UIFactory.Rect("Boxes", camCanvas.transform));

            Feed = gameObject.AddComponent<CameraFeed>();
            Feed.view = view;

            Detector = gameObject.AddComponent<PersonDetector>();
            Detector.feed = Feed;
            Motion = gameObject.AddComponent<CameraMotion>();
            Motion.feed = Feed;
            Motion.detector = Detector;
            Detector.motion = Motion;

            Overlay = gameObject.AddComponent<DetectionOverlay>();
            Overlay.detector = Detector;
            Overlay.feed = Feed;
            Overlay.layer = boxLayer;

            Hits = HitFx.Create((RectTransform)camCanvas.transform, Feed, Detector);

            Weapons = gameObject.AddComponent<WeaponController>();
            Weapons.Init(Library, Feed, Detector, Match);
            Weapons.Struck += Hits.Strike;

            gameObject.AddComponent<Quality>();

            Guns = gameObject.AddComponent<GunView>();
            Guns.Init(Weapons, Match, Library.Count);

            var uiCanvas = UIFactory.Canvas("UICanvas", 0, true);
            uiCanvas.transform.SetParent(transform, false);
            UI = uiCanvas.gameObject.AddComponent<UIManager>();
            UI.Init(uiCanvas);
        }

        void OnApplicationQuit()
        {
            Discovery?.StopAll();
            Conn?.Shutdown();
        }
    }
}
