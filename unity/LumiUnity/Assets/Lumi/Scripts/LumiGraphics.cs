// Grafik: HDRP mit DLSS / DLAA (NVIDIA), FSR 2 (AMD/alle), STP (Unity, alle Karten), Raytracing.
// Regel wie im Web-Spiel: bis 1080p volle Auflösung (DLAA), darüber Hochskalieren aus 1080p (DLSS).
// Frame Generation bietet Unity nicht an (siehe SETUP-UNITY.md).
using System;
using UnityEngine;
using UnityEngine.Rendering;
#if LUMI_HDRP
using UnityEngine.Rendering.HighDefinition;
#endif

namespace Lumi
{
    public enum Upscaler { Auto, DLAA, DLSSQuality, DLSSBalanced, DLSSPerformance, FSR, STP, Native, Count }

    public static class LumiGraphics
    {
        public static Upscaler Mode = Upscaler.Auto;
        public static bool RayTracing = true;
        static float percent = 100f;
#if LUMI_HDRP
        static bool scalerSet;
        static GlobalIllumination gi;
        static ScreenSpaceReflection ssr;
        static ScreenSpaceAmbientOcclusion ao;
        static Fog fogComp;
        static Exposure expo;
        static ColorAdjustments colorAdj;
        static float baseMfp = 250f, baseFar = 280f;
#endif

        public static void DiagFogOff()
        {
#if LUMI_HDRP
            if (fogComp) fogComp.enabled.Override(false);
#endif
        }

        public static bool DlssAvailable
        {
            get
            {
#if LUMI_HDRP
                return HDDynamicResolutionPlatformCapabilities.DLSSDetected;
#else
                return false;
#endif
            }
        }

        public static bool RayTracingAvailable => SystemInfo.supportsRayTracing;

        public static string Name(Upscaler m)
        {
            switch (m)
            {
                case Upscaler.Auto: return LumiText.T("u.upAuto");
                case Upscaler.DLAA: return "DLAA";
                case Upscaler.DLSSQuality: return LumiText.T("u.upQuality");
                case Upscaler.DLSSBalanced: return LumiText.T("u.upBalanced");
                case Upscaler.DLSSPerformance: return LumiText.T("u.upPerf");
                case Upscaler.FSR: return "FSR 2";
                case Upscaler.STP: return "STP";
                default: return LumiText.T("u.upNative");
            }
        }

        public static float RenderPercent(Upscaler m, int outH)
        {
            float auto = outH <= 1088 ? 100f : Mathf.Max(1080f / outH, 0.5f) * 100f;
            switch (m)
            {
                case Upscaler.Auto: case Upscaler.FSR: case Upscaler.STP: return auto;
                case Upscaler.DLSSQuality: return 66.7f;
                case Upscaler.DLSSBalanced: return 58f;
                case Upscaler.DLSSPerformance: return 50f;
                default: return 100f;
            }
        }

        // NVIDIA-Qualitätsstufe über den Namen (die Zahlenwerte unterscheiden sich zwischen Unity-Versionen)
        static uint DlssQuality(string name, uint fallback)
        {
            var t = Type.GetType("UnityEngine.NVIDIA.DLSSQuality, UnityEngine.NVIDIAModule");
            if (t != null && Enum.IsDefined(t, name)) return Convert.ToUInt32(Enum.Parse(t, name));
            return fallback;
        }

        public static void Apply(Camera cam)
        {
            if (!cam) return;
            int outH = Screen.height;
            percent = RenderPercent(Mode, outH);
            bool dlss = DlssAvailable;
            bool wantsNvidia = Mode == Upscaler.Auto || Mode == Upscaler.DLAA || Mode == Upscaler.DLSSQuality || Mode == Upscaler.DLSSBalanced || Mode == Upscaler.DLSSPerformance;
#if LUMI_HDRP
            // DynamicResolutionHandler gehört zum Core-RP-Paket: erst verfügbar, wenn HDRP installiert ist
            if (!scalerSet)
            {
                DynamicResolutionHandler.SetDynamicResScaler(() => percent, DynamicResScalePolicyType.ReturnsPercentage);
                scalerSet = true;
            }
            var hd = cam.GetComponent<HDAdditionalCameraData>();
            if (!hd) hd = cam.gameObject.AddComponent<HDAdditionalCameraData>();
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.allowDynamicResolution = Mode != Upscaler.Native;

            // DLSS / DLAA
            hd.allowDeepLearningSuperSampling = dlss && wantsNvidia;
            hd.deepLearningSuperSamplingUseCustomQualitySettings = true;
            hd.deepLearningSuperSamplingUseCustomAttributes = true;
            hd.deepLearningSuperSamplingUseOptimalSettings = false; // Auflösung bestimmen wir (Regel oben)
            string q = percent >= 99.9f ? "DLAA" : Mode == Upscaler.DLSSPerformance ? "MaximumPerformance" : Mode == Upscaler.DLSSBalanced ? "Balanced" : "MaximumQuality";
            hd.deepLearningSuperSamplingQuality = DlssQuality(q, DlssQuality("MaximumQuality", 2));

            // FSR 2: gewählt – oder als Ersatz, wenn DLSS gewünscht, aber nicht verfügbar
            hd.allowFidelityFX2SuperResolution = Mode == Upscaler.FSR || (wantsNvidia && !dlss && percent < 99.9f);
            hd.fidelityFX2SuperResolutionUseCustomAttributes = true;
            hd.fidelityFX2SuperResolutionUseOptimalSettings = false;
            // STP greift automatisch, wenn weder DLSS noch FSR aktiv ist (Reihenfolge im HDRP-Asset)
#endif
            ApplyRayTracing();
        }

