using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// One click to run the demo on a Meta Quest 3S (or any Quest from Quest 2 on).
    ///
    /// Menu Magical Locomotion / Meta Quest 3S:
    /// - Configure Project: switches to Android and sets everything a Quest build needs
    ///   (OpenXR loader, Meta Quest Support, Touch / Touch Plus controller profiles, single-pass
    ///   rendering, IL2CPP ARM64, Android 12L (API 32) minimum, Vulkan, ASTC textures, and a lighter
    ///   URP setup for the Quest: no HDR, 4x MSAA, full resolution, hard shadows up to 35 m).
    /// - Build And Run: configures, builds Builds/Quest/MagicalLocomotion.apk and installs and starts it
    ///   on the headset connected by USB (developer mode on, USB debugging allowed in the headset).
    ///
    /// One-shot: if "ConfigureQuest.pending" exists next to this script, Configure Project runs by itself
    /// the next time Unity loads the scripts, and the file is deleted ("BuildQuest.pending": Build And Run).
    /// </summary>
    [InitializeOnLoad]
    public static class QuestSetup
    {
        const string Marker = "Assets/MagicalLocomotion/Editor/ConfigureQuest.pending";
        const string BuildMarker = "Assets/MagicalLocomotion/Editor/BuildQuest.pending";
        const string MobileRP = "Assets/Settings/Mobile_RPAsset.asset";
        const string ApkPath = "Builds/Quest/MagicalLocomotion.apk";
        const string AppId = "com.magicallocomotion.demo";

        static QuestSetup()
        {
            EditorApplication.delayCall += TryAutoConfigure;
        }

        static void TryAutoConfigure()
        {
            bool build = File.Exists(BuildMarker);
            if (!File.Exists(Marker) && !build) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoConfigure;
                return;
            }
            if (File.Exists(Marker)) AssetDatabase.DeleteAsset(Marker);
            if (build) { AssetDatabase.DeleteAsset(BuildMarker); BuildAndRun(); }
            else Configure();
        }

        [MenuItem("Magical Locomotion/Meta Quest 3S/Configure Project", priority = 40)]
        public static void ConfigureMenu() => Configure();

        [MenuItem("Magical Locomotion/Meta Quest 3S/Build And Run", priority = 41)]
        public static void BuildAndRun()
        {
            if (!Configure()) return;

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[Magical Locomotion] No scene in the build list (File > Build Profiles > Scene List).");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.AutoRunPlayer,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
                Debug.Log("[Magical Locomotion] Quest build installed and started: " + ApkPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB). Put the headset on.");
            else
                Debug.LogError("[Magical Locomotion] Quest build failed (" + report.summary.result + "). See the errors above. Is the headset connected and USB debugging allowed?");
        }

        /// <summary>Sets up the project for Meta Quest. Returns false if something could not be set.</summary>
        public static bool Configure()
        {
            bool ok = true;
            try
            {
                EditorUtility.DisplayProgressBar("Magical Locomotion", "Switching to Android (this re-imports assets once)...", 0.1f);
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    ok &= EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

                EditorUtility.DisplayProgressBar("Magical Locomotion", "Player settings...", 0.4f);
                ConfigurePlayer();

                EditorUtility.DisplayProgressBar("Magical Locomotion", "XR: OpenXR and Meta Quest support...", 0.6f);
                ok &= ConfigureXR();

                EditorUtility.DisplayProgressBar("Magical Locomotion", "Graphics for the Quest...", 0.85f);
                ConfigureGraphics();

                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (ok) Debug.Log("[Magical Locomotion] Project configured for Meta Quest 3S (Android, OpenXR, Meta Quest Support, IL2CPP ARM64, Vulkan). Use Magical Locomotion > Meta Quest 3S > Build And Run.");
            else Debug.LogError("[Magical Locomotion] Meta Quest setup incomplete, see the messages above.");
            return ok;
        }

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel32)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            string id = PlayerSettings.GetApplicationIdentifier(android);
            if (string.IsNullOrEmpty(id) || id.StartsWith("com.DefaultCompany") || id.StartsWith("com.Company"))
                PlayerSettings.SetApplicationIdentifier(android, AppId);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        static bool ConfigureXR()
        {
            var group = BuildTargetGroup.Android;

            // XR Plug-in Management: OpenXR as the loader on Android, started with the app.
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                Directory.CreateDirectory("Assets/XR");
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            foreach (var g in new[] { BuildTargetGroup.Android })
            {
                if (!perTarget.HasSettingsForBuildTarget(g)) perTarget.CreateDefaultSettingsForBuildTarget(g);
                if (!perTarget.HasManagerSettingsForBuildTarget(g)) perTarget.CreateDefaultManagerSettingsForBuildTarget(g);
                var settings = perTarget.SettingsForBuildTarget(g);
                settings.InitManagerOnStart = true;
                XRPackageMetadataStore.AssignLoader(settings.Manager, typeof(OpenXRLoader).FullName, g);
                EditorUtility.SetDirty(settings);
                EditorUtility.SetDirty(settings.Manager);
            }
            EditorUtility.SetDirty(perTarget);

            bool loaderOn = perTarget.SettingsForBuildTarget(group).Manager.activeLoaders.Any(l => l is OpenXRLoader);
            if (!loaderOn) Debug.LogError("[Magical Locomotion] Could not enable the OpenXR loader for Android (Project Settings > XR Plug-in Management > Android).");

            // OpenXR features: Meta Quest Support and the Quest controllers on; test-only features off.
            string[] on = { "MetaQuestFeature", "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile" };
            string[] off = { "MockRuntime", "ConformanceAutomationFeature", "RuntimeDebuggerOpenXRFeature", "OculusQuestFeature" };
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openxr == null)
            {
                Debug.LogError("[Magical Locomotion] OpenXR settings for Android not found.");
                return false;
            }
            openxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; // multiview: both eyes in one pass
            foreach (var f in openxr.GetFeatures())
            {
                string n = f.GetType().Name;
                if (on.Contains(n)) f.enabled = true;
                else if (off.Contains(n)) f.enabled = false;
                EditorUtility.SetDirty(f);
            }
            EditorUtility.SetDirty(openxr);

            // Quest Link on the PC: the Quest controllers there too.
            var pc = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (pc != null)
                foreach (var f in pc.GetFeatures())
                    if (f.GetType().Name == "OculusTouchControllerProfile" || f.GetType().Name == "MetaQuestTouchPlusControllerProfile")
                    { f.enabled = true; EditorUtility.SetDirty(f); }

            return loaderOn;
        }

        /// <summary>The Quest's URP asset (used by the Android "Mobile" quality level): lighter and sharper.</summary>
        static void ConfigureGraphics()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileRP);
            if (rp == null)
            {
                Debug.LogWarning("[Magical Locomotion] " + MobileRP + " not found; graphics left as they are.");
                return;
            }
            rp.supportsHDR = false;          // HDR costs a lot of bandwidth on the Quest
            rp.msaaSampleCount = 4;          // 4x MSAA is cheap on the Quest's tiled GPU and keeps edges clean in VR
            rp.renderScale = 1f;
            rp.shadowDistance = 35f;         // the moving sun's shadows, close around you
            rp.shadowCascadeCount = 1;
            EditorUtility.SetDirty(rp);
        }
    }
}
