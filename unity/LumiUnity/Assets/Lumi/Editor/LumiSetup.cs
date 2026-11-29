// Einrichtung im Editor – per Menü "Lumi" oder automatisch aus Build-LumiUnity.ps1 (Batch-Modus):
//   1. Pakete (HDRP, glTFast)          → Lumi > 1. Pakete installieren
//   2. HDRP + DLSS/FSR/STP + DX12/Vulkan → Lumi > 2. Grafik einrichten
//   3. Level aus dem Web-Export kopieren → Lumi > 3. Level importieren
//   4. Windows-Build                    → Lumi > 4. Windows-Build (Lumi.exe)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if LUMI_HDRP
using UnityEngine.Rendering.HighDefinition;
#endif

namespace Lumi.EditorTools
{
    public static class LumiSetup
    {
        const string Root = "Assets/Lumi";
        const string ScenePath = "Assets/Lumi/Lumi.unity";
        static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        static string ExportDir => Environment.GetEnvironmentVariable("LUMI_EXPORT") is string e && e.Length > 0 ? e : Path.Combine(RepoRoot, "unreal", "LumiUE", "Import");
        static string DataDir => Path.Combine(RepoRoot, "unreal", "LumiUE", "Content", "Lumi", "Data");

        static void Log(string s) => Debug.Log("[Lumi] " + s);

        // ---------- 1. Pakete ----------
        static readonly string[] Packages = { "com.unity.render-pipelines.high-definition", "com.unity.cloud.gltfast" };
        static readonly Queue<string> pkgQueue = new Queue<string>();
        static AddRequest pkgReq;
        static bool exitWhenDone, pkgFailed;

        [MenuItem("Lumi/1. Pakete installieren (HDRP, glTFast)")]
        public static void InstallPackages()
        {
            pkgQueue.Clear(); pkgFailed = false;
            // schon vorhandene überspringen: eingebettete (Packages/<name>, z. B. glTFast mit Raytracing-Korrektur) oder im Manifest
            string pkgDir = Path.Combine(Application.dataPath, "..", "Packages");
            string manifest = File.ReadAllText(Path.Combine(pkgDir, "manifest.json"));
            foreach (var p in Packages)
                if (!Directory.Exists(Path.Combine(pkgDir, p)) && !manifest.Contains("\"" + p + "\"")) pkgQueue.Enqueue(p);
                else Log("Schon vorhanden: " + p);
            pkgReq = null;
            EditorApplication.update += WaitPackages;
            Log("Pakete werden installiert …");
        }

        // nacheinander installieren (ohne Versionsnummer → passend zur Editor-Version)
        static void WaitPackages()
        {
            if (pkgReq != null)
            {
                if (!pkgReq.IsCompleted) return;
                if (pkgReq.Status == StatusCode.Success) Log("Installiert: " + pkgReq.Result.name + " " + pkgReq.Result.version);
                else { pkgFailed = true; Debug.LogError("[Lumi] Paket-Installation fehlgeschlagen: " + pkgReq.Error?.message); }
                pkgReq = null;
            }
            if (pkgQueue.Count > 0) { pkgReq = Client.Add(pkgQueue.Dequeue()); return; }
            EditorApplication.update -= WaitPackages;
            Log(pkgFailed ? "Pakete: mit Fehlern fertig." : "Pakete fertig.");
            if (exitWhenDone) EditorApplication.Exit(pkgFailed ? 1 : 0);
        }

        // Batch: -executeMethod Lumi.EditorTools.LumiSetup.BatchPackages (ohne -quit, beendet sich selbst)
        const string BatchKey = "Lumi.BatchPackages";
        public static void BatchPackages() { SessionState.SetBool(BatchKey, true); exitWhenDone = true; InstallPackages(); }

