// Einstellungen (Grafik, Audio, Steuerung) – eigene Datei neben dem Spielstand, wirken sofort.
using System;
using UnityEngine;

namespace Lumi
{
    [Serializable]
    public class LumiSettings
    {
        // Grafik
        public int upscaler = (int)Upscaler.Auto;
        public bool rayTracing = true;
        public int quality = 3;            // 0 Niedrig, 1 Mittel, 2 Hoch, 3 Ultra
        public int displayMode = 0;        // 0 Randloses Vollbild, 1 Exklusiv-Vollbild, 2 Fenster
        public int resW, resH;             // 0 = Bildschirm-Auflösung
        public bool vsync = true;
        public int fpsLimit = 0;           // 0 = unbegrenzt
        public int fov = 60;
        public float brightness = 0f;      // Belichtungs-Korrektur in EV (-2 … +2)
        public bool showFps;
        public bool autoUpdate = true;     // beim Start nach einer neuen Version suchen (LumiUpdater)
        // Audio (0 … 1)
        public float master = 0.8f, music = 0.7f, sfx = 0.9f;
        // Spiel
        public int slot = 1;               // zuletzt benutzter Speicherplatz
        public string lang = "";          // "" = Systemsprache
        // Steuerung
        public float mouseSens = 1f, padSens = 1f;
        public bool invertY;

        public static readonly string[] QualityNames = { "Niedrig", "Mittel", "Hoch", "Ultra" };
        public static readonly string[] DisplayNames = { "Randloses Vollbild", "Exklusiv-Vollbild", "Fenster" };
        public static readonly int[] FpsLimits = { 0, 30, 60, 90, 120, 144, 165, 240 };

        public static LumiSettings Current = new LumiSettings();
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "lumi-settings.json");

        public static void Load(LumiSave legacy)
        {
            try
            {
                if (System.IO.File.Exists(Path)) { Current = JsonUtility.FromJson<LumiSettings>(System.IO.File.ReadAllText(Path)) ?? new LumiSettings(); return; }
            }
            catch (Exception e) { Debug.LogWarning("[Lumi] Einstellungen nicht lesbar: " + e.Message); }
            Current = new LumiSettings();
            if (legacy != null) { Current.upscaler = legacy.upscaler; Current.rayTracing = legacy.rayTracing; } // ältere Spielstände
        }

        public static void Store()
        {
            try { System.IO.File.WriteAllText(Path, JsonUtility.ToJson(Current, true)); }
            catch (Exception e) { Debug.LogWarning("[Lumi] Einstellungen nicht gespeichert: " + e.Message); }
        }

        // Alles anwenden (beim Start und nach jeder Änderung im Menü)
        public static void Apply(Camera cam, bool display)
        {
            var s = Current;
            LumiGraphics.Mode = (Upscaler)Mathf.Clamp(s.upscaler, 0, (int)Upscaler.Count - 1);
            LumiGraphics.RayTracing = s.rayTracing;
            LumiGraphics.Quality = Mathf.Clamp(s.quality, 0, 3);
            LumiGraphics.Brightness = s.brightness;
            QualitySettings.vSyncCount = s.vsync ? 1 : 0;
            Application.targetFrameRate = s.fpsLimit > 0 ? s.fpsLimit : -1;
            AudioListener.volume = s.master;
            if (cam) cam.fieldOfView = Mathf.Clamp(s.fov, 50, 100);
            if (display)
            {
                var mode = s.displayMode == 1 ? FullScreenMode.ExclusiveFullScreen : s.displayMode == 2 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
                int w = s.resW > 0 ? s.resW : Screen.currentResolution.width, h = s.resH > 0 ? s.resH : Screen.currentResolution.height;
                if (mode == FullScreenMode.Windowed && s.resW <= 0) { w = Mathf.RoundToInt(w * 0.75f); h = Mathf.RoundToInt(h * 0.75f); }
                if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode) Screen.SetResolution(w, h, mode);
            }
            LumiGraphics.Apply(cam);
            LumiGraphics.ApplySettings();
        }
    }
}
