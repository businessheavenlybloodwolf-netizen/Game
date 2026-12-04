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
        enum Page { None, Pause, Settings, Controls, Title, Slots, SlotActions, Confirm, Travel, QuestLog, Clear, End }
        class Item
        {
            public string Label; public Func<string> Value; public Action<int> Change; public Action Activate; public bool Enabled = true;
            public bool Dim; public string Info; // Dim: grau, aber wählbar (z. B. gesperrte Welt; Info erklärt warum)
        }

        public static LumiMenu Instance;
        public static bool Open => Instance != null && Instance.page != Page.None;
        public static bool InTitle => Instance != null && (Instance.page == Page.Title || Instance.page == Page.Slots || Instance.page == Page.SlotActions
            || (Instance.page == Page.Confirm && Instance.confirmFromTitle) || (Instance.page == Page.Settings && Instance.settingsFromTitle));

        Page page = Page.None;
        int sel, tab;
        static readonly string[] TabKeys = { "ui.graphics", "u.audio", "ui.controls", "u.game" };
        static int TabCount => TabKeys.Length;
        bool slotsNew, confirmFromTitle, settingsFromTitle; int slotSel = 1;
        string confirmText; Action confirmYes, confirmNo;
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

        void OpenPause() { G.SetPaused(true); settingsFromTitle = false; Show(Page.Pause); }
        public void ShowTitle() { G.SetPaused(true); settingsFromTitle = false; confirmFromTitle = false; Show(Page.Title); LumiAudio.Music("title"); }
        public void ShowTravel() { G.SetPaused(true); Show(Page.Travel, G.World); }
        public void ShowClear() { G.SetPaused(true); Show(Page.Clear); }
        public void ShowEnd() { G.SetPaused(true); Show(Page.End); LumiAudio.Music("ending"); }
        void Confirm(string text, Action yes, Action no, bool fromTitle)
        {
            confirmText = text; confirmYes = yes; confirmNo = no; confirmFromTitle = fromTitle;
            Show(Page.Confirm, 1); // „Nein“ vorausgewählt
        }

        // Diagnose: 0 = Pause, 1..3 = Einstellungen (Reiter), 4 = Steuerung, 5 = Titel, 6 = Spielstände, 7 = Reisekarte, -1 = schließen
        public void DiagShow(int what)
        {
            if (what < 0) { Close(); return; }
            G.SetPaused(true);
            if (what == 0) Show(Page.Pause); else if (what == 4) Show(Page.Controls); else if (what == 5) Show(Page.Title);
            else if (what == 6) { slotsNew = true; Show(Page.Slots); } else if (what == 7) Show(Page.Travel, 1); else { tab = what - 1; Show(Page.Settings); }
        }
        void Close() { page = Page.None; G.SetPaused(false); }
        /// Menü ausblenden, ohne die Pause zu ändern (LumiGame lädt gerade ein Reich)
        public void Hide() { page = Page.None; settingsFromTitle = false; confirmFromTitle = false; }

        void Changed(bool display = false)
        {
            LumiSettings.Store();
            LumiSettings.Apply(G ? G.Cam : null, display && !LumiGame.DiagMode);
        }

        // ---------- Einträge ----------
        void Build()
        {
            items.Clear();
            switch (page)
            {
                case Page.Pause:
                    items.Add(new Item { Label = T("ui.resume"), Activate = Close });
                    items.Add(new Item { Label = T("u.settings"), Activate = () => { tab = 0; Show(Page.Settings); } });
                    items.Add(new Item { Label = T("ui.controls"), Activate = () => Show(Page.Controls) });
                    if (G && G.Quests != null) items.Add(new Item { Label = T("quest.log"), Activate = () => Show(Page.QuestLog) });
                    if (G && G.Index >= 0) items.Add(new Item { Label = LumiText.T("ui.backToKingdom"), Activate = () => { Close(); G.Travel("kingdom", 0); } });
                    items.Add(new Item { Label = LumiText.T("ui.mainMenu"), Activate = () => G.ToTitle() });
                    items.Add(new Item { Label = LumiText.T("ui.quit"), Activate = () => G.QuitGame() });
                    break;
                case Page.Title:
                    if (G.Save.HasProgress)
                        items.Add(new Item { Label = $"{LumiText.T("ui.continue")} · {LumiText.T("ui.slot", "n", LumiSave.Slot)}", Activate = () => G.EnterKingdom(G.Save.lastWorld) });
                    items.Add(new Item { Label = LumiText.T("ui.newGame"), Activate = () => { slotsNew = true; Show(Page.Slots, LumiSave.Slot - 1); } });
                    items.Add(new Item { Label = LumiText.T("ui.slots"), Activate = () => { slotsNew = false; Show(Page.Slots, LumiSave.Slot - 1); } });
                    items.Add(new Item { Label = T("u.settings"), Activate = () => { tab = 0; settingsFromTitle = true; Show(Page.Settings); } });
                    if (LumiUpdater.NewVersion != null && LumiUpdater.Instance)
                        items.Add(new Item { Label = LumiText.T("u.update", "v", LumiUpdater.NewVersion), Info = LumiUpdater.Notes, Activate = () => LumiUpdater.Instance.Install() });
                    items.Add(new Item { Label = LumiText.T("ui.quit"), Activate = () => G.QuitGame() });
                    break;
                case Page.Slots:
                    for (int n = 1; n <= LumiSave.Slots; n++)
                    {
                        int slot = n;
                        var sv = slot == LumiSave.Slot ? G.Save : LumiSave.Load(slot);
                        bool used = sv.HasProgress;
                        items.Add(new Item
                        {
                            Label = (slot == LumiSave.Slot ? "> " : "") + LumiText.T("ui.slot", "n", slot),
                            Value = () => used ? $"{sv.MoonCountAll()} {T("ui.moonstones")}  ·  {T("ui.shardCount", "n", sv.BossCount)}" : LumiText.T("ui.slotEmpty"),
                            Activate = () =>
                            {
                                if (slotsNew)
                                {
                                    if (used) Confirm(LumiText.T("ui.overwriteSlot", "n", slot), () => G.NewGame(slot), () => Show(Page.Slots, slot - 1), true);
                                    else G.NewGame(slot);
                                }
                                else if (used) { slotSel = slot; Show(Page.SlotActions); }
                                else G.NewGame(slot);
                            }
                        });
                    }
                    items.Add(new Item { Label = LumiText.T("ui.back"), Activate = () => Show(Page.Title, TitleIndex(slotsNew ? 1 : 2)) });
                    break;
                case Page.SlotActions:
                    items.Add(new Item { Label = LumiText.T("ui.play"), Activate = () => { G.UseSlot(slotSel); G.EnterKingdom(G.Save.lastWorld); } });
                    items.Add(new Item { Label = LumiText.T("ui.exportSave"), Info = LumiText.T("ui.saveInfo") + "  →  " + LumiSaveFile.Folder, Activate = () => {
                        if (slotSel == LumiSave.Slot) G.Save.Store();
                        string path = LumiSaveFile.Export(slotSel);
                        G.Toast(path != null ? LumiText.T("ui.exported") + "  " + System.IO.Path.GetFileName(path) : LumiText.T("ui.exportFail"), 4f);
                        Show(Page.SlotActions, 1);
                    } });
                    items.Add(new Item { Label = LumiText.T("ui.importSave"), Info = LumiSaveFile.Folder, Activate = () => {
                        var f = LumiSaveFile.Newest();
                        var sv = f != null ? LumiSaveFile.Read(f) : null;
                        if (sv == null) { G.Toast(LumiText.T("ui.importBad"), 3f); LumiGame.Sfx("hurt"); return; }
                        int target = slotSel;
                        Confirm(LumiText.T("ui.importConfirm") + "\n" + System.IO.Path.GetFileName(f) + "   ☾ " + sv.MoonCountAll(), () => {
                            sv.Store(target);
                            if (target == LumiSave.Slot) G.Save = LumiSave.Load(target);
                            G.Toast(LumiText.T("ui.importSave") + " ✓", 2.5f);
                            Show(Page.Slots, target - 1);
                        }, () => Show(Page.SlotActions, 2), true);
                    } });
                    for (int m = 1; m <= LumiSave.Slots; m++)
                    {
                        if (m == slotSel) continue;
                        int to = m;
                        items.Add(new Item
                        {
                            Label = $"{LumiText.T("ui.copyTo")} {LumiText.T("ui.slot", "n", to)}",
                            Activate = () =>
                            {
                                Action doCopy = () =>
                                {
                                    if (slotSel == LumiSave.Slot) G.Save.Store();
                                    LumiSave.Copy(slotSel, to);
                                    if (to == LumiSave.Slot) G.Save = LumiSave.Load(to);
                                    G.Toast(LumiText.T("ui.copied", "n", to), 2.5f);
                                    Show(Page.Slots, to - 1);
                                };
                                if (LumiSave.Load(to).HasProgress) Confirm(LumiText.T("ui.overwriteSlot", "n", to), doCopy, () => Show(Page.SlotActions), true);
                                else doCopy();
                            }
                        });
                    }
                    items.Add(new Item
                    {
                        Label = LumiText.T("ui.delete"),
                        Activate = () => Confirm(LumiText.T("ui.deleteConfirm", "n", slotSel), () =>
                        {
                            LumiSave.Delete(slotSel);
                            if (slotSel == LumiSave.Slot) G.Save = new LumiSave();
                            G.Toast(LumiText.T("ui.deleted", "n", slotSel), 2.5f);
                            Show(Page.Slots, slotSel - 1);
                        }, () => Show(Page.SlotActions), true)
                    });
                    items.Add(new Item { Label = LumiText.T("ui.back"), Activate = () => Show(Page.Slots, slotSel - 1) });
                    break;
                case Page.Clear:
                    if (G.BossLevel) items.Add(new Item { Label = T("ui.next"), Activate = () => G.AfterClear(false) });
                    else
                    {
                        items.Add(new Item { Label = T("ui.backToKingdom"), Activate = () => G.AfterClear(false) });
                        items.Add(new Item { Label = T("ui.restartLevel"), Activate = () => G.AfterClear(true) });
                    }
                    break;
                case Page.End:
                    items.Add(new Item { Label = T("ui.continue"), Activate = () => G.EnterKingdom(7) });
                    items.Add(new Item { Label = T("ui.mainMenu"), Activate = () => G.ToTitle() });
                    break;
                case Page.QuestLog:
                    if (G.Quests != null)
                        foreach (var q in G.Quests.List)
                        {
                            var qq = q;
                            string st = qq.State == "done" ? "done" : qq.State == "active" ? "active" : "open";
                            bool moon = G.Save.moons.Contains($"W{G.World}:q{qq.I}");
                            items.Add(new Item
                            {
                                Label = (moon ? "☾ " : "○ ") + qq.Name + "  ·  " + T($"quest.{qq.Type}.title"),
                                Value = () => T("quest.st_" + st), Dim = st == "done",
                            });
                        }
                    items.Add(new Item { Label = T("ui.back"), Activate = () => Show(Page.Pause, 3) });
                    break;
                case Page.Confirm:
                    items.Add(new Item { Label = T("u.yes"), Activate = () => confirmYes?.Invoke() });
                    items.Add(new Item { Label = T("u.no"), Activate = () => confirmNo?.Invoke() });
                    break;
                case Page.Travel:
                    for (int w = 0; w < 8; w++)
                    {
                        int ww = w;
                        bool open = G.Save.KingdomOpen(w), here = w == G.World && G.Index < 0;
                        items.Add(new Item
                        {
                            Label = $"{w + 1} · " + (open ? LumiText.WorldName(w) : "???"),
                            Value = () => $"{G.Save.MoonCount(ww)} {T("ui.moonstones")}" + (G.Save.bosses.Contains($"W{ww}") ? "  ·  " + T("ui.boss") + " ✓" : ""),
                            Dim = !open,
                            Info = here ? LumiText.T("ui.here") : open ? null
                                 : LumiText.T("ui.needTravel", "boss", LumiText.BossName(w - 1), "n", LumiSave.TravelReq[w - 1], "name", LumiText.WorldName(w - 1)),
                            Activate = () => { if (here) Close(); else if (open) { page = Page.None; G.EnterKingdom(ww); } else LumiGame.Sfx("hurt"); }
                        });
                    }
                    items.Add(new Item { Label = LumiText.T("ui.back"), Activate = Close });
                    break;
                case Page.Controls:
                    items.Add(new Item { Label = T("ui.back"), Activate = () => Show(Page.Pause, 2) });
                    break;
                case Page.Settings:
                    if (tab == 0) BuildGraphics();
                    else if (tab == 1) BuildAudio();
                    else if (tab == 2) BuildControls();
                    else BuildGame();
                    items.Add(new Item { Label = LumiText.T("ui.back"), Activate = SettingsBack });
                    break;
            }
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
        static string OnOff(bool b) => b ? T("ui.on") : T("ui.off");
        static string T(string key, params object[] kv) => LumiText.T(key, kv);

        void BuildGraphics()
        {
            int nUp = (int)Upscaler.Count;
            items.Add(new Item { Label = T("ui.upscale"), Value = () => LumiGraphics.Name((Upscaler)S.upscaler), Change = d => { S.upscaler = Wrap(S.upscaler + d, nUp); Changed(); } });
            items.Add(new Item
            {
                Label = T("u.raytracing"), Enabled = LumiGraphics.RayTracingAvailable,
                Value = () => LumiGraphics.RayTracingAvailable ? OnOff(S.rayTracing) : T("u.notAvail"),
                Change = d => { S.rayTracing = !S.rayTracing; Changed(); }
            });
            items.Add(new Item { Label = T("u.quality"), Value = () => T("u.q" + S.quality), Change = d => { S.quality = Wrap(S.quality + d, 4); Changed(); } });
            items.Add(new Item { Label = T("u.display"), Value = () => T("u.d" + S.displayMode), Change = d => { S.displayMode = Wrap(S.displayMode + d, 3); Changed(true); } });
            items.Add(new Item
            {
                Label = T("u.resolution"),
                Value = () => S.resW > 0 ? $"{S.resW} × {S.resH}" : $"{T("u.screen")} ({Screen.currentResolution.width} × {Screen.currentResolution.height})",
                Change = d =>
                {
                    var list = Resolutions();
                    int i = list.FindIndex(r => r.x == S.resW && r.y == S.resH); // -1 = Bildschirm
                    i = Wrap(i + 1 + d, list.Count + 1) - 1;
                    if (i < 0) { S.resW = 0; S.resH = 0; } else { S.resW = list[i].x; S.resH = list[i].y; }
                    Changed(true);
                }
            });
            items.Add(new Item { Label = T("u.vsync"), Value = () => OnOff(S.vsync), Change = d => { S.vsync = !S.vsync; Changed(); } });
            items.Add(new Item
            {
                Label = T("u.fpsLimit"), Value = () => S.fpsLimit > 0 ? S.fpsLimit + " FPS" : T("u.unlimited"),
                Change = d => { int i = Array.IndexOf(LumiSettings.FpsLimits, S.fpsLimit); S.fpsLimit = LumiSettings.FpsLimits[Wrap((i < 0 ? 0 : i) + d, LumiSettings.FpsLimits.Length)]; Changed(); }
            });
            items.Add(new Item { Label = T("u.fov"), Value = () => S.fov + "°", Change = d => { S.fov = Mathf.Clamp(S.fov + d * 5, 50, 100); Changed(); } });
            items.Add(new Item { Label = T("u.brightness"), Value = () => (S.brightness >= 0 ? "+" : "") + S.brightness.ToString("0.0"), Change = d => { S.brightness = Mathf.Clamp(Mathf.Round((S.brightness + d * 0.25f) * 4f) / 4f, -2f, 2f); Changed(); } });
            items.Add(new Item { Label = T("ui.fpsShow"), Value = () => OnOff(S.showFps), Change = d => { S.showFps = !S.showFps; Changed(); } });
        }

        void BuildGame()
        {
            items.Add(new Item
            {
                Label = LumiText.T("ui.language"),
                Value = () => S.lang == "" ? T("u.auto") + " (" + LangName(LumiText.Lang) + ")" : LangName(S.lang),
                Change = d =>
                {
                    var l = LumiText.Languages;
                    int i = l.FindIndex(x => x.Key == S.lang); // -1 = automatisch
                    i = Wrap(i + 1 + d, l.Count + 1) - 1;
                    S.lang = i < 0 ? "" : l[i].Key;
                    LumiText.SetLang(S.lang);
                    LumiSettings.Store();
                    Show(Page.Settings, sel); // Texte in neuer Sprache aufbauen
                }
            });
            items.Add(new Item
            {
                Label = T("u.autoUpdate"), Info = $"{T("u.version")} {Application.version}",
                Value = () => S.autoUpdate ? T("u.yes") : T("u.no"),
                Change = d => { S.autoUpdate = !S.autoUpdate; LumiSettings.Store(); },
            });
        }

        static string LangName(string code) { foreach (var kv in LumiText.Languages) if (kv.Key == code) return kv.Value; return code; }

        // Position im Titelmenü (ohne „Fortsetzen“ verschiebt sich alles um eins)
        int TitleIndex(int i) => G.Save.HasProgress ? i : i - 1;

        void SettingsBack()
        {
            if (settingsFromTitle) { settingsFromTitle = false; Show(Page.Title, TitleIndex(3)); }
            else Show(Page.Pause, 1);
        }

        void BuildAudio()
        {
            items.Add(new Item { Label = T("u.master"), Value = () => Pct(S.master), Change = d => { S.master = Mathf.Clamp01(Mathf.Round((S.master + d * 0.05f) * 20f) / 20f); Changed(); } });
            items.Add(new Item { Label = T("u.music"), Value = () => Pct(S.music), Change = d => { S.music = Mathf.Clamp01(Mathf.Round((S.music + d * 0.05f) * 20f) / 20f); Changed(); } });
            items.Add(new Item { Label = T("u.effects"), Value = () => Pct(S.sfx), Change = d => { S.sfx = Mathf.Clamp01(Mathf.Round((S.sfx + d * 0.05f) * 20f) / 20f); Changed(); LumiGame.Sfx("spark"); } });
        }

        void BuildControls()
        {
            items.Add(new Item { Label = T("u.mouseSens"), Value = () => S.mouseSens.ToString("0.0"), Change = d => { S.mouseSens = Mathf.Clamp(Mathf.Round((S.mouseSens + d * 0.1f) * 10f) / 10f, 0.2f, 3f); Changed(); } });
            items.Add(new Item { Label = T("u.padSens"), Value = () => S.padSens.ToString("0.0"), Change = d => { S.padSens = Mathf.Clamp(Mathf.Round((S.padSens + d * 0.1f) * 10f) / 10f, 0.2f, 3f); Changed(); } });
            items.Add(new Item { Label = T("u.invertY"), Value = () => OnOff(S.invertY), Change = d => { S.invertY = !S.invertY; Changed(); } });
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
                if (LumiInput.MenuDown && !G.Busy && !LumiDialog.Open) OpenPause();
                return;
            }
            if (LumiInput.StartDown && (page == Page.Pause || page == Page.Travel)) { Close(); return; }
            if (LumiInput.BackDown) { Back(); return; }

            if (page == Page.Settings)
            {
                int t = 0;
                if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4)) t = -1;
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5)) t = 1;
                if (t != 0) { tab = Wrap(tab + t, TabCount); Show(Page.Settings); return; }
            }

            var nav = LumiInput.Nav;
            if (nav.y != 0 && items.Count > 0)
            {
                int n = items.Count, s = sel;
                do { s = Wrap(s - nav.y, n); } while (!items[s].Enabled && s != sel);
                if (s != sel) LumiAudio.Play("select");
                sel = s;
            }
            if (items.Count == 0) return;
            var it = items[sel];
            if (nav.x != 0 && it.Change != null && it.Enabled) { it.Change(nav.x); LumiAudio.Play("select"); }
            if (LumiInput.ConfirmDown && it.Enabled) { LumiAudio.Play("confirm"); if (it.Activate != null) it.Activate(); else it.Change?.Invoke(1); }
        }

        void Back()
        {
            switch (page)
            {
                case Page.Pause: case Page.Travel: Close(); break;
                case Page.QuestLog: Show(Page.Pause, 3); break;
                case Page.Title: break; // Titel bleibt offen
                case Page.Slots: Show(Page.Title, TitleIndex(slotsNew ? 1 : 2)); break;
                case Page.SlotActions: Show(Page.Slots, slotSel - 1); break;
                case Page.Confirm: confirmNo?.Invoke(); break;
                case Page.Settings: SettingsBack(); break;
                default: Show(Page.Pause, 2); break;
            }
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

        bool panelMode;
        void Text(Rect r, string s, GUIStyle st, Color c)
        {
            if (panelMode)
            {
                float lum = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                var ink = c.b < 0.7f && c.r > 0.9f && c.g < 0.95f && lum > 0.6f ? LumiUi.Hex(0xa0521e) : LumiUi.Ink; // gelbliche Hinweise → Orange-Braun
                if (lum > 0.6f) c = new Color(ink.r, ink.g, ink.b, c.a);
                var o2 = st.normal.textColor; st.normal.textColor = c; GUI.Label(r, s, st); st.normal.textColor = o2;
                return;
            }
            var o = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.6f * c.a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st);
            st.normal.textColor = o;
        }

        static void Button(Rect r, bool on, bool enabled, float k)
        {
            if (on) { float g = r.width * 0.02f, gh = r.height * 0.02f; r = new Rect(r.x - g, r.y - gh - 3 * k, r.width + 2 * g, r.height + 2 * gh); }
            var o = GUI.color; if (!enabled) GUI.color = new Color(1, 1, 1, 0.55f);
            LumiUi.Panel(r, on ? LumiUi.Gold : LumiUi.CreamBtn, LumiUi.Brown, 16 * k, 3 * k, (on ? 8 : 5) * k, LumiUi.Brown);
            GUI.color = o;
        }

        float panelBottom = -1f;

        void OnGUI()
        {
            GUI.depth = -10;
            float k = Screen.height / 1080f;
            Styles(k);
            if (LumiHud.FadeA > 0f) Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, Mathf.Clamp01(LumiHud.FadeA)));
            if (S.showFps) Text(new Rect(20 * k, Screen.height - 50 * k, 180 * k, 40 * k), $"{fps:0} FPS", hint, Color.white); // unten links: oben rechts liegen die Pillen
            if (page == Page.None) return;

            var e = Event.current;
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.03f, 0.12f, InTitle ? 0.45f : 0.62f));
            float w = 900 * k, rowH = 54 * k;
            float x = (Screen.width - w) / 2f, y = Screen.height * 0.14f;
            bool usePanel = page != Page.Title && page != Page.End;
            if (usePanel)
            {
                // Menüfenster (.panel): creme, 4px brauner Rand, Radius 26, Höhe aus dem letzten Bild
                float bottom = panelBottom > y ? panelBottom : y + 600 * k;
                LumiUi.Panel(new Rect(x - 40 * k, y - 30 * k, w + 80 * k, bottom - y + 60 * k), LumiUi.Cream, LumiUi.Brown, 26 * k, 4 * k, 8 * k, new Color(0.23f, 0.12f, 0.08f, 0.6f));
            }
            panelMode = usePanel;
            if (page == Page.End)
            {
                var logo = new GUIStyle(title) { fontSize = Mathf.RoundToInt(130 * k) };
                Text(new Rect(0, y - 60 * k, Screen.width, 160 * k), LumiText.T("ui.theEnd"), logo, new Color(1f, 0.85f, 0.45f));
                Text(new Rect(0, y + 100 * k, Screen.width, 50 * k), LumiText.T("ui.thanks"), title, new Color(1f, 0.95f, 0.85f));
                var wrap = new GUIStyle(row) { wordWrap = true, alignment = TextAnchor.UpperCenter };
                bool all = G.Save.MoonCountAll() >= 8 * 33;
                string body = LumiText.T("ui.endText") + "\n☾ " + G.Save.MoonCountAll() + "\n" + (all ? LumiText.T("ui.allMoonstones") : LumiText.T("ui.keepSearching")) + "\n\n" + LumiText.T("ui.credits");
                Text(new Rect(x - 100 * k, y + 170 * k, w + 200 * k, 300 * k), body, wrap, Color.white);
                y += 480 * k;
            }
            else if (page == Page.Title)
            {
                // Logo wie im Web-Spiel: LUMI + Untertitel
                var logo = new GUIStyle(title) { fontSize = Mathf.RoundToInt(150 * k) };
                LumiUi.Outlined(new Rect(0, y - 40 * k, Screen.width, 180 * k), "LUMI", Mathf.RoundToInt(150 * k), LumiUi.Hex(0xffe066), LumiUi.Brown, TextAnchor.MiddleCenter, 6f * k);
                Text(new Rect(0, y + 130 * k, Screen.width, 60 * k), LumiText.T("ui.subtitle"), title, new Color(1f, 0.95f, 0.85f));
                Text(new Rect(Screen.width - 260 * k, Screen.height - 50 * k, 240 * k, 40 * k), "v" + Application.version, hint, new Color(1, 1, 1, 0.6f));
                y += 240 * k;
            }
            else
            {
                string head = page == Page.Pause ? LumiText.T("ui.pause") : page == Page.Settings ? T("u.settings") : page == Page.Controls ? LumiText.T("ui.controls")
                    : page == Page.Slots ? (slotsNew ? LumiText.T("ui.chooseSlot") : LumiText.T("ui.slots")) : page == Page.SlotActions ? LumiText.T("ui.slot", "n", slotSel)
                    : page == Page.Travel ? LumiText.T("ui.travel") : page == Page.QuestLog ? LumiText.T("quest.log")
                    : page == Page.Clear ? (G.BossLevel ? LumiText.T("ui.bossDefeated", "name", LumiText.BossName(G.World)) : LumiText.T("ui.cleared", "name", LumiText.LevelName(G.World, G.Index)))
                    : "";
                panelMode = false;
                LumiUi.Outlined(new Rect(x, y, w, 70 * k), head, Mathf.RoundToInt(46 * k), LumiUi.Hex(0xffe066), LumiUi.Brown, TextAnchor.MiddleCenter, 3f * k);
                panelMode = true; y += 90 * k;
                if (page == Page.Clear) y = DrawClear(x, y, w, k);
                if (page == Page.Travel) { Text(new Rect(x, y - 24 * k, w, 36 * k), $"{G.Save.MoonCountAll()} {T("ui.moonstones")}", hint, new Color(1f, 0.9f, 0.6f)); y += 24 * k; }
                if (page == Page.Confirm)
                {
                    var wrap = new GUIStyle(row) { wordWrap = true, alignment = TextAnchor.MiddleCenter };
                    Text(new Rect(x, y - 40 * k, w, 140 * k), confirmText, wrap, Color.white); y += 120 * k;
                }
            }

            if (page == Page.Settings)
            {
                float tw = w / TabCount;
                for (int i = 0; i < TabCount; i++)
                {
                    var tr = new Rect(x + i * tw, y, tw - 8 * k, 48 * k);
                    LumiUi.Panel(tr, i == tab ? LumiUi.Gold : LumiUi.Hex(0xf3dfb8), LumiUi.Brown, 14 * k, 3 * k, (i == tab ? 5 : 2) * k, LumiUi.Brown);
                    Text(tr, T(TabKeys[i]), tabSt, LumiUi.Ink);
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
                var r = new Rect(x, y, w, rowH - 10 * k);
                if (mouseMoved && it.Enabled && r.Contains(e.mousePosition)) sel = i;
                bool on = i == sel;
                Button(r, on, it.Enabled, k);
                if (on) r.y -= 3 * k;
                bool pm = panelMode; panelMode = true; // Knopftext dunkel, ohne Schatten
                var tc = !it.Enabled ? LumiUi.Hex(0x4a2a1e, 0.45f) : it.Dim ? LumiUi.Hex(0x4a2a1e, 0.6f) : LumiUi.Ink;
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
                    if (it.Enabled && it.Change != null) { Text(left, "<", val, tc); Text(right, ">", val, tc); }
                    Text(new Rect(left.xMax, vr.y, vr.width - 100 * k, vr.height), it.Value(), val, tc);
                    if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && it.Enabled)
                    {
                        sel = i; e.Use();
                        if (it.Change != null) it.Change(left.Contains(e.mousePosition) || e.button == 1 ? -1 : 1);
                        else { it.Activate?.Invoke(); return; }
                    }
                }
                panelMode = pm;
                y += rowH + 4 * k;
            }

            if (sel >= 0 && sel < items.Count && !string.IsNullOrEmpty(items[sel].Info))
            {
                var wrap = new GUIStyle(hint) { wordWrap = true };
                Text(new Rect(x, y + 6 * k, w, 60 * k), items[sel].Info, wrap, new Color(1f, 0.9f, 0.6f));
                y += 66 * k;
            }
            if (e.type == EventType.Repaint) panelBottom = y;
            panelMode = false;

            string h = page == Page.Settings
                ? T("u.hintSettings")
                : T("u.hintMenu");
            Text(new Rect(0, Screen.height - 70 * k, Screen.width, 40 * k), h, hint, new Color(1, 1, 1, 0.75f));
        }

        // Statistik nach einem geschafften Level (main.js showClear)
        float DrawClear(float x, float y, float w, float k)
        {
            string Fmt(float s) => $"{Mathf.FloorToInt(s / 60)}:{Mathf.FloorToInt(s % 60):00}";
            var lines = new List<string> { $"{T("ui.sparks")}: {G.SparksHere} / {G.SparksTotal}" };
            lines.Add($"{T("ui.time")}: {Fmt(G.LevelTime)}" + (!G.BossLevel && G.Par > 0 ? $"   ({T("ui.par")}: {Fmt(G.Par)})" : ""));
            if (!G.BossLevel)
            {
                string row = "";
                foreach (var id in new[] { "goal" }.Concat(G.LevelMoonIds())) row += G.Save.moons.Contains(G.MoonKeyOf(id)) ? "☾ " : "○ ";
                lines.Add(row.Trim());
            }
            if (G.GotMedal) lines.Add(T("ui.medal"));
            float rh = 46 * k;
            foreach (var l in lines) { Text(new Rect(x, y, w, rh), l, val, Color.white); y += rh; }
            return y + 16 * k;
        }

        float DrawControls(float x, float y, float w, float k)
        {
            string[,] rows =
            {
                { T("u.c0"), "WASD / " + T("u.keyboard").Split('/')[1], T("u.sticks") },
                { T("u.c1"), T("u.space"), "A" },
                { T("u.c2"), T("u.lbm"), "X" },
                { T("u.c3"), T("u.shift"), "B, LT" },
                { T("u.c4"), "E", "Y" },
                { T("u.c5"), "Esc", "Start" },
                { T("u.c6"), "F2", "Back" },
                { T("u.c7"), "F3", "" },
                { T("u.c8"), "F4", "" },
                { T("u.c9"), "F10", "" },
            };
            float rh = 40 * k;
            Text(new Rect(x, y, w * 0.42f, rh), T("u.action"), row, new Color(1f, 0.85f, 0.5f));
            Text(new Rect(x + w * 0.42f, y, w * 0.3f, rh), T("u.keyboard"), row, new Color(1f, 0.85f, 0.5f));
            Text(new Rect(x + w * 0.72f, y, w * 0.28f, rh), T("u.controller"), row, new Color(1f, 0.85f, 0.5f));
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