        // Ein neues Paket (HDRP) lädt den Script-Code neu: dabei gehen Warteschlange und update-Handler verloren.
        // Darum nach jedem Neuladen weitermachen, bis alle Pakete im Manifest stehen, und dann Unity beenden.
        [InitializeOnLoadMethod]
        static void ResumeBatchPackages()
        {
            if (!Application.isBatchMode || !SessionState.GetBool(BatchKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                string manifest = File.ReadAllText(Path.Combine(Application.dataPath, "..", "Packages", "manifest.json"));
                if (Packages.All(p => manifest.Contains("\"" + p + "\"")))
                {
                    Log("Pakete fertig (nach Neuladen).");
                    EditorApplication.Exit(0);
                }
                else { exitWhenDone = true; InstallPackages(); }
            };
        }

        // ---------- 2. Grafik ----------
        [MenuItem("Lumi/2. Grafik einrichten (HDRP, DLSS, DX12/Vulkan)")]
        public static void SetupGraphics()
        {
            // Windows: DirectX 12 zuerst (Raytracing + DLSS), Vulkan als zweite API (Start mit -force-vulkan)
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D12, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Lumi";
            PlayerSettings.productName = "Lumi";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            SetPlayerSetting("activeInputHandler", 2); // alter Input Manager + neues Input System

#if LUMI_HDRP
            Directory.CreateDirectory(Root + "/Settings");
            string assetPath = Root + "/Settings/LumiHDRP.asset";
            var asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(assetPath);
            if (!asset)
            {
                asset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            var so = new SerializedObject(asset);
            void B(string p, bool v) { var sp = so.FindProperty("m_RenderPipelineSettings." + p); if (sp != null) sp.boolValue = v; else Log("(nicht vorhanden in dieser HDRP-Version: " + p + ")"); }
            void F(string p, float v) { var sp = so.FindProperty("m_RenderPipelineSettings." + p); if (sp != null) sp.floatValue = v; }
            B("supportRayTracing", true);
            B("supportSSR", true);
            B("supportSSGI", true);
            B("supportSSAO", true);
            B("supportVolumetrics", true);
            B("supportVolumetricClouds", true);
            B("supportMotionVectors", true);
            B("dynamicResolutionSettings.enabled", true);
            B("dynamicResolutionSettings.enableDLSS", true);
            B("dynamicResolutionSettings.DLSSUseOptimalSettings", false);
            F("dynamicResolutionSettings.minPercentage", 33f);
            F("dynamicResolutionSettings.maxPercentage", 100f);
            var type = so.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.dynResType");
            if (type != null) type.enumValueIndex = 1; // Hardware
            // Reihenfolge der Upscaler: DLSS, dann FSR 2, dann STP (ältere HDRP-Versionen: Enum-Liste)
            var names = so.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.advancedUpscalerNames");
            if (names != null && names.isArray)
            {
                string[] want = { "DLSS", "FSR2", "STP" };
                names.arraySize = want.Length;
                for (int i = 0; i < want.Length; i++) names.GetArrayElementAtIndex(i).stringValue = want[i];
            }
            var prio = so.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.advancedUpscalersByPriority");
            if (prio != null && prio.isArray && (names == null || !names.isArray))
            {
                int[] want = { 0, 1, 2 }; // DLSS, FSR2, STP
                prio.arraySize = want.Length;
                for (int i = 0; i < want.Length; i++) prio.GetArrayElementAtIndex(i).enumValueIndex = want[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            QualitySettings.SetQualityLevel(cur, false);
            // Material für die Formen, die das Spiel selbst erzeugt (CreatePrimitive hat sonst im Build kein HDRP-Material → pink)
            Directory.CreateDirectory(Root + "/Resources");
            string litPath = Root + "/Resources/LumiLit.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(litPath))
            {
                var lit = new Material(Shader.Find("HDRP/Lit"));
                HDMaterial.ValidateMaterial(lit);
                AssetDatabase.CreateAsset(lit, litPath);
            }
            // Gras: HDRP/Lit, beidseitig, Instancing (LumiGrass, Graphics.RenderMeshInstanced)
            string grassPath = Root + "/Resources/LumiGrass.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(grassPath))
            {
                var gm = new Material(Shader.Find("HDRP/Lit")) { enableInstancing = true };
                gm.SetFloat("_DoubleSidedEnable", 1f); gm.SetFloat("_DoubleSidedNormalMode", 1f); gm.SetFloat("_Smoothness", 0.15f);
                HDMaterial.ValidateMaterial(gm);
                AssetDatabase.CreateAsset(gm, grassPath);
            }
            // Partikel: HDRP/Unlit, transparent, beidseitig, additiv bzw. Alpha-Mischung (LumiFx.Burst)
            foreach (var (pname, blend) in new[] { ("LumiParticleAdd", 1f), ("LumiParticle", 0f) })
            {
                string pp = Root + "/Resources/" + pname + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(pp)) continue;
                var pm = new Material(Shader.Find("HDRP/Unlit"));
                pm.SetFloat("_SurfaceType", 1f); pm.SetFloat("_BlendMode", blend);
                pm.SetFloat("_DoubleSidedEnable", 1f); pm.SetFloat("_ZWrite", 0f); pm.SetFloat("_TransparentZWrite", 0f);
                pm.SetFloat("_EnableFogOnTransparent", 1f);
                pm.SetFloat("_EmissiveExposureWeight", 0f);
                HDMaterial.ValidateMaterial(pm);
                AssetDatabase.CreateAsset(pm, pp);
            }
            Log("HDRP eingerichtet: Raytracing, SSGI, SSR, volumetrischer Nebel, dynamische Auflösung mit DLSS/FSR 2/STP.");
#else
            Log("HDRP ist noch nicht installiert – zuerst 'Lumi > 1. Pakete installieren', danach dieses Menü erneut.");
#endif
            AssetDatabase.SaveAssets();
            EnsureScene();
        }

        static void SetPlayerSetting(string prop, int value)
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps == null) return;
            var so = new SerializedObject(ps);
            var p = so.FindProperty(prop);
            if (p != null) { p.intValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // leere Szene – das Spiel baut alles selbst (LumiGame startet automatisch)
        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ---------- 3. Level ----------
        [MenuItem("Lumi/3. Level importieren")]
        public static void ImportLevels() => ImportLevels(Environment.GetEnvironmentVariable("LUMI_ONLY"));

        public static void ImportLevels(string only)
        {
            if (!Directory.Exists(ExportDir)) { Debug.LogError($"[Lumi] Export fehlt: {ExportDir} – im Repo zuerst 'npm run export:unreal' ausführen."); return; }
            var filter = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(',').Select(s => s.Trim()));
            string res = Root + "/Resources";
            Directory.CreateDirectory(res + "/Levels"); Directory.CreateDirectory(res + "/Models"); Directory.CreateDirectory(res + "/Data");
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var f in Directory.GetFiles(ExportDir, "*.glb"))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    string lvl = string.Join("_", name.Split('_').Take(2));
                    if (filter != null && !filter.Contains(lvl)) continue;
                    if (Copy(f, $"{res}/Levels/{name}.glb")) n++;
                }
                string models = Path.Combine(ExportDir, "Models");
                if (Directory.Exists(models))
                    foreach (var f in Directory.GetFiles(models, "*.glb")) if (Copy(f, $"{res}/Models/{Path.GetFileName(f)}")) n++;
                // Texte in 6 Sprachen (tools/export-i18n.mjs)
                string langDir = Path.Combine(RepoRoot, "unreal", "LumiUE", "Content", "Lumi", "Lang");
                if (Directory.Exists(langDir))
                {
                    Directory.CreateDirectory(res + "/Lang");
                    foreach (var f in Directory.GetFiles(langDir, "*.json")) if (Copy(f, $"{res}/Lang/{Path.GetFileName(f)}")) n++;
                }
                else Debug.LogWarning("[Lumi] Texte fehlen: " + langDir + " – im Repo 'node tools/export-i18n.mjs' ausführen.");
                // Ton (tools/export-unreal.cjs --only-audio): Effekte → Resources/Audio, Musik → Resources/Music
                string audioDir = Path.Combine(RepoRoot, "unreal", "LumiUE", "Content", "Lumi", "Audio");
                foreach (var (sub, dst) in new[] { ("Sfx", "Audio"), ("Music", "Music") })
                {
                    string src = Path.Combine(audioDir, sub);
                    if (!Directory.Exists(src)) { Debug.LogWarning("[Lumi] Ton fehlt: " + src + " – im Repo 'node tools/export-unreal.cjs --only-audio' ausführen."); continue; }
                    Directory.CreateDirectory($"{res}/{dst}");
                    foreach (var f in Directory.GetFiles(src, "*.wav")) if (Copy(f, $"{res}/{dst}/{Path.GetFileName(f)}")) n++;
                }
                if (Directory.Exists(DataDir))
                    foreach (var f in Directory.GetFiles(DataDir, "W*.json"))
                    {
                        string lvl = Path.GetFileNameWithoutExtension(f);
                        if (filter != null && !filter.Contains(lvl)) continue;
                        if (Copy(f, $"{res}/Data/{Path.GetFileName(f)}")) n++;
                    }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Log($"{n} Dateien kopiert, Unity importiert sie jetzt (glTFast) …");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Log("Import fertig.");
        }