        public static void BuildVolume(Transform parent, Color fog, float fogFar, Color skyTop, Color skyHorizon, Color skyBottom)
        {
#if LUMI_HDRP
            var go = new GameObject("Grafik-Volume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            vol.sharedProfile = prof;

            // Add<T>(false): nur die ausdrücklich gesetzten Werte überschreiben (Add<T>(true) setzte alle Werte auf
            // Code-Standardwerte). Himmel: Farbverlauf mit den Farben des Web-Spiels (theme.skyTop/Horizon/Bottom).
            var env = prof.Add<VisualEnvironment>(false);
            env.skyType.Override((int)SkyType.Gradient);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky = prof.Add<GradientSky>(false);
            sky.top.Override(skyTop.linear);
            sky.middle.Override(skyHorizon.linear);
            sky.bottom.Override(skyBottom.linear);
            sky.gradientDiffusion.Override(1.2f);
            // Helligkeit passend zur Sonne (100 000 lx): Himmel liefert 20 000 lx – sonst wäre er neben der Sonne schwarz
            sky.skyIntensityMode.Override(SkyIntensityMode.Lux);
            sky.desiredLuxValue.Override(20000f);

            var f = prof.Add<Fog>(false);
            fogComp = f;
            f.enabled.Override(true);
            // Himmelsfarbe statt fester Farbe: eine feste Farbe ist bei Sonnen-Belichtung (100 000 lx) fast schwarz
            // und färbte Himmel und Ferne schwarz. Die Theme-Farbe tönt den Nebel über die Albedo.
            f.colorMode.Override(FogColorMode.SkyColor);
            f.albedo.Override(fog);
            f.meanFreePath.Override(Mathf.Max(30f, fogFar * 0.9f));
            baseMfp = Mathf.Max(30f, fogFar * 0.9f); baseFar = fogFar;
            f.maximumHeight.Override(60f);
            f.enableVolumetricFog.Override(true);

            // keine Bewegungsunschärfe (HDRP-Standardprofil hat sie an; das Web-Spiel nicht – verschmiert beim Kameradrehen)
            var mb = prof.Add<MotionBlur>(false);
            mb.intensity.Override(0f);

            gi = prof.Add<GlobalIllumination>(false);
            ssr = prof.Add<ScreenSpaceReflection>(false);
            ao = prof.Add<ScreenSpaceAmbientOcclusion>(false);
            expo = prof.Add<Exposure>(false);
            colorAdj = prof.Add<ColorAdjustments>(false);
            ApplySettings();
#endif
        }

        // Qualitätsstufe + Helligkeit + Raytracing auf das Volume anwenden (Menü „Einstellungen“)
        //   Niedrig: nur Umgebungsverdeckung schwach · Mittel: + Spiegelungen, volumetrischer Nebel
        //   Hoch: + globale Beleuchtung (SSGI) · Ultra: wie Hoch (mit Raytracing, wenn eingeschaltet)
        public static int Quality = 3;
        public static float Brightness;
        public static void ApplySettings()
        {
#if LUMI_HDRP
            if (fogComp) fogComp.enableVolumetricFog.Override(Quality >= 1);
            if (ssr) ssr.enabled.Override(Quality >= 1 || RtOn);
            if (gi) gi.enable.Override(Quality >= 2 || RtOn);
            if (ao) ao.intensity.Override(Quality >= 1 ? 0.8f : 0.4f);
            if (expo) expo.compensation.Override(Brightness);
            ApplyRayTracing();
#endif
        }

        static bool RtOn => RayTracing && RayTracingAvailable;

        // ---------- für Zwischensequenzen (cutscene.js fogTo / satTo) ----------
        /// Sichtweite wie fog.far im Web (Meter); &lt;= 0 = zurück auf den Level-Wert
        public static void FogFar(float far)
        {
#if LUMI_HDRP
            if (fogComp) fogComp.meanFreePath.Override(far <= 0f ? baseMfp : Mathf.Max(8f, baseMfp * far / Mathf.Max(1f, baseFar)));
#endif
        }
        public static float FogFarValue
        {
            get
            {
#if LUMI_HDRP
                return fogComp ? fogComp.meanFreePath.value / baseMfp * baseFar : baseFar;
#else
                return 280f;
#endif
            }
        }
        /// Farbsättigung wie CSS saturate(v): 1 = normal, 0.2 = fast grau, 1.35 = kräftig
        public static void Saturation(float v)
        {
#if LUMI_HDRP
            if (colorAdj) colorAdj.saturation.Override(Mathf.Clamp((v - 1f) * 100f, -100f, 100f));
            if (colorAdj) colorAdj.postExposure.Override(v < 1f ? Mathf.Log(0.85f + v * 0.15f, 2f) : 0f);
#endif
        }

        static void ApplyRayTracing()
        {
#if LUMI_HDRP
            bool rt = RtOn;
            var mode = rt ? RayCastingMode.RayTracing : RayCastingMode.RayMarching;
            if (gi) gi.tracing.Override(mode);
            if (ssr) ssr.tracing.Override(mode);
            if (ao) ao.rayTracing.Override(rt);
#endif
        }

        // Diagnose: was der Volume-Stack für die Kamera tatsächlich ergibt
        public static string DiagStack(Camera cam)
        {
#if LUMI_HDRP
            // HDRP rechnet pro Kamera mit eigenem Stack (VolumeManager.instance.stack ist nur der Standard-Stack)
            var st = cam ? HDCamera.GetOrCreate(cam).volumeStack : VolumeManager.instance.stack;
            if (st == null) return "kein Volume-Stack für die Kamera";
            var ve = st.GetComponent<VisualEnvironment>();
            var fg = st.GetComponent<Fog>();
            var ex = st.GetComponent<Exposure>();
            var gi2 = st.GetComponent<GlobalIllumination>();
            var hd = cam ? cam.GetComponent<HDAdditionalCameraData>() : null;
            var hdrp = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            string s = $"skyType={ve.skyType.value} skyAmbient={ve.skyAmbientMode.value} fog={fg.enabled.value}/{fg.colorMode.value} volFog={fg.enableVolumetricFog.value} mfp={fg.meanFreePath.value}";
            s += $" exposure={ex.mode.value} fixed={ex.fixedExposure.value} gi={gi2.enable.value}/{gi2.tracing.value}";
            s += $" clear={(hd ? hd.clearColorMode.ToString() : "-")} volMask={(hd ? hd.volumeLayerMask.value : -1)}";
            s += $" pipeline={(hdrp ? hdrp.name : "KEIN HDRP")} rtSupport={SystemInfo.supportsRayTracing}";
            s += $" rtAsset={(hdrp ? hdrp.currentPlatformRenderPipelineSettings.supportRayTracing : false)} volumes={UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Length}";
            return s;
#else
            return "ohne HDRP";
#endif
        }

        public static string Describe()
        {
            int outH = Screen.height, inH = Mathf.RoundToInt(outH * percent / 100f);
            bool wantsNvidia = Mode != Upscaler.FSR && Mode != Upscaler.STP && Mode != Upscaler.Native;
            string tech = Mode == Upscaler.Native ? "TAA" : wantsNvidia && DlssAvailable ? (percent >= 99.9f ? "DLAA" : "DLSS") : Mode == Upscaler.STP ? "STP" : percent >= 99.9f ? "TAA" : "FSR 2";
            string s = $"Upscaling: {Name(Mode)} -> {tech} ({inH}p -> {outH}p)";
            s += "   ·   " + LumiText.T("u.raytracing") + ": " + (!RayTracingAvailable ? LumiText.T("u.notAvail") : RayTracing ? LumiText.T("ui.on") : LumiText.T("ui.off"));
            s += "   ·   Frame Generation: in Unity nicht verfügbar";
            if (wantsNvidia && !DlssAvailable && Mode != Upscaler.Native) s += "   ·   (kein DLSS auf dieser Karte -> FSR 2)";
            return s;
        }
    }
}
