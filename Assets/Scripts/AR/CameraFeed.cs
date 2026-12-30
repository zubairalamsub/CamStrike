using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace CamStrike
{
    /// <summary>
    /// Shows the rear camera full-screen (like looking through the phone) and converts between
    /// screen pixels and "upright image" coordinates (0..1, origin bottom-left) for hit checks.
    /// Also does the sniper's digital zoom and the screen shake. In the editor it uses the laptop webcam.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class CameraFeed : MonoBehaviour
    {
        public RawImage view;

        WebCamTexture cam;
        float zoom = 1f;
        float targetZoom = 1f;
        Vector2 shake;
        float shakeAmount;

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>Picture used instead of a real camera by the screen preview on a PC.</summary>
        public static Texture TestPicture;
        /// <summary>When the test picture last changed; negative = every frame.</summary>
        public static float TestPictureTime = -1f;
        public Texture Texture => TestPicture != null ? TestPicture : cam;
        public bool IsReady => TestPicture != null || CameraRunning;
#else
        public Texture Texture => cam;
        public bool IsReady => CameraRunning;
#endif
        bool CameraRunning => cam != null && cam.isPlaying && cam.width > 100;
        public string Status { get; private set; } = "Camera off";
        public float Zoom => zoom;
        /// <summary>When the picture on screen arrived from the camera (unscaled time). Cameras give about 30 a second, the screen shows 60.</summary>
        public float PictureTime { get; private set; }
        /// <summary>A new picture arrived this frame.</summary>
        public bool NewPicture { get; private set; }

        /// <summary>Camera rotation needed to make the picture upright (0/90/180/270).</summary>
        public int Rotation => cam == null ? 0 : ((Mathf.RoundToInt(cam.videoRotationAngle / 90f) * 90) % 360 + 360) % 360;
        public bool Mirrored => cam != null && cam.videoVerticallyMirrored;

        public void StartCamera()
        {
#if UNITY_STANDALONE || UNITY_EDITOR
            if (TestPicture != null)
            {
                Status = "";
                view.texture = TestPicture;
                view.enabled = true;
                view.rectTransform.sizeDelta = UprightSize() * DisplayScale();
                return;
            }
#endif
            if (cam != null && cam.isPlaying) return;
            StopAllCoroutines();
            StartCoroutine(StartRoutine());
        }

        public void StopCamera()
        {
            StopAllCoroutines();
            if (cam != null) cam.Stop();
            Status = "Camera off";
            if (view != null) view.enabled = false;
        }

        IEnumerator StartRoutine()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                Status = "Waiting for camera permission...";
                Permission.RequestUserPermission(Permission.Camera);
                float t = 0f;
                while (!Permission.HasUserAuthorizedPermission(Permission.Camera) && t < 30f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                {
                    Status = "Camera permission denied. Allow it in Android Settings > Apps > CamStrike.";
                    yield break;
                }
            }
#else
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
#endif
            var devices = WebCamTexture.devices;
            if (devices.Length == 0)
            {
                Status = "No camera found.";
                yield break;
            }

            // Prefer the back camera: you aim with the phone like a gun.
            string device = devices[0].name;
            foreach (var d in devices)
                if (!d.isFrontFacing) { device = d.name; break; }

            if (cam == null || cam.deviceName != device)
                cam = new WebCamTexture(device, 1280, 720, 30);
            cam.Play();
            Status = "Starting camera...";

            float wait = 0f;
            while (cam.width <= 100 && wait < 5f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Status = IsReady ? "" : "Camera did not start.";
            if (view != null)
            {
                view.texture = cam;
                view.enabled = IsReady;
            }
        }

        public void SetZoom(float z) => targetZoom = Mathf.Max(1f, z);

        /// <summary>0 = normal colours, 1 = grey: set by the HUD while you are badly hurt or out.</summary>
        public float Drain { get; set; }

        float drain, jolt;
        Material hurt;
        static readonly int SplitId = Shader.PropertyToID("_Split"), DrainId = Shader.PropertyToID("_Drain");

        /// <summary>You were hit: the colours of the picture jump apart for a moment (0..1).</summary>
        public void Jolt(float strength) => jolt = Mathf.Max(jolt, strength);

        void UpdateHurt()
        {
            if (view == null) return;
            drain = Mathf.MoveTowards(drain, Drain, Time.unscaledDeltaTime * 1.6f);
            jolt = Mathf.MoveTowards(jolt, 0f, Time.unscaledDeltaTime * 2.6f);
            if (drain <= 0f && jolt <= 0f)
            {
                if (hurt != null && view.material == hurt) view.material = null;
                return;
            }
            if (hurt == null) hurt = new Material(Resources.Load<Shader>("Shaders/CamStrikeHurt"));
            hurt.SetFloat(SplitId, jolt * jolt * 0.022f * (Random.value < 0.25f ? -0.6f : 1f));
            hurt.SetFloat(DrainId, drain * 0.85f);
            if (view.material != hurt) view.material = hurt;
        }

        public void Shake(float pixels) => shakeAmount = Mathf.Max(shakeAmount, pixels);

        void Update()
        {
            float arrived = cam != null && cam.isPlaying && cam.didUpdateThisFrame ? Time.unscaledTime : PictureTime;
#if UNITY_STANDALONE || UNITY_EDITOR
            if (TestPicture != null) arrived = TestPictureTime < 0f ? Time.unscaledTime : TestPictureTime;
#endif
            NewPicture = arrived != PictureTime;
            PictureTime = arrived;

            UpdateHurt();
            zoom = Mathf.Lerp(zoom, targetZoom, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(zoom - targetZoom) < 0.01f) zoom = targetZoom;

            shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, 120f * Time.unscaledDeltaTime);
            shake = shakeAmount > 0.1f ? Random.insideUnitCircle * shakeAmount : Vector2.zero;

#if UNITY_STANDALONE || UNITY_EDITOR
            if (TestPicture != null)
            {
                view.rectTransform.sizeDelta = UprightSize() * DisplayScale();
                view.rectTransform.anchoredPosition = shake;
                return;
            }
#endif
            if (!IsReady || view == null) return;
            view.enabled = true;
            var rt = view.rectTransform;
            view.uvRect = Mirrored ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
            float scale = DisplayScale();
            rt.sizeDelta = new Vector2(cam.width * scale, cam.height * scale);
            rt.localEulerAngles = new Vector3(0, 0, -Rotation);
            rt.anchoredPosition = shake;
        }

        Vector2 UprightSize()
        {
            if (cam == null) return new Vector2(16, 9);
            return Rotation % 180 == 0 ? new Vector2(cam.width, cam.height) : new Vector2(cam.height, cam.width);
        }

        /// <summary>Pixels per camera pixel: fill the screen (crop the overflow) times the zoom.</summary>
        float DisplayScale()
        {
            var u = UprightSize();
            // A little larger while shaking, so the edge of the picture never shows.
            return Mathf.Max((Screen.width + 2f * shakeAmount) / u.x, (Screen.height + 2f * shakeAmount) / u.y) * zoom;
        }

        public bool Sideways => Rotation % 180 != 0;
        /// <summary>Width / height of the upright picture.</summary>
        public float Aspect { get { var u = UprightSize(); return u.x / u.y; } }

        /// <summary>Part of the picture worth searching for people: all of it, or what the scope shows (plus a margin).</summary>
        public Rect SearchArea()
        {
            if (targetZoom <= 1.05f || Sideways) return new Rect(0, 0, 1, 1);
            float size = Mathf.Min(1f, 1.2f / targetZoom);
            return new Rect((1f - size) * 0.5f, (1f - size) * 0.5f, size, size);
        }

        /// <summary>
        /// Shrinks an area of the camera picture into <paramref name="target"/>, the right way up. A picture that is
        /// turned a quarter (rare: the game is locked to landscape) is copied as it is; see <see cref="PictureToUpright"/>.
        /// </summary>
        public void CopyUpright(RenderTexture target, Rect area)
        {
            bool half = Rotation == 180;
            bool flipX = half && !Sideways, flipY = !Sideways && Mirrored != half;
            var scale = new Vector2(flipX ? -area.width : area.width, flipY ? -area.height : area.height);
            var offset = new Vector2(flipX ? 1f - area.x : area.x, flipY ? 1f - area.y : area.y);
            Graphics.Blit(Texture, target, scale, offset);
        }

        /// <summary>Position in the picture <see cref="CopyUpright"/> makes (0..1, origin bottom-left) to upright image coords.</summary>
        public Vector2 PictureToUpright(Vector2 p) => Sideways ? TextureToUpright(p) : p;

        /// <summary>Camera texture UV (origin bottom-left, as the model sees it) to upright image coords.</summary>
        public Vector2 TextureToUpright(Vector2 uv)
        {
            if (Mirrored) uv.y = 1f - uv.y;
            switch (Rotation)
            {
                case 90: return new Vector2(uv.y, 1f - uv.x);
                case 180: return new Vector2(1f - uv.x, 1f - uv.y);
                case 270: return new Vector2(1f - uv.y, uv.x);
                default: return uv;
            }
        }

        /// <summary>Upright image coords to screen pixels (origin bottom-left).</summary>
        public Vector2 UprightToScreen(Vector2 n)
        {
            var size = UprightSize() * DisplayScale();
            var center = new Vector2(Screen.width, Screen.height) * 0.5f + shake;
            return center + new Vector2((n.x - 0.5f) * size.x, (n.y - 0.5f) * size.y);
        }

        /// <summary>Screen pixels to upright image coords.</summary>
        public Vector2 ScreenToUpright(Vector2 p)
        {
            var size = UprightSize() * DisplayScale();
            var center = new Vector2(Screen.width, Screen.height) * 0.5f + shake;
            return new Vector2((p.x - center.x) / size.x + 0.5f, (p.y - center.y) / size.y + 0.5f);
        }

        void OnDestroy()
        {
            if (cam != null) cam.Stop();
        }
    }
}
