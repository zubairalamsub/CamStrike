using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CamStrike.EditorTools
{
    /// <summary>
    /// One-click project setup: weapon assets, the start scene, and Android player settings.
    /// Menu: Tools > CamStrike > Setup Project, then Tools > CamStrike > Build Android APK.
    /// </summary>
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string WeaponFolder = "Assets/Resources/Weapons";
        const string ApkPath = "Builds/CamStrike.apk";

        [MenuItem("Tools/CamStrike/Setup Project", priority = 0)]
        public static void Setup()
        {
            CreateWeapons();
            CreateScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();

            string model = HasModel() ? "Person-detection model: found." :
                "Person-detection model: MISSING.\nPut a YOLO .onnx at Assets/Resources/Models/yolo.onnx (see README), otherwise shots can't hit anyone.";
            EditorUtility.DisplayDialog("CamStrike",
                "Setup done.\n\n• Weapons: " + WeaponFolder + "\n• Scene: " + ScenePath + "\n• Android: IL2CPP, ARM64, API 26+, landscape\n\n" + model +
                "\n\nPress Play to test with your webcam, or Tools > CamStrike > Build Android APK.", "OK");
        }

        [MenuItem("Tools/CamStrike/Build Android APK", priority = 1)]
        public static void BuildApk()
        {
            if (!File.Exists(ScenePath)) Setup();
            if (!HasModel() && !EditorUtility.DisplayDialog("CamStrike",
                    "No person-detection model in Assets/Resources/Models. The game will run but shots can't hit anyone. Build anyway?", "Build", "Cancel"))
                return;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });

            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[CamStrike] APK built: {Path.GetFullPath(ApkPath)} ({report.summary.totalSize / (1024 * 1024)} MB)");
                EditorUtility.RevealInFinder(ApkPath);
            }
            else
            {
                Debug.LogError($"[CamStrike] Build failed: {report.summary.result}, {report.summary.totalErrors} error(s). See the Console.");
            }
        }

        /// <summary>
        /// Command-line build with no dialogs:
        /// Unity.exe -batchmode -quit -buildTarget Android -projectPath &lt;project&gt; -executeMethod CamStrike.EditorTools.ProjectSetup.BatchBuild -logFile build.log
        /// </summary>
        public static void BatchBuild()
        {
            UseExternalAndroidTools();
            CreateWeapons();
            CreateScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[CamStrike] Model present: " + HasModel());

            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log(ok
                ? $"[CamStrike] BATCH BUILD OK: {Path.GetFullPath(ApkPath)} ({report.summary.totalSize / (1024 * 1024)} MB)"
                : $"[CamStrike] BATCH BUILD FAILED: {report.summary.result}, {report.summary.totalErrors} error(s)");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Command-line: builds a small Windows player used to look at every screen without a phone.
        /// Run it with: CamStrikePreview.exe -tour &lt;folder for pictures&gt;
        /// </summary>
        public static void BatchPreview()
        {
            CreateWeapons();
            CreateScene();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Preview/CamStrikePreview.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4,
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log(ok ? "[CamStrike] PREVIEW BUILD OK" : $"[CamStrike] PREVIEW BUILD FAILED: {report.summary.totalErrors} error(s)");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// If Unity's own Android SDK/NDK modules are missing, use the SDK in %LOCALAPPDATA%\Android\Sdk
        /// (Android Studio's) with NDK r27c, the version Unity 6.0 expects.
        /// </summary>
        [MenuItem("Tools/CamStrike/Use Android Studio SDK", priority = 20)]
        public static void UseExternalAndroidTools()
        {
#if UNITY_ANDROID
            string sdk = Path.Combine(System.Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Android", "Sdk");
            string ndk = Path.Combine(sdk, "ndk", "27.2.12479018");
            string embeddedSdk = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK");
            if (Directory.Exists(embeddedSdk) && Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "NDK")))
            {
                Debug.Log("[CamStrike] Using Unity's own Android SDK/NDK.");
                return;
            }
            if (Directory.Exists(sdk)) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdk;
            if (Directory.Exists(ndk)) UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = ndk;
            Debug.Log($"[CamStrike] Android SDK: {UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath}  NDK: {UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath}  JDK: {UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath}");
#else
            Debug.LogWarning("[CamStrike] Switch the build target to Android first.");
#endif
        }

        static bool HasModel()
        {
            var guids = AssetDatabase.FindAssets("yolo", new[] { "Assets/Resources/Models" });
            return guids.Length > 0;
        }

        static void CreateWeapons()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(WeaponFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Weapons");
            foreach (var w in WeaponData.Defaults())
            {
                string path = $"{WeaponFolder}/{w.displayName}.asset";
                if (AssetDatabase.LoadAssetAtPath<WeaponData>(path) != null) continue; // keep your tuning
                AssetDatabase.CreateAsset(w, path);
            }
        }

        static void CreateScene()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                var cam = camGo.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 0;
                new GameObject("CamStrike").AddComponent<GameRoot>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "CamStrike";
            PlayerSettings.productName = "CamStrike";
            PlayerSettings.SetApplicationIdentifier(android, "com.camstrike.game");
            PlayerSettings.bundleVersion = "0.5.1";
            PlayerSettings.Android.bundleVersionCode = 6;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.forceInternetPermission = true; // LAN multiplayer
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.runInBackground = true;
            PlayerSettings.Android.optimizedFramePacing = true;

            // Half the default sound buffer: a shot is heard about 10-20 ms sooner after the trigger.
            var audio = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            foreach (var name in new[] { "m_DSPBufferSize", "m_RequestedDSPBufferSize" })
                if (audio.FindProperty(name) is SerializedProperty size) size.intValue = 512;
            audio.ApplyModifiedPropertiesWithoutUndo();

            // The UI uses the classic input module; make sure the old Input Manager is enabled.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue == 1)
                {
                    prop.intValue = 2; // Both
                    so.ApplyModifiedProperties();
                    Debug.LogWarning("[CamStrike] Input handling set to 'Both'. Restart Unity when it asks.");
                }
            }
        }
    }
}