        static bool Copy(string from, string to)
        {
            if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(from).Length && File.GetLastWriteTimeUtc(to) >= File.GetLastWriteTimeUtc(from)) return false;
            File.Copy(from, to, true);
            return true;
        }

        // ---------- 4. Build ----------
        [MenuItem("Lumi/4. Windows-Build (Lumi.exe)")]
        public static void BuildWindows()
        {
            EnsureScene();
            string vf = Path.Combine(Application.dataPath, "..", "version.txt");
            if (File.Exists(vf)) PlayerSettings.bundleVersion = File.ReadAllText(vf).Trim();
            SetIcon();
            PlayerSettings.productName = ExeName; // Fenstertitel, Taskleiste, Ordner der Spielstände
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Windows"));
            // alten Build entfernen (sonst landen z. B. die alte Lumi.exe und Lumi_Data mit im Installer)
            if (Directory.Exists(outDir)) try { Directory.Delete(outDir, true); } catch (Exception e) { Log("Alter Build nicht ganz gelöscht: " + e.Message); }
            Directory.CreateDirectory(outDir);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, ExeName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC, // Leveldaten komprimiert: Download/Installer viel kleiner
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Log($"Version {PlayerSettings.bundleVersion}");
            Log($"Build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} Fehler -> {opts.locationPathName}");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public const string ExeName = "LUMI und das Morgenlicht";

        // Spiel-Symbol (Lumi mit Flamme) für Lumi.exe, Taskleiste und Fenster – aus assets/icon-1024.png des Web-Spiels
        static void SetIcon()
        {
            string src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "assets", "icon-1024.png"));
            if (!File.Exists(src)) { Log("Symbol fehlt: " + src); return; }
            string dst = Root + "/Icon/LumiIcon.png";
            Directory.CreateDirectory(Root + "/Icon");
            if (!File.Exists(dst) || new FileInfo(dst).Length != new FileInfo(src).Length) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (ti != null && (ti.textureType != TextureImporterType.Default || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed || !ti.alphaIsTransparency))
            {
                ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            if (!tex) return;
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any); // Standard-Symbol
            var sizes = PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Application);
            var arr = new Texture2D[sizes.Length]; for (int i = 0; i < arr.Length; i++) arr[i] = tex;
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, arr, IconKind.Application);
            AssetDatabase.SaveAssets();
            Log($"Symbol gesetzt ({sizes.Length} Größen)");
        }

        // Batch: Grafik + Import + Build in einem Aufruf (-quit)
        public static void BatchAll()
        {
            SetupGraphics();
            ImportLevels();
            if (Environment.GetEnvironmentVariable("LUMI_NOBUILD") != "1") BuildWindows();
        }
    }
}
