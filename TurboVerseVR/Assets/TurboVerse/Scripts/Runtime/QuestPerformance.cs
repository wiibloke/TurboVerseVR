using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Meta;
using System.Collections.Generic;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using Unity.Collections;

namespace TurboVerse
{
    public enum QuestTier
    {
        Quest2,
        Quest3,
        Quest3S,
        Other
    }

    public static class QuestPerformance
    {
        public static QuestTier Detect(string deviceModel, string graphicsDeviceName, int memoryMegabytes)
        {
            var model = (deviceModel ?? string.Empty).ToLowerInvariant();
            var gpu = (graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            if (model.Contains("3s") || model.Contains("quest 3 s") || model.Contains("pico")) return QuestTier.Quest3S;
            if (model.Contains("quest 3") || model.Contains("quest3") || model.Contains("eureka"))
                return QuestTier.Quest3;
            if (model.Contains("quest 2") || model.Contains("quest2") || model.Contains("hollywood"))
                return QuestTier.Quest2;
            return QuestTier.Other;
        }

        public static void Apply(QuestTier tier)
        {
            if (tier == QuestTier.Other)
                return;

            var quest3 = tier == QuestTier.Quest3;
            Application.targetFrameRate = quest3 ? 120 : 90;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadowDistance = quest3 ? 45f : 25f;
            QualitySettings.shadowResolution = quest3 ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.lodBias = quest3 ? 1.2f : 0.8f;
            XRSettings.useOcclusionMesh = true;
            var displays=new List<XRDisplaySubsystem>();SubsystemManager.GetSubsystems(displays);
            var feature=OpenXRSettings.Instance?.GetFeature<FoveatedRenderingFeature>();
            if(displays.Count>0&&feature!=null&&feature.enabled) {displays[0].foveatedRenderingLevel=quest3?.5f:.3f;var dynamic=OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation_configuration")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation_vulkan")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_swapchain_update_state");if(dynamic)feature.DynamicFoveationEnabled=true;FoveationStatus=dynamic?"SRP dynamic foveation":"SRP fixed foveation; dynamic extensions unavailable";}
            else FoveationStatus="Foveation unavailable";
        }

        public static void Apply(QualityPreset quality,QuestTier tier)
        {
            if(!ArcadeMenuState.QualityAvailable(quality,tier))quality=ArcadeMenuState.DefaultQuality(tier);
            var ultra=quality==QualityPreset.Ultra;
            var medium=quality==QualityPreset.Medium;
            var enabled=XRSettings.enabled;
            RLVisuals.Quality(quality);
            Application.targetFrameRate=ultra?120:medium?72:90;
            QualitySettings.vSyncCount=0;
            QualitySettings.shadowDistance=ultra?65:medium?22:36;
            QualitySettings.shadowResolution=ultra?ShadowResolution.VeryHigh:medium?ShadowResolution.Low:ShadowResolution.Medium;
            QualitySettings.lodBias=ultra?1.6f:medium?.75f:1.1f;
            QualitySettings.anisotropicFiltering=medium?AnisotropicFiltering.Disable:AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit=medium?1:0;
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if(pipeline!=null)
            {
                pipeline.msaaSampleCount=ultra?4:medium?1:2;
                pipeline.renderScale=ultra&&!enabled?1.15f:1;
                pipeline.shadowDistance=QualitySettings.shadowDistance;
            }
            if(enabled){XRSettings.useOcclusionMesh=true;XRSettings.eyeTextureResolutionScale=ultra?1.15f:1;}
            var displays=new List<XRDisplaySubsystem>();SubsystemManager.GetSubsystems(displays);
            var feature=OpenXRSettings.Instance?.GetFeature<FoveatedRenderingFeature>();
            if(displays.Count>0&&feature!=null&&feature.enabled)
            {
                displays[0].foveatedRenderingLevel=ultra?.65f:medium?.3f:.4f;
                var dynamic=OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation_configuration")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_foveation_vulkan")&&OpenXRRuntime.IsExtensionEnabled("XR_FB_swapchain_update_state");
                if(dynamic)feature.DynamicFoveationEnabled=true;
                FoveationStatus=dynamic?"SRP dynamic foveation":"SRP fixed foveation; dynamic extensions unavailable";
            }
            else FoveationStatus="Foveation unavailable";
            if(enabled)RequestRefresh(Application.targetFrameRate);
            else RefreshStatus=medium?"72 HZ / QUEST 2":ultra?"120 HZ / QUEST 3":"90 HZ / QUEST 3";
        }

        public static string FoveationStatus="Not initialized";
        public static string RefreshStatus="Not requested";
        public static float ActualRefresh;
        public static readonly List<float> Rates=new List<float>();
        public static bool Enumerate()
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            if(displays.Count==0||!displays[0].TryGetSupportedDisplayRefreshRates(Allocator.Temp,out var rates)) {RefreshStatus="Unsupported or display not ready";return false;}
            Rates.Clear();foreach(var rate in rates)if(rate>0)Rates.Add(rate);rates.Dispose();Rates.Sort((a,b)=>b.CompareTo(a));return Rates.Count>0;
        }
        public static bool RequestRefresh(float refresh)
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            if(displays.Count==0){RefreshStatus="Display unavailable";return false;}
            if(!Enumerate()){return false;}
            if(!Rates.Contains(refresh)){RefreshStatus="Unsupported "+refresh+" Hz";return false;}
            if(!displays[0].TryRequestDisplayRefreshRate(refresh)){RefreshStatus="Request "+refresh+" Hz rejected";return false;}
            if(displays[0].TryGetDisplayRefreshRate(out var actual))ActualRefresh=actual;
            RefreshStatus=ActualRefresh==refresh?"Active "+actual+" Hz":"Requested "+refresh+" Hz; actual "+ActualRefresh+" Hz";return true;
        }
        public static bool Ultra(QuestTier tier) => tier==QuestTier.Quest3;
    }
}
