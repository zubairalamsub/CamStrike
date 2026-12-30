using System;
using System.Collections.Generic;
using System.Threading;
using Unity.InferenceEngine;
using UnityEngine;

namespace CamStrike
{
    /// <summary>A detected person, in upright image coords (0..1, origin bottom-left).</summary>
    public struct PersonBox
    {
        public Rect Rect;
        public float Score;
    }

    /// <summary>
    /// Finds people in the camera picture with a YOLO model (COCO class 0 = person) using Unity Inference Engine.
    /// The model is Assets/Resources/Models/yolo.onnx; Tools/resize_model.py changes its picture size.
    /// Each run is spread over a few frames so the picture never stutters, and only the numbers for "person"
    /// come back from the graphics chip. Through the sniper scope it looks at the zoomed part only, so it sees further.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PersonDetector : MonoBehaviour
    {
        public ModelAsset modelAsset;
        public CameraFeed feed;
        public CameraMotion motion;
        public float scoreThreshold = 0.33f;
        public float iouThreshold = 0.45f;
        public int maxPeople = 5;
        [Tooltip("Flip if boxes appear upside-down (depends on the Inference Engine version).")]
        public bool flipY;

        Worker worker;
        Tensor<float> input;
        RenderTexture picture;
        int layers;
        bool running;

        /// <summary>Everyone in the picture that is on screen now; moved along with camera and person every frame.</summary>
        public readonly List<PersonBox> People = new List<PersonBox>();
        /// <summary>The last detection as it came, for a picture that is already gone.</summary>
        public readonly List<PersonBox> Latest = new List<PersonBox>();
        PersonTracker tracker;
#if UNITY_STANDALONE
        /// <summary>Screen preview: use these people instead of detecting.</summary>
        [NonSerialized] public PersonBox[] Pretend;
#endif
        public float LastUpdate { get; private set; } = -10f;
        /// <summary>Still starting up: nothing is wrong, it just needs a moment.</summary>
        public bool Loading { get; private set; } = true;
        /// <summary>Loaded and run once, so the first real run has nothing left to compile.</summary>
        public bool Ready { get; private set; }
        public string Status { get; private set; } = "";
        /// <summary>Finished runs, for speed measurements.</summary>
        public int Runs { get; private set; }

        /// <summary>Pause detection while the camera is not on screen, to save battery.</summary>
        public bool Active { get; set; }

        void Update()
        {
#if UNITY_STANDALONE
            if (Pretend != null)
            {
                People.Clear();
                People.AddRange(Pretend);
                LastUpdate = Time.time;
                return;
            }
#endif
            if (tracker == null) return;
            if (!Active) { tracker.Clear(); People.Clear(); return; }
            tracker.Fill(People, feed.PictureTime);
        }

        async void Start()
        {
            tracker = new PersonTracker(motion);
            var token = destroyCancellationToken;
            Status = "Getting ready...";
            try
            {
                if (modelAsset == null)
                {
                    var load = Resources.LoadAsync<ModelAsset>("Models/yolo");
                    while (!load.isDone) await Awaitable.NextFrameAsync(token);
                    modelAsset = load.asset as ModelAsset;
                }
                if (modelAsset == null)
                {
                    Status = "No detection model. Add Assets/Resources/Models/yolo.onnx (see README).";
                    Debug.LogWarning("[PersonDetector] " + Status);
                    return;
                }
                CreateWorker(ModelLoader.Load(modelAsset));

                running = true;
                await Run(new Rect(0, 0, 1, 1), true, token);
                Ready = true;
                Status = "";
            }
            catch (OperationCanceledException) { running = false; DisposeWorker(); return; }
            catch (Exception e)
            {
                running = false;
                Status = "Could not load detection model: " + e.Message;
                Debug.LogException(e);
                return;
            }
            finally { Loading = false; }
            RunLoop();
        }

        void CreateWorker(Model source)
        {
            // Keep only x, y, w, h and the "person" score of the 84 values per box: 17 times less to copy back.
            var graph = new FunctionalGraph();
            var inputs = graph.AddInputs(source);
            var result = Functional.Forward(source, inputs)[0];
            var shape = source.inputs[0].shape.ToTensorShape();
            graph.AddOutput(result[.., 0..5, ..]);
            var model = graph.Compile();

            layers = Mathf.Max(1, model.layers.Count);
            worker = new Worker(model, SystemInfo.supportsComputeShaders ? BackendType.GPUCompute : BackendType.CPU);
            input = new Tensor<float>(shape);
            picture = new RenderTexture(shape[3], shape[2], 0, RenderTextureFormat.ARGB32) { name = "DetectorPicture" };
            picture.Create();
        }

        async void RunLoop()
        {
            var token = destroyCancellationToken;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    float started = Time.unscaledTime;
                    if (Active && feed != null && feed.IsReady)
                    {
                        await Run(feed.SearchArea(), false, token);
                        Runs++;
                    }

                    float rest = Quality.DetectInterval - (Time.unscaledTime - started);
                    if (rest > 0f) await Awaitable.WaitForSecondsAsync(rest, token);
                    else await Awaitable.NextFrameAsync(token);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception e)
                {
                    Status = "Detection error: " + e.Message;
                    Debug.LogException(e);
                    try { await Awaitable.WaitForSecondsAsync(1f, token); }
                    catch (OperationCanceledException) { break; }
                }
            }
            running = false;
            DisposeWorker();
        }

        /// <summary>One pass over the camera picture, a slice of the network per frame.</summary>
        async Awaitable Run(Rect area, bool warmUp, CancellationToken token)
        {
            if (!warmUp) feed.CopyUpright(picture, area);
            float taken = feed.PictureTime;
            TextureConverter.ToTensor(picture, input, new TextureTransform());

            // The very first pass also compiles the shaders, so it goes a couple of layers at a time.
            int perFrame = warmUp ? 2 : Mathf.CeilToInt(layers / (float)Quality.DetectFrames);
            int done = 0;
            var steps = worker.ScheduleIterable(input);
            while (steps.MoveNext())
                if (++done % perFrame == 0) await Awaitable.NextFrameAsync(token);

            using var result = await ((Tensor<float>)worker.PeekOutput()).ReadbackAndCloneAsync();
            token.ThrowIfCancellationRequested();
            if (warmUp || !Active) return;
            Decode(result, area);
            tracker.Add(Latest, taken, scoreThreshold);
            LastUpdate = Time.time;
        }

        readonly List<PersonBox> candidates = new List<PersonBox>();
        static readonly Comparison<PersonBox> ByScore = (x, y) => y.Score.CompareTo(x.Score);

        /// <summary>YOLOv8/11 head: [1, 5, anchors] = centre x, centre y, width, height, person score.</summary>
        void Decode(Tensor<float> t, Rect area)
        {
            int n = t.shape[2];
            var data = t.AsReadOnlyNativeArray();
            candidates.Clear();
            for (int i = 0; i < n; i++)
            {
                float score = data[4 * n + i];
                if (score >= PersonTracker.KeepScore) AddCandidate(data[i], data[n + i], data[2 * n + i], data[3 * n + i], score, area);
            }

            // Greedy non-max suppression: keep the strongest box, drop overlapping ones.
            candidates.Sort(ByScore);
            Latest.Clear();
            foreach (var c in candidates)
            {
                bool overlap = false;
                foreach (var k in Latest)
                    if (IoU(c.Rect, k.Rect) > iouThreshold) { overlap = true; break; }
                if (overlap) continue;
                Latest.Add(c);
                if (Latest.Count >= maxPeople) break;
            }
        }

        /// <summary>Box in model pixels (origin top-left) of the searched area -> rect in the whole upright picture.</summary>
        void AddCandidate(float cx, float cy, float w, float h, float score, Rect area)
        {
            float sx = picture.width, sy = picture.height;
            float x0 = (cx - w * 0.5f) / sx, x1 = (cx + w * 0.5f) / sx;
            float top = (cy - h * 0.5f) / sy, bottom = (cy + h * 0.5f) / sy;
            float y0 = flipY ? top : 1f - bottom, y1 = flipY ? bottom : 1f - top;
            var a = feed.PictureToUpright(new Vector2(area.x + x0 * area.width, area.y + y0 * area.height));
            var b = feed.PictureToUpright(new Vector2(area.x + x1 * area.width, area.y + y1 * area.height));
            var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (rect.width < 0.004f || rect.height < 0.004f) return;
            candidates.Add(new PersonBox { Rect = rect, Score = score });
        }

        static float IoU(Rect a, Rect b)
        {
            float ix = Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
            float iy = Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
            float inter = ix * iy;
            float union = a.width * a.height + b.width * b.height - inter;
            return union <= 0 ? 0 : inter / union;
        }

        void DisposeWorker()
        {
            worker?.Dispose();
            input?.Dispose();
            if (picture != null) picture.Release();
            worker = null;
            input = null;
        }

        void OnDestroy()
        {
            // If the loop is awaiting a readback it disposes the worker itself when it wakes up.
            if (!running) DisposeWorker();
        }
    }
}
