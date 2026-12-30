using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEngine.XR.OpenXR.Features;
using System.IO;
using UnityEditor.Build.Reporting;

namespace TurboVerse.Editor
{
    public static class TurboVersePlatformSetup
    {
        public static void Configure()
        {
            PlayerSettings.companyName = "Wiibloke";
            PlayerSettings.productName = "TurboVerse VR";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.wiibloke.turboversevr");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.wiibloke.turboversevr");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            var assetPath = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";
            if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
            if (!AssetDatabase.IsValidFolder("Assets/XR/Settings")) AssetDatabase.CreateFolder("Assets/XR", "Settings");
            var general = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(assetPath);
            if (general == null)
            {
                general = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(general, assetPath);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, general, true);
            var target = BuildTargetGroup.Android;
            if (!general.HasSettingsForBuildTarget(target)) general.CreateDefaultSettingsForBuildTarget(target);
            if (!general.HasManagerSettingsForBuildTarget(target)) general.CreateDefaultManagerSettingsForBuildTarget(target);
            general.SettingsForBuildTarget(target).InitManagerOnStart = true;
            XRPackageMetadataStore.AssignLoader(general.ManagerSettingsForBuildTarget(target), "UnityEngine.XR.OpenXR.OpenXRLoader", target);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
            if (settings != null)
            {
                foreach (var feature in settings.GetFeatures())
                {
                    if (feature is MetaQuestFeature || feature is MetaQuestTouchPlusControllerProfile || feature is OculusTouchControllerProfile || feature is DisplayUtilitiesFeature || feature is FoveatedRenderingFeature)
                        feature.enabled = true;
                }
            }
            EditorUtility.SetDirty(general);
            AssetDatabase.SaveAssets();
            Debug.Log("TurboVerse Android/Quest platform settings configured.");
        }

        public static void BuildAndroid()
        {
            Configure();
            var path = Path.GetFullPath(System.Environment.GetEnvironmentVariable("TURBOVERSE_BUILD_OUTPUT") ?? "Builds/TurboVerseVR.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/RaceLegends/Scenes/Upgraded/RL_TurboVerse_Premium.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Unity Quest build failed: " + report.summary.result);
            Debug.Log("TurboVerse Quest APK: " + path);
        }
        public static void BuildDesktop()
        {
            var path=Path.GetFullPath(System.Environment.GetEnvironmentVariable("TURBOVERSE_BUILD_OUTPUT") ?? "Builds/Desktop/TurboVerseVR");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/RaceLegends/Scenes/Upgraded/RL_TurboVerse_Premium.unity"},locationPathName=path,target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Unity desktop build failed: "+report.summary.result);
        }
    }
}
