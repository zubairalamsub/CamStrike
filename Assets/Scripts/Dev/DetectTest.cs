#if UNITY_STANDALONE
using System.Collections;
using System.IO;
using System.Text;
using Unity.InferenceEngine;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// "-detect &lt;photo of a person&gt;": shows the photo at different sizes (distances) and logs what the detector finds,
    /// with and without the scope. If Resources/Models/yolo640 exists it is compared with that model, speed included.
    /// </summary>
    public class DetectTest : MonoBehaviour
    {
        public string Photo;

        IEnumerator Start()
        {
            while (GameRoot.Instance == null || GameRoot.Instance.UI == null || !GameRoot.Instance.Detector.Ready) yield return null;
            var game = GameRoot.Instance;
            var person = new Texture2D(2, 2);
            person.LoadImage(File.ReadAllBytes(Photo));
            var scene = new RenderTexture(1280, 720, 0);
            CameraFeed.TestPicture = scene;
            game.Feed.StartCamera();
            yield return null;

            var big = Resources.Load<ModelAsset>("Models/yolo640");
            PersonDetector reference = null;
            if (big != null)
            {
                reference = game.gameObject.AddComponent<PersonDetector>();
                reference.modelAsset = big;
                reference.feed = game.Feed;
                while (!reference.Ready) yield return null;
                reference.Active = true;
            }
            game.Detector.Active = true;

            foreach (var zoom in new[] { 1f, 3f })
            {
                game.Feed.SetZoom(zoom);
                foreach (int tall in new[] { 600, 360, 200, 120, 80, 50, 32 })
                {
                    float w = tall * person.width / (float)person.height;
                    // Off centre on purpose, so a mirrored or upside-down result shows up.
                    float room = zoom > 1f ? 0.12f : 0.6f;
                    float x = 640 - w / 2 + (640 - w / 2) * room * 0.5f, y = 360 - tall / 2f - (360 - tall / 2f) * room * 0.6f;
                    var old = RenderTexture.active;
                    RenderTexture.active = scene;
                    GL.Clear(true, true, new Color(0.45f, 0.47f, 0.44f));
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0, 1280, 0, 720);
                    Graphics.DrawTexture(new Rect(x, y + tall, w, -tall), person);
                    GL.PopMatrix();
                    RenderTexture.active = old;
                    yield return new WaitForSeconds(0.9f);
                    var truth = new Rect(x / 1280f, y / 720f, w / 1280f, tall / 720f);
                    Debug.Log($"[Detect] zoom {zoom} height {tall,3}  now {Text(game.Detector, truth)}   640 model {(reference != null ? Text(reference, truth) : "-")}");
                }
            }
            game.Detector.Active = false;
            if (reference != null) reference.Active = false;
            yield return new WaitForSeconds(0.5f);

            Time3("now", Resources.Load<ModelAsset>("Models/yolo"));
            if (big != null) Time3("640 model", big);
            Application.Quit();
        }

        static string Text(PersonDetector d, Rect truth)
        {
            var s = new StringBuilder();
            foreach (var p in d.People)
            {
                var r = p.Rect;
                float ix = Mathf.Max(0, Mathf.Min(r.xMax, truth.xMax) - Mathf.Max(r.xMin, truth.xMin)), iy = Mathf.Max(0, Mathf.Min(r.yMax, truth.yMax) - Mathf.Max(r.yMin, truth.yMin));
                s.Append($"{p.Score:0.00} overlap {ix * iy / (r.width * r.height + truth.width * truth.height - ix * iy):0.00}; ");
            }
            return s.Length == 0 ? "nobody" : s.ToString();
        }

        static void Time3(string name, ModelAsset asset)
        {
            var model = ModelLoader.Load(asset);
            using var worker = new Worker(model, BackendType.GPUCompute);
            using var input = new Tensor<float>(model.inputs[0].shape.ToTensorShape());
            var watch = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 45; i++)
            {
                if (i == 5) watch.Start();
                worker.Schedule(input);
                using var r = ((Tensor<float>)worker.PeekOutput()).ReadbackAndClone();
            }
            Debug.Log($"[Detect] {name}: {watch.Elapsed.TotalMilliseconds / 40:0.0} ms per run on {SystemInfo.graphicsDeviceName}");
        }
    }
}
#endif
