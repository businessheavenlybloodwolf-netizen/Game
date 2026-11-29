// Pause- und Einstellungsmenü (Esc / Start): Weiterspielen, Einstellungen (Grafik, Audio, Steuerung), Steuerung, Reich, Beenden.
// Bedienung: Maus (zeigen, klicken; Pfeile < > ändern), Tastatur (Pfeile/WASD, Enter, Esc, Q/E für Reiter),
// Controller (Stick/Steuerkreuz, A, B, LB/RB für Reiter, Start).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lumi
{
    public class LumiMenu : MonoBehaviour
    {
        enum Page { None, Pause, Settings, Controls }
        class Item
        {
            public string Label; public Func<string> Value; public Action<int> Change; public Action Activate; public bool Enabled = true;
        }

        public static LumiMenu Instance;
        public static bool Open => Instance != null && Instance.page != Page.None;

        Page page = Page.None;
        int sel, tab;
        static readonly string[] Tabs = { "Grafik", "Audio", "Steuerung" };
        List<Item> items = new List<Item>();
        Vector2 lastMouse;
        GUIStyle title, row, val, hint, tabSt;
        Texture2D white;
        float fpsAcc; int fpsFrames; float fps;
        List<Vector2Int> resolutions;

        void Awake() { Instance = this; white = Texture2D.whiteTexture; }

        LumiGame G => LumiGame.Instance;
        LumiSettings S => LumiSettings.Current;

        // ---------- Öffnen / Schließen ----------
        void Show(Page p, int select = 0)
        {
            page = p; sel = select;
            Build();
            sel = Mathf.Clamp(sel, 0, Mathf.Max(0, items.Count - 1));
            while (sel < items.Count - 1 && !items[sel].Enabled) sel++;
        }

        void OpenPause() { G.SetPaused(true); Show(Page.Pause); }

        // Diagnose: 0 = Pause, 1..3 = Einstellungen (Reiter), 4 = Steuerung, -1 = schließen
        public void DiagShow(int what)
        {
            if (what < 0) { Close(); return; }
            G.SetPaused(true);
            if (what == 0) Show(Page.Pause); else if (what == 4) Show(Page.Controls); else { tab = what - 1; Show(Page.Settings); }
        }
        void Close() { page = Page.None; G.SetPaused(false); }

        void Changed(bool display = false)
        {
            LumiSettings.Store();
            LumiSettings.Apply(G ? G.Cam : null, display);
        }

        // ---------- Einträge ----------
        void Build()
        {
            items.Clear();
            switch (page)
            {
                case Page.Pause:
                    items.Add(new Item { Label = "Weiterspielen", Activate = Close });
                    items.Add(new Item { Label = "Einstellungen", Activate = () => { tab = 0; Show(Page.Settings); } });
                    items.Add(new Item { Label = "Steuerung", Activate = () => Show(Page.Controls) });
                    if (G && G.Index >= 0) items.Add(new Item { Label = "Zurück ins Reich", Activate = () => { Close(); G.Travel("kingdom", 0); } });
                    items.Add(new Item { Label = "Spiel beenden", Activate = () => G.QuitGame() });
                    break;
                case Page.Controls:
                    items.Add(new Item { Label = "Zurück", Activate = () => Show(Page.Pause, 2) });
                    break;
                case Page.Settings:
                    if (tab == 0) BuildGraphics();
                    else if (tab == 1) BuildAudio();
                    else BuildControls();
                    items.Add(new Item { Label = "Zurück", Activate = () => Show(Page.Pause, 1) });
                    break;
            }
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
        static string OnOff(bool b) => b ? "An" : "Aus";

        void BuildGraphics()
        {
            int nUp = (int)Upscaler.Count;
            items.Add(new Item { Label = "Hochskalierung", Value = () => LumiGraphics.Name((Upscaler)S.upscaler), Change = d => { S.upscaler = Wrap(S.upscaler + d, nUp); Changed(); } });
            items.Add(new Item
            {
                Label = "Raytracing", Enabled = LumiGraphics.RayTracingAvailable,
                Value = () => LumiGraphics.RayTracingAvailable ? OnOff(S.rayTracing) : "nicht verfügbar",
                Change = d => { S.rayTracing = !S.rayTracing; Changed(); }
            });
            items.Add(new Item { Label = "Grafikqualität", Value = () => LumiSettings.QualityNames[S.quality], Change = d => { S.quality = Wrap(S.quality + d, 4); Changed(); } });
            items.Add(new Item { Label = "Anzeigemodus", Value = () => LumiSettings.DisplayNames[S.displayMode], Change = d => { S.displayMode = Wrap(S.displayMode + d, 3); Changed(true); } });
            items.Add(new Item
            {
                Label = "Auflösung",
                Value = () => S.resW > 0 ? $"{S.resW} × {S.resH}" : $"Bildschirm ({Screen.currentResolution.width} × {Screen.currentResolution.height})",
                Change = d =>
                {
                    var list = Resolutions();
                    int i = list.FindIndex(r => r.x == S.resW && r.y == S.resH); // -1 = Bildschirm
                    i = Wrap(i + 1 + d, list.Count + 1) - 1;
                    if (i < 0) { S.resW = 0; S.resH = 0; } else { S.resW = list[i].x; S.resH = list[i].y; }
                    Changed(true);
                }
            });
            items.Add(new Item { Label = "V-Sync", Value = () => OnOff(S.vsync), Change = d => { S.vsync = !S.vsync; Changed(); } });
            items.Add(new Item
            {
                Label = "Bildrate begrenzen", Value = () => S.fpsLimit > 0 ? S.fpsLimit + " FPS" : "unbegrenzt",
                Change = d => { int i = Array.IndexOf(LumiSettings.FpsLimits, S.fpsLimit); S.fpsLimit = LumiSettings.FpsLimits[Wrap((i < 0 ? 0 : i) + d, LumiSettings.FpsLimits.Length)]; Changed(); }
            });
            items.Add(new Item { Label = "Sichtfeld", Value = () => S.fov + "°", Change = d => { S.fov = Mathf.Clamp(S.fov + d * 5, 50, 100); Changed(); } });
            items.Add(new Item { Label = "Helligkeit", Value = () => (S.brightness >= 0 ? "+" : "") + S.brightness.ToString("0.0"), Change = d => { S.brightness = Mathf.Clamp(Mathf.Round((S.brightness + d * 0.25f) * 4f) / 4f, -2f, 2f); Changed(); } });
            items.Add(new Item { Label = "FPS anzeigen", Value = () => OnOff(S.showFps), Change = d => { S.showFps = !S.showFps; Changed(); } });
        }

        void BuildAudio()
        {
            items.Add(new Item { Label = "Gesamtlautstärke", Value = () => Pct(S.master), Change = d => { S.master = Mathf.Clamp01(Mathf.Round((S.master + d * 0.05f) * 20f) / 20f); Changed(); } });
            items.Add(new Item { Label = "Musik", Value = () => Pct(S.music), Change = d => { S.music = Mathf.Clamp01(Mathf.Round((S.music + d * 0.05f) * 20f) / 20f); Changed(); } });
            items.Add(new Item { Label = "Effekte", Value = () => Pct(S.sfx), Change = d => { S.sfx = Mathf.Clamp01(Mathf.Round((S.sfx + d * 0.05f) * 20f) / 20f); Changed(); LumiGame.Sfx("spark"); } });
        }

        void BuildControls()
        {
            items.Add(new Item { Label = "Maus-Empfindlichkeit", Value = () => S.mouseSens.ToString("0.0"), Change = d => { S.mouseSens = Mathf.Clamp(Mathf.Round((S.mouseSens + d * 0.1f) * 10f) / 10f, 0.2f, 3f); Changed(); } });
            items.Add(new Item { Label = "Controller-Empfindlichkeit", Value = () => S.padSens.ToString("0.0"), Change = d => { S.padSens = Mathf.Clamp(Mathf.Round((S.padSens + d * 0.1f) * 10f) / 10f, 0.2f, 3f); Changed(); } });
            items.Add(new Item { Label = "Kamera Y umkehren", Value = () => OnOff(S.invertY), Change = d => { S.invertY = !S.invertY; Changed(); } });
        }

        List<Vector2Int> Resolutions()
        {
            if (resolutions == null)
                resolutions = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Where(r => r.x >= 1024 && r.y >= 576)
                    .Distinct().OrderBy(r => r.x * r.y).ToList();
            return resolutions;
        }

        // ---------- Eingabe ----------
        void Update()
        {
            fpsAcc += Time.unscaledDeltaTime; fpsFrames++;
            if (fpsAcc >= 0.5f) { fps = fpsFrames / fpsAcc; fpsAcc = 0; fpsFrames = 0; }

            if (G == null) return;
            if (page == Page.None)
            {
                if (LumiInput.MenuDown && !G.Busy) OpenPause();
                return;
            }
            if (LumiInput.StartDown) { Close(); return; }
            if (LumiInput.BackDown) { Back(); return; }

            if (page == Page.Settings)
            {
                int t = 0;
                if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4)) t = -1;
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5)) t = 1;
                if (t != 0) { tab = Wrap(tab + t, Tabs.Length); Show(Page.Settings); return; }
            }

            var nav = LumiInput.Nav;
            if (nav.y != 0 && items.Count > 0)
            {
                int n = items.Count, s = sel;
                do { s = Wrap(s - nav.y, n); } while (!items[s].Enabled && s != sel);
                sel = s;
            }
            if (items.Count == 0) return;
            var it = items[sel];
            if (nav.x != 0 && it.Change != null && it.Enabled) it.Change(nav.x);
            if (LumiInput.ConfirmDown && it.Enabled) { if (it.Activate != null) it.Activate(); else it.Change?.Invoke(1); }
        }

        void Back()
        {
            if (page == Page.Pause) Close();
            else Show(Page.Pause, page == Page.Settings ? 1 : 2);
        }

        // ---------- Zeichnen ----------
        void Styles(float k)
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                row = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
                val = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                tabSt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            }
            title.fontSize = Mathf.RoundToInt(46 * k); row.fontSize = Mathf.RoundToInt(28 * k); val.fontSize = Mathf.RoundToInt(28 * k);
            hint.fontSize = Mathf.RoundToInt(20 * k); tabSt.fontSize = Mathf.RoundToInt(26 * k);
        }

        void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }

        void Text(Rect r, string s, GUIStyle st, Color c)
        {
            var o = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.6f * c.a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st);
            st.normal.textColor = o;
        }

        void OnGUI()
        {
            GUI.depth = -10;
            float k = Screen.height / 1080f;
            Styles(k);
            if (S.showFps) Text(new Rect(Screen.width - 200 * k, 10 * k, 180 * k, 40 * k), $"{fps:0} FPS", hint, Color.white);
            if (page == Page.None) return;

            var e = Event.current;
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.03f, 0.12f, 0.62f));
            float w = 900 * k, rowH = 54 * k;
            float x = (Screen.width - w) / 2f, y = Screen.height * 0.14f;
            string head = page == Page.Pause ? "Pause" : page == Page.Settings ? "Einstellungen" : "Steuerung";
            Text(new Rect(x, y, w, 70 * k), head, title, new Color(1f, 0.92f, 0.75f)); y += 90 * k;

            if (page == Page.Settings)
            {
                float tw = w / Tabs.Length;
                for (int i = 0; i < Tabs.Length; i++)
                {
                    var tr = new Rect(x + i * tw, y, tw - 8 * k, 48 * k);
                    Box(tr, i == tab ? new Color(0.98f, 0.78f, 0.35f, 0.9f) : new Color(1, 1, 1, 0.12f));
                    Text(tr, Tabs[i], tabSt, i == tab ? new Color(0.2f, 0.1f, 0.05f) : Color.white);
                    if (e.type == EventType.MouseDown && tr.Contains(e.mousePosition)) { tab = i; Show(Page.Settings); e.Use(); }
                }
                y += 66 * k;
            }
            if (page == Page.Controls) y = DrawControls(x, y, w, k);

            bool mouseMoved = (e.mousePosition - lastMouse).sqrMagnitude > 1f;
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) lastMouse = e.mousePosition;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var r = new Rect(x, y, w, rowH - 6 * k);
                if (mouseMoved && it.Enabled && r.Contains(e.mousePosition)) sel = i;
                bool on = i == sel;
                Box(r, on ? new Color(0.98f, 0.78f, 0.35f, 0.92f) : new Color(1, 1, 1, 0.08f));
                var tc = !it.Enabled ? new Color(1, 1, 1, 0.35f) : on ? new Color(0.2f, 0.1f, 0.05f) : Color.white;
                if (it.Value == null)
                {
                    var c = new GUIStyle(row) { alignment = TextAnchor.MiddleCenter };
                    Text(r, it.Label, c, tc);
                    if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition) && it.Enabled) { sel = i; e.Use(); it.Activate?.Invoke(); return; }
                }
                else
                {
                    Text(new Rect(r.x + 24 * k, r.y, w * 0.5f, r.height), it.Label, row, tc);
                    var vr = new Rect(x + w * 0.5f, r.y, w * 0.5f - 12 * k, r.height);
                    var left = new Rect(vr.x, vr.y, 50 * k, vr.height);
                    var right = new Rect(vr.xMax - 50 * k, vr.y, 50 * k, vr.height);
                    if (it.Enabled) { Text(left, "<", val, tc); Text(right, ">", val, tc); }
                    Text(new Rect(left.xMax, vr.y, vr.width - 100 * k, vr.height), it.Value(), val, tc);
                    if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && it.Enabled && it.Change != null)
                    {
                        sel = i;
                        int d = left.Contains(e.mousePosition) || e.button == 1 ? -1 : 1;
                        it.Change(d); e.Use();
                    }
                }
                y += rowH;
            }

            string h = page == Page.Settings
                ? "Pfeile/Stick: wählen und ändern   ·   Q/E bzw. LB/RB: Reiter   ·   Enter/A: ändern   ·   Esc/B: zurück"
                : "Pfeile/Stick: wählen   ·   Enter/A: bestätigen   ·   Esc/B: zurück";
            Text(new Rect(0, Screen.height - 70 * k, Screen.width, 40 * k), h, hint, new Color(1, 1, 1, 0.75f));
        }

        float DrawControls(float x, float y, float w, float k)
        {
            string[,] rows =
            {
                { "Laufen / Kamera", "WASD / Maus", "linker / rechter Stick" },
                { "Springen, Doppelsprung", "Leertaste", "A" },
                { "Drehung", "linke Maustaste / J", "X" },
                { "Stampfen (in der Luft)", "Umschalt / C", "B, LT" },
                { "Röhre betreten / sprechen", "E", "Y" },
                { "Pause / Menü", "Esc", "Start" },
                { "Hochskalierung wechseln", "F2", "Back" },
                { "Grafik-Info", "F3", "" },
                { "Raytracing an/aus", "F4", "" },
                { "Beenden", "F10", "" },
            };
            float rh = 40 * k;
            Text(new Rect(x, y, w * 0.42f, rh), "Aktion", row, new Color(1f, 0.85f, 0.5f));
            Text(new Rect(x + w * 0.42f, y, w * 0.3f, rh), "Tastatur/Maus", row, new Color(1f, 0.85f, 0.5f));
            Text(new Rect(x + w * 0.72f, y, w * 0.28f, rh), "Controller", row, new Color(1f, 0.85f, 0.5f));
            y += rh;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Text(new Rect(x, y, w * 0.42f, rh), rows[i, 0], row, Color.white);
                Text(new Rect(x + w * 0.42f, y, w * 0.3f, rh), rows[i, 1], row, Color.white);
                Text(new Rect(x + w * 0.72f, y, w * 0.28f, rh), rows[i, 2], row, Color.white);
                y += rh;
            }
            return y + 20 * k;
        }
    }
}
