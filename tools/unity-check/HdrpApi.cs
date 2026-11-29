// Nur für die Compiler-Prüfung außerhalb von Unity: Nachbildung genau der HDRP-/Core-Schnittstellen, die Lumi benutzt.
// Namen und Typen stammen aus dem Quellcode von Unity-Technologies/Graphics (HDRP 17, Unity 6).
using System;
using UnityEngine;

#if LUMI_HDRP // ohne HDRP gibt es auch die Core-RP-Typen nicht
namespace UnityEngine.Rendering
{
    public delegate float PerformDynamicRes();
    public enum DynamicResScalePolicyType { ReturnsPercentage, ReturnsMinMaxLerpFactor }
    public class DynamicResolutionHandler
    {
        public static void SetDynamicResScaler(PerformDynamicRes scaler, DynamicResScalePolicyType scalerType = DynamicResScalePolicyType.ReturnsMinMaxLerpFactor) { }
    }
    public class VolumeParameter<T> { public virtual T value { get; set; } public bool overrideState; public void Override(T x) { } }
    public class BoolParameter : VolumeParameter<bool> { }
    public class NoInterpIntParameter : VolumeParameter<int> { }
    public class FloatParameter : VolumeParameter<float> { }
    public class MinFloatParameter : FloatParameter { }
    public class ClampedFloatParameter : FloatParameter { }
    public class ColorParameter : VolumeParameter<Color> { }
    public class VolumeComponent : ScriptableObject { }
    public sealed class VolumeProfile : ScriptableObject { public T Add<T>(bool overrides = false) where T : VolumeComponent => null; }
    public class Volume : MonoBehaviour { public bool isGlobal { get; set; } public float priority = 0f; public float weight = 1f; public VolumeProfile sharedProfile = null; }
    public sealed class VolumeStack { public T GetComponent<T>() where T : VolumeComponent => null; }
    public sealed class VolumeManager { public static VolumeManager instance => null; public VolumeStack stack { get; set; } }
}

namespace UnityEngine.Rendering.HighDefinition
{
    public class HDAdditionalCameraData : MonoBehaviour
    {
        public enum AntialiasingMode { None, FastApproximateAntialiasing, TemporalAntialiasing, SubpixelMorphologicalAntiAliasing }
        public AntialiasingMode antialiasing = AntialiasingMode.None;
        public bool allowDynamicResolution = false;
        public bool allowDeepLearningSuperSampling = true;
        public bool deepLearningSuperSamplingUseCustomQualitySettings = false;
        public uint deepLearningSuperSamplingQuality = 0;
        public bool deepLearningSuperSamplingUseCustomAttributes = false;
        public bool deepLearningSuperSamplingUseOptimalSettings = true;
        public float deepLearningSuperSamplingSharpening = 0;
        public bool allowFidelityFX2SuperResolution = true;
        public bool fidelityFX2SuperResolutionUseCustomQualitySettings = false;
        public uint fidelityFX2SuperResolutionQuality = 0;
        public bool fidelityFX2SuperResolutionUseCustomAttributes = false;
        public bool fidelityFX2SuperResolutionUseOptimalSettings = true;
        public enum ClearColorMode { Sky, Color, None }
        public ClearColorMode clearColorMode = ClearColorMode.Sky;
        public LayerMask volumeLayerMask = 1;
    }
    public class HDCamera { public static HDCamera GetOrCreate(Camera camera, int xrMultipassId = 0) => null; public VolumeStack volumeStack => null; }
    public struct RenderPipelineSettings { public bool supportRayTracing; }
    public static partial class HDMaterial { public static bool ValidateMaterial(Material material) => true; }
    public static class HDDynamicResolutionPlatformCapabilities { public static bool DLSSDetected => false; public static bool FSR2Detected => false; }
    public class HDAdditionalLightData : MonoBehaviour { }
    public static class GameObjectExtension { public static HDAdditionalLightData AddHDLight(this GameObject gameObject, LightType type) => null; }
    public class HDRenderPipelineAsset : RenderPipelineAsset
    {
        protected override RenderPipeline CreatePipeline() => null;
        public RenderPipelineSettings currentPlatformRenderPipelineSettings { get; set; }
    }

    public class VolumeComponentWithQuality : VolumeComponent { }
    public enum FogColorMode { ConstantColor, SkyColor }
    public sealed class FogColorParameter : VolumeParameter<FogColorMode> { }
    public class Fog : VolumeComponentWithQuality
    {
        public BoolParameter enabled; public FogColorParameter colorMode; public ColorParameter color, tint, albedo;
        public MinFloatParameter maxFogDistance, meanFreePath; public FloatParameter baseHeight, maximumHeight; public BoolParameter enableVolumetricFog;
    }
    public enum SkyType { HDRI = 1, Procedural = 2, Gradient = 3, PhysicallyBased = 4 }
    public enum SkyAmbientMode { Static, Dynamic }
    public sealed class SkyAmbientModeParameter : VolumeParameter<SkyAmbientMode> { }
    public sealed class VisualEnvironment : VolumeComponent { public NoInterpIntParameter skyType; public NoInterpIntParameter cloudType; public SkyAmbientModeParameter skyAmbientMode; }
    public enum SkyIntensityMode { Exposure, Lux, Multiplier }
    public sealed class SkyIntensityParameter : VolumeParameter<SkyIntensityMode> { }
    public abstract class SkySettings : VolumeComponent { public SkyIntensityParameter skyIntensityMode; public FloatParameter desiredLuxValue; }
    public partial class PhysicallyBasedSky : SkySettings { }
    public class GradientSky : SkySettings { public ColorParameter top, middle, bottom; public MinFloatParameter gradientDiffusion; }
    public sealed class MotionBlur : VolumeComponentWithQuality { public MinFloatParameter intensity; }
    public enum ExposureMode { Fixed = 0, Automatic = 1, AutomaticHistogram = 4, CurveMapping = 2, UsePhysicalCamera = 3 }
    public sealed class ExposureModeParameter : VolumeParameter<ExposureMode> { }
    public sealed class ColorAdjustments : VolumeComponent { public FloatParameter postExposure; public ClampedFloatParameter saturation; }
    public sealed class Exposure : VolumeComponent { public ExposureModeParameter mode; public FloatParameter fixedExposure, compensation; }
    [Flags] public enum RayCastingMode { RayMarching = 1 << 0, RayTracing = 1 << 1, Mixed = 1 << 2 }
    public sealed class RayCastingModeParameter : VolumeParameter<RayCastingMode> { }
    public sealed class GlobalIllumination : VolumeComponentWithQuality { public BoolParameter enable; public RayCastingModeParameter tracing; }
    public class ScreenSpaceReflection : VolumeComponentWithQuality { public BoolParameter enabled; public RayCastingModeParameter tracing; }
    public sealed class ScreenSpaceAmbientOcclusion : VolumeComponentWithQuality { public BoolParameter rayTracing; public ClampedFloatParameter intensity; }
}
#endif
