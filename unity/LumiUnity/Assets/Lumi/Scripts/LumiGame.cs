// Spielregeln + Level-Bauer. Startet von selbst (keine Szene nötig), liest Resources/Data/<Level>.json
// (aus dem Web-Spiel exportiert), stellt die importierte Szenerie (Resources/Levels/<Level>) auf und erzeugt alle Objekte.
using System;
using System.Collections.Generic;
using UnityEngine;
#if LUMI_HDRP
using UnityEngine.Rendering.HighDefinition;
#endif

namespace Lumi
{
    [DefaultExecutionOrder(-100)]
    public class LumiGame : MonoBehaviour
    {
        public static LumiGame Instance;
        public LumiPlayer Player;
        public LumiSave Save;
        public int World, Index = -1;
        public string Kind = "kingdom", Title = "";
        public float LevelTime;
        public bool Paused, Busy;
        public int SparksHere, SparksTotal;

        Transform level;
        Dictionary<string, object> data;
        readonly List<LumiPortal> portals = new List<LumiPortal>();
        readonly List<LumiNpc> npcs = new List<LumiNpc>();
        readonly List<LumiEnemy> enemies = new List<LumiEnemy>();
        readonly List<LumiCrate> crates = new List<LumiCrate>();
        readonly List<LumiPoundSpot> poundSpots = new List<LumiPoundSpot>();
        readonly List<LumiCheckpoint> checkpoints = new List<LumiCheckpoint>();
        readonly List<LumiHazard> hazards = new List<LumiHazard>();
        LumiBossBase boss;
        public LumiBossBase Boss => boss;
        public LumiQuests Quests;
        // Fundbüro: Brummel liegt irgendwo, wird getragen und bei Glimmling Pip abgegeben
        GameObject lostObj; Vector3 lostHome; string lostState;
        public const int ShopPrice = 100;
        // Mondfunken, Ringlauf, Nebelnester, „alle Funken“, Eis (world.js piece/ringRace/nest/spawnSparkMoonstone, Eis-Kollider)
        class Piece { public GameObject Obj; public Vector3 Pos; public float Base; public bool Taken; }
        readonly List<Piece> pieces = new List<Piece>(); string piecesMoonId; Vector3 piecesMoonPos;
        class Ring { public GameObject Obj; public Vector3 Pos; }
        readonly List<Ring> rings = new List<Ring>(); string ringsId; float ringsTime, ringsT; bool ringsRunning; int ringsIdx;
        class Nest { public string Id; public Vector3 Pos; public List<LumiEnemy> Enemies = new List<LumiEnemy>(); public bool Done; }
        readonly List<Nest> nests = new List<Nest>();
        string sparkMoonId; bool allSparksDone;
        struct IceArea { public bool Cyl; public float X, Z, R, MinX, MaxX, MinZ, MaxZ, Top; }
        readonly List<IceArea> iceAreas = new List<IceArea>();
        public float? RingsLeft => ringsRunning ? Mathf.Max(0f, ringsT) : (float?)null;
        string bannerA, bannerB;
        Vector3 respawn; float respawnYaw, killY = -60f;
        Vector2 boundC; float boundR;
        string toast = ""; float toastT, bannerT;
        Camera cam; int lastW, lastH;
        public Camera Cam => cam;
        public Transform LevelRoot => level;
        public Vector3? ShipPos => hasShip ? shipPos : (Vector3?)null;
        public Vector3? BossPortalPos { get { foreach (var p in portals) if (p && p.TargetType == "boss") return p.transform.position; return null; } }
        public float Par => data != null && U.Get(data, "par") != null ? (float)U.Num(data, "par") : 0f;
        public List<string> LevelMoonIds() { var l = new List<string>(); foreach (var v in U.Arr(data, "moons")) l.Add(U.Str(U.Obj(v), "id")); return l; }
        public string MoonKeyOf(string id) => MoonKey(id);
        public bool GotMedal { get; private set; }
        public static bool DiagMode => Array.IndexOf(Environment.GetCommandLineArgs(), "-lumi-diag") >= 0;
        public void QuitGame() => Quit();

        // ---------- Start ----------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            var g = new GameObject("LumiGame");
            DontDestroyOnLoad(g);
            g.AddComponent<LumiGame>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Physics.autoSyncTransforms = true;
            LumiSave.MigrateOldFolder();                        // Umbenennung „Lumi“ → „LUMI und das Morgenlicht“: Spielstände mitnehmen
            LumiSettings.Load(LumiSave.Load(1));               // ältere Spielstände: Grafik-Einstellungen übernehmen
            LumiSave.Slot = Mathf.Clamp(LumiSettings.Current.slot, 1, LumiSave.Slots);
            if (DiagMode) { LumiSave.Slot = 99; LumiSave.Delete(99); } // Diagnose: eigener, leerer Spielstand (lumi-save-99.json)
            Save = LumiSave.Load();
            LumiText.SetLang(LumiSettings.Current.lang);
            gameObject.AddComponent<LumiMenu>();
            gameObject.AddComponent<LumiAudio>();
            gameObject.AddComponent<LumiDialog>();
            gameObject.AddComponent<LumiDirector>();
            // vorhandene Kameras/Lichter der (leeren) Szene stören nicht – wir bauen eigene
            foreach (var c in FindObjectsOfType<Camera>()) c.gameObject.SetActive(false);
            var lc = LumiCamera.Create();
            DontDestroyOnLoad(lc.gameObject);
            cam = lc.GetComponent<Camera>();
            Player = LumiPlayer.Create();
            DontDestroyOnLoad(Player.gameObject);
            lc.Target = Player.transform;
            LumiSettings.Apply(cam, !DiagMode); // Diagnose: Fenstergröße aus der Kommandozeile behalten
            lastW = Screen.width; lastH = Screen.height;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        void Start()
        {
            LumiUpdater.Create();
            Load(Mathf.Clamp(Save.lastWorld, 0, 7), -1, null);
            if (!DiagMode) LumiMenu.Instance.ShowTitle();
            // Diagnose:  Lumi.exe -lumi-diag <bild.png>  → nach 8 s Bildschirmfoto + Grafikwerte ins Log, dann beenden
            var args = Environment.GetCommandLineArgs();
            int di = Array.IndexOf(args, "-lumi-diag");
            if (di >= 0) StartCoroutine(Diag(di + 1 < args.Length ? args[di + 1] : "lumi-diag.png"));
        }

        System.Collections.IEnumerator Diag(string png)
        {
            yield return new WaitForSecondsRealtime(8f);
            ScreenCapture.CaptureScreenshot(png);
            Debug.Log("[Lumi-Diag] " + LumiGraphics.Describe());
            Debug.Log("[Lumi-Diag] " + LumiGraphics.DiagStack(cam));
            Debug.Log("[Lumi-Diag] Ton: " + LumiAudio.Instance.Describe());
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) Debug.Log($"[Lumi-Diag] Sonne: richtung={l.transform.forward} intensität={l.intensity} einheit={l.lightUnit} farbe={l.color}");
            if (cam) Debug.Log($"[Lumi-Diag] Kamera: pos={cam.transform.position} rot={cam.transform.eulerAngles}");
            yield return new WaitForSecondsRealtime(1f); // Screenshot wird erst am Frame-Ende geschrieben
            // Kamera fest 15° nach oben, damit der Himmel sicher im Bild ist
            if (cam)
            {
                var lc = cam.GetComponent<LumiCamera>(); if (lc) lc.enabled = false;
                cam.transform.rotation = Quaternion.Euler(-15f, cam.transform.eulerAngles.y, 0f);
            }
            yield return new WaitForSecondsRealtime(5f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-himmel.png"));
            yield return new WaitForSecondsRealtime(1f);
            LumiGraphics.DiagFogOff();
            yield return new WaitForSecondsRealtime(5f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-ohne-nebel.png"));
            yield return new WaitForSecondsRealtime(1f);
            // Animation: Kamera wieder frei, 1,5 s geradeaus laufen, dann Sprung + Doppelsprung (Salto)
            if (cam) { var lc2 = cam.GetComponent<LumiCamera>(); if (lc2) { lc2.enabled = true; lc2.SnapBehind(Player.transform.eulerAngles.y); } }
            LumiInput.DiagMove = new Vector2(0f, 1f);
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-laufen1.png"));
            yield return new WaitForSecondsRealtime(0.13f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-laufen2.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            LumiInput.DiagJumpHeld = true; LumiInput.DiagJumpFrame = Time.frameCount + 1;
            yield return new WaitForSecondsRealtime(0.25f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-sprung.png"));
            yield return new WaitForSecondsRealtime(0.2f);
            LumiInput.DiagJumpFrame = Time.frameCount + 1;
            yield return new WaitForSecondsRealtime(0.15f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-salto.png"));
            yield return new WaitForSecondsRealtime(1.2f);
            LumiInput.DiagMove = Vector2.zero; LumiInput.DiagJumpHeld = false;
            Debug.Log($"[Lumi-Diag] nach Lauf: pos={Player.transform.position} boden={Player.Grounded}");
            // Menüs (0 Pause, 1-3 Einstellungs-Reiter, 4 Steuerung)
            string[] menus = { "menue-pause", "menue-grafik", "menue-audio", "menue-steuerung-einst", "menue-steuerung", "menue-titel", "menue-spielstaende", "menue-reise" };
            for (int m = 0; m < menus.Length; m++)
            {
                LumiMenu.Instance.DiagShow(m);
                yield return new WaitForSecondsRealtime(0.5f);
                ScreenCapture.CaptureScreenshot(png.Replace(".png", "-" + menus[m] + ".png"));
                yield return new WaitForSecondsRealtime(0.5f);
            }
            // Sprache: Grafik-Menü und Spielanzeige auf Englisch
            LumiText.SetLang("en");
            LumiMenu.Instance.DiagShow(1);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-menue-grafik-en.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            LumiMenu.Instance.DiagShow(-1);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(png.Replace(".png", "-hud-en.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            LumiText.SetLang(LumiSettings.Current.lang);
            // Röhre „challenge1“ (in den Blütenwiesen früher von einem Baum versperrt): Lumi 6 m davor, Blick auf die Röhre
            foreach (var p in portals)
            {
                if (p.TargetType != "challenge" || p.TargetIndex != 1) continue;
                Vector3 pos = p.transform.position, away = new Vector3(pos.x, 0, pos.z).normalized;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Vector3 stand = pos + away * 6f + Vector3.up * 0.5f;
                float yaw = Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg;
                Player.ResetAt(stand, yaw);
                yield return new WaitForSecondsRealtime(2f);
                ScreenCapture.CaptureScreenshot(png.Replace(".png", "-roehre.png"));
                Debug.Log($"[Lumi-Diag] Röhre challenge1 bei {pos}, Lumi bei {Player.transform.position}");
                yield return new WaitForSecondsRealtime(0.5f);
                break;
            }
            yield return DiagMore(png);
            Application.Quit();
        }

        // ---------- großer Test (nach Punkt 8): HUD, Partikel, Röhre, Abschluss, Ausscheiden, Speicherdatei, alle Reiche und Bosse ----------
        int diagErrors;
        System.Collections.IEnumerator DiagMore(string png)
        {
            string P(string n) => png.Replace(".png", "-" + n + ".png");
            Application.logMessageReceived += (msg, st, type) => { if ((type == LogType.Exception || type == LogType.Error) && diagErrors++ < 25) Debug.Log("[Lumi-Diag] FEHLER: " + msg + " | " + (st ?? "").Split('\n')[0]); };
            // Spielanzeige mit Funken, Quest, Meldung und Banner
            Save.sparks = 42; Toast("Test-Meldung", 3f); Banner("Banner-Test", "Untertitel");
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(P("hud"));
            yield return new WaitForSecondsRealtime(0.5f);
            // Partikel: Funken, Mondsplitter, Staub, Druckring
            Vector3 f0 = Player.Feet;
            LumiFx.Burst(f0 + Vector3.up * 1.5f + Player.transform.forward * 2f, LumiUi.Hex(0xffe066), 24, speed: 7f, size: 0.8f);
            LumiFx.Burst(f0 + Vector3.up * 1f + Player.transform.forward * 2f, LumiUi.Hex(0x9ab8ff), 28, speed: 7f, size: 0.9f, life: 1f);
            LumiFx.Burst(f0, Color.white, 14, speed: 6f, size: 0.7f, add: false, flat: true, life: 0.5f);
            LumiFx.ShockRing(f0, LumiUi.Cream, 3f);
            yield return new WaitForSecondsRealtime(0.18f);
            ScreenCapture.CaptureScreenshot(P("partikel"));
            yield return new WaitForSecondsRealtime(0.5f);
            // Ausscheiden: −10 Funken
            int sp0 = Save.sparks;
            PlayerDied();
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(P("ausscheiden"));
            yield return new WaitForSecondsRealtime(1.6f);
            Debug.Log($"[Lumi-Diag] Ausscheiden: Funken {sp0} → {Save.sparks}, Herzen {Player.Health}, busy={Busy}");
            // Speicherdatei: Export + Einlesen (Testordner, nicht Dokumente)
            Save.Store();
            string tmp = System.IO.Path.Combine(Application.temporaryCachePath, "lumi-diag-export");
            string ex = LumiSaveFile.Export(LumiSave.Slot, tmp);
            var back = ex != null ? LumiSaveFile.Read(ex) : null;
            Debug.Log($"[Lumi-Diag] Speicherdatei: {(ex != null ? System.IO.Path.GetFileName(ex) : "FEHLT")}, gelesen={(back != null)}, Funken={(back != null ? back.sparks : -1)}");
            // Röhre benutzen (Animation) → Herausforderung
            LumiPortal pipe = null;
            foreach (var p in portals) if (p && p.Pipe && !p.Locked && p.TargetType == "challenge") { pipe = p; break; }
            if (pipe)
            {
                Vector3 pos = pipe.transform.position, away = new Vector3(pos.x, 0, pos.z).normalized;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Player.ResetAt(pos + away * 2.2f + Vector3.up * 0.3f, Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg);
                yield return new WaitForSecondsRealtime(1f);
                StartCoroutine(PipeIn(pipe));
                yield return new WaitForSecondsRealtime(0.3f);
                ScreenCapture.CaptureScreenshot(P("roehre-sprung"));
                yield return new WaitForSecondsRealtime(0.45f);
                ScreenCapture.CaptureScreenshot(P("roehre-sinken"));
                yield return new WaitForSecondsRealtime(2.5f);
                ScreenCapture.CaptureScreenshot(P("level"));
                Debug.Log($"[Lumi-Diag] nach Röhre: Welt {World} Level {Index} Lumi {Player.transform.position} Fade {LumiHud.FadeA:0.00}");
                DiagCounts("Level");
                // Abschluss-Bildschirm
                LevelCleared();
                yield return new WaitForSecondsRealtime(3.6f);
                ScreenCapture.CaptureScreenshot(P("abschluss"));
                yield return new WaitForSecondsRealtime(0.5f);
                // zurück ins Reich (aus der Röhre herausspringen)
                LumiMenu.Instance.Hide(); SetPaused(false); Busy = false;
                Travel("kingdom", 0);
                yield return new WaitForSecondsRealtime(0.5f);
                ScreenCapture.CaptureScreenshot(P("roehre-raus"));
                yield return new WaitForSecondsRealtime(1.5f);
                Debug.Log($"[Lumi-Diag] zurück im Reich: Lumi {Player.transform.position} boden={Player.Grounded}");
            }
            else Debug.Log("[Lumi-Diag] keine offene Röhre gefunden");
            // alle Reiche
            for (int w = 0; w < 8; w++)
            {
                Busy = false; SetPaused(false); LumiMenu.Instance.Hide();
                Load(w, -1, null);
                yield return new WaitForSecondsRealtime(3f);
                ScreenCapture.CaptureScreenshot(P($"reich{w}"));
                yield return new WaitForSecondsRealtime(0.4f);
                DiagCounts($"Reich {w}");
            }
            // alle Bosse: in die Arena stellen → Auftritt (Kino-Kamera) → Kampf
            for (int w = 0; w < 8; w++)
            {
                Busy = false; SetPaused(false); LumiMenu.Instance.Hide();
                Load(w, LumiSave.BossIndex, null);
                yield return new WaitForSecondsRealtime(2f);
                if (boss == null) { Debug.Log($"[Lumi-Diag] Boss {w}: FEHLT"); continue; }
                Vector3 c = boss.Center, dir = Player.transform.position - c; dir.y = 0;
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
                Player.ResetAt(c + dir * Mathf.Max(3f, boss.ArenaR - 4f) + Vector3.up * 0.5f, Quaternion.LookRotation(-dir).eulerAngles.y);
                if (LumiCamera.Main) LumiCamera.Main.SnapBehind(Quaternion.LookRotation(-dir).eulerAngles.y);
                yield return new WaitForSecondsRealtime(0.9f);
                ScreenCapture.CaptureScreenshot(P($"boss{w}-auftritt"));
                yield return new WaitForSecondsRealtime(3.5f);
                ScreenCapture.CaptureScreenshot(P($"boss{w}"));
                yield return new WaitForSecondsRealtime(0.4f);
                Debug.Log($"[Lumi-Diag] Boss {w} {boss.Type}: aktiv={boss.Active} hp={boss.Hp}/{boss.MaxHp} Lumi-Herzen={Player.Health} Lumi={Player.transform.position}");
            }
            Debug.Log($"[Lumi-Diag] Fehler im Log: {diagErrors}");
        }

        void DiagCounts(string what)
        {
            int anims = FindObjectsByType<LumiAnimProp>(FindObjectsSortMode.None).Length;
            var gr = FindFirstObjectByType<LumiGrass>();
            int waves = FindObjectsByType<LumiWaves>(FindObjectsSortMode.None).Length;
            int ps = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
            Debug.Log($"[Lumi-Diag] {what}: Gegner {enemies.Count}, bewegte Szenerie {anims}, Gras {(gr ? gr.Count : 0)}, Wellenflächen {waves}, Partikelsysteme {ps}, Zeitrennen {U.Arr(data, "courses").Count}, Funken {SparksTotal}");
        }

        public int MoonsWorld => Save.MoonCount(World);
        bool hasShip; Vector3 shipPos;
        bool NearShip(Vector3 f) => hasShip && Flat(shipPos, f) < 6f && Mathf.Abs(shipPos.y - f.y) < 8f;

        // ---------- Spielstände, Reisen, Hauptmenü ----------
        public void UseSlot(int n)
        {
            if (n != LumiSave.Slot) Save.Store();
            LumiSave.Slot = n; LumiSettings.Current.slot = n; LumiSettings.Store();
            Save = LumiSave.Load(n);
        }

        public void NewGame(int n)
        {
            LumiSave.Slot = n; LumiSettings.Current.slot = n; LumiSettings.Store();
            Save = new LumiSave(); Save.Store();
            if (LumiMenu.Instance) LumiMenu.Instance.Hide();
            SetPaused(false);
            Load(0, -1, null);
            LumiAudio.Music("title");
            Story(LumiText.Arr("story.intro"), 0, "intro", () => EnterKingdom(0));
        }

        /// Textboxen laufen immer zusammen mit einer Zwischensequenz (wie main.js dialog(lines, done, w, scene, opt))
        public void Story(List<object> raw, int w, string scene, Action done, Vector3? opt = null)
        {
            var lines = new List<LumiDialog.Line>();
            foreach (var o in raw)
                if (o is List<object> pair && pair.Count >= 2)
                {
                    string role = pair[0] as string;
                    lines.Add(new LumiDialog.Line { Role = role, Who = role == "b" ? LumiText.BossName(w) : LumiText.T("story.who." + role), Text = pair[1] as string });
                }
            if (lines.Count == 0) { done?.Invoke(); return; }
            if (scene != null && LumiDirector.Instance)
            {
                LumiDirector.Instance.StartScene(scene, raw, w, opt);
                LumiDialog.Show(lines, () => { LumiDirector.Instance.Stop(); done?.Invoke(); }, i => LumiDirector.Instance.Next(i));
            }
            else LumiDialog.Show(lines, done);
        }

        /// ein Satz einer Figur mit Gesprächs-Kamera (scene_talk)
        void Say(string who, string text, string role, Vector3 at, Action done = null)
        {
            LumiDirector.Instance.StartScene("talk", new List<object> { new List<object> { role, text } }, World, at);
            LumiDialog.Show(new List<LumiDialog.Line> { new LumiDialog.Line { Role = role, Who = who, Text = text } },
                () => { LumiDirector.Instance.Stop(); done?.Invoke(); }, i => LumiDirector.Instance.Next(i));
        }

        public void EnterKingdom(int w)
        {
            if (LumiMenu.Instance) LumiMenu.Instance.Hide();
            SetPaused(false);
            w = Mathf.Clamp(w, 0, 7);
            bool first = !Save.seen.Contains(w);
            if (first) Save.seen.Add(w);
            Save.lastWorld = w; Save.Store();
            Load(w, -1, null);
            if (first)
            {
                var lines = new List<object>(LumiText.Arr($"story.before.{w}"));
                if (w == 0) lines.AddRange(LumiText.Arr("story.ship"));
                bannerT = 0f;
                Story(lines, w, "arrive", () => Banner(LumiText.WorldName(w), LumiText.T("ui.kingdom", "n", w + 1)));
            }
        }

        // ---------- Level geschafft: Abschluss mit Statistik (main.js collectShard/showClear) ----------
        public bool BossLevel => Index == LumiSave.BossIndex;
        public bool FinalLevel => BossLevel && World == 7;
        void LevelCleared()
        {
            var r = Save.Rec(World, Index);
            r.done = true;
            r.best = Mathf.Max(r.best, SparksHere);
            if (SparksTotal > 0 && SparksHere >= SparksTotal) r.all = true;
            GotMedal = !BossLevel && Par > 0 && LevelTime <= Par;
            if (GotMedal) r.medal = true;
            r.time = r.time > 0 ? Mathf.Min(r.time, LevelTime) : LevelTime;
            Save.Store();
            LumiAudio.Music(null);
            Sfx("shard"); LumiCamera.Shake(0.2f);
            Banner(FinalLevel ? LumiText.T("ui.coreFound") : BossLevel ? LumiText.T("ui.shardFound") : LumiText.T("ui.moonShard"),
                   BossLevel && !FinalLevel ? LumiText.T("ui.shardCount", "n", Save.BossCount) + " · ☾ +3" : $"☾ {MoonsWorld}");
            Busy = true;
            Invoke(nameof(ShowClear), 3f);
        }
        void ShowClear() { Sfx("clear"); LumiMenu.Instance.ShowClear(); }

        /// „Weiter“ nach dem Abschluss (Boss: Nachher-Sequenz, Finale: Ende)
        public void AfterClear(bool restart)
        {
            int w = World, i = Index;
            if (restart) { if (LumiMenu.Instance) LumiMenu.Instance.Hide(); SetPaused(false); Busy = false; Load(w, i, null); return; }
            if (!BossLevel) { if (LumiMenu.Instance) LumiMenu.Instance.Hide(); SetPaused(false); Busy = false; Travel("kingdom", 0); return; }
            if (LumiMenu.Instance) LumiMenu.Instance.Hide();
            SetPaused(false); Busy = false;
            Story(LumiText.Arr($"story.after.{w}"), w, "after", () =>
            {
                if (FinalLevel) { Ending(); return; }
                Travel("kingdom", 0);
                Toast(MoonsWorld >= LumiSave.TravelReq[Mathf.Min(w, 6)] ? LumiText.T("ui.shipReady") : LumiText.T("ui.needMoonsShip", "n", LumiSave.TravelReq[Mathf.Min(w, 6)]), 3.5f);
            });
        }

        void Ending()
        {
            Load(0, -1, null);
            LumiAudio.Music("ending");
            Story(LumiText.Arr("story.ending"), 7, "ending", () => LumiMenu.Instance.ShowEnd());
        }

        public void ToTitle()
        {
            Save.Store();
            CancelInvoke();
            Load(Mathf.Clamp(Save.lastWorld, 0, 7), -1, null);
            LumiMenu.Instance.ShowTitle();
        }
        public int BossReq => 5 + World;
        string MoonKey(string id) => Index < 0 ? $"W{World}:{id}" : $"W{World}:L{Index}:{id}";

        // ---------- Level laden ----------
        public void Load(int w, int i, string from)
        {
            Busy = true;
            if (level) Destroy(level.gameObject);
            portals.Clear(); npcs.Clear(); enemies.Clear(); crates.Clear(); poundSpots.Clear(); checkpoints.Clear(); hazards.Clear(); boss = null;
            World = w; Index = i; LevelTime = 0f; SparksHere = 0; SparksTotal = 0; course = -1;
            bannerA = bannerB = null;
            Quests = null; lostObj = null; lostState = null;
            pieces.Clear(); rings.Clear(); nests.Clear(); iceAreas.Clear(); ringsRunning = false; allSparksDone = false; sparkMoonId = null; piecesMoonId = null;
            level = new GameObject(U.LevelKey(w, i)).transform;

            var txt = Resources.Load<TextAsset>("Data/" + U.LevelKey(w, i));
            data = txt ? MiniJson.Parse(txt.text) as Dictionary<string, object> : null;
            if (data == null)
            {
                data = new Dictionary<string, object>();
                Toast($"Leveldaten fehlen: Resources/Data/{U.LevelKey(w, i)}.json – im Editor 'Lumi > Level importieren' ausführen", 30f);
            }
            Kind = U.Str(data, "kind", "kingdom");
            Title = U.Str(data, "name", U.LevelKey(w, i));
            LumiAudio.Music(i == 6 ? "bonus" : i == 5 ? (w == 7 ? "finalboss" : "boss") : U.Str(data, "music", "meadow"));
            BuildEnvironment();
            BuildScenery();
            BuildObjects();
            PlacePlayer(from);
            if (i < 0) { Save.lastWorld = w; Save.Store(); }
            bannerT = bannerDur = 5f;
            Busy = false;
        }

        void BuildEnvironment()
        {
            var th = U.Obj(data, "theme");
            // Sonne: Richtung zur Sonne aus dem Web-Spiel → Lichtrichtung (X gespiegelt)
            var sd = U.Arr(th, "sunDir");
            Vector3 toSun = sd.Count == 3 ? U.ToU(U.D(sd[0]), U.D(sd[1]), U.D(sd[2])) : new Vector3(-0.5f, 0.8f, 0.3f);
            var sunGo = new GameObject("Sonne");
            sunGo.transform.SetParent(level, false);
            sunGo.transform.rotation = Quaternion.LookRotation(-toSun.normalized);
            Light sun;
#if LUMI_HDRP
            sunGo.AddHDLight(LightType.Directional);
            sun = sunGo.GetComponent<Light>();
            // Sonne in Lux (AddHDLight ließ "Lumen" stehen – damit war der Physically Based Sky fast schwarz)
            sun.lightUnit = UnityEngine.Rendering.LightUnit.Lux;
            sun.intensity = 100000f * (float)U.Num(th, "sunI", 2.6) / 2.7f; // HDRP: Lux (echtes Sonnenlicht)
#else
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = (float)U.Num(th, "sunI", 2.6) * 0.5f;
#endif
            sun.color = U.Col(th, "sunColor", new Color(1f, 0.95f, 0.85f));
            sun.shadows = LightShadows.Soft;

            Color fog = U.Col(th, "fog", new Color(1f, 0.9f, 0.95f));
            float far = (float)U.Num(th, "fogFar", 280);
#if LUMI_HDRP
            LumiGraphics.BuildVolume(level, fog, far,
                U.Col(th, "skyTop", new Color(0.29f, 0.66f, 0.96f)), U.Col(th, "skyHorizon", new Color(1f, 0.88f, 0.93f)), U.Col(th, "skyBottom", new Color(1f, 0.82f, 0.9f)));
#else
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = (float)U.Num(th, "fogNear", 70); RenderSettings.fogEndDistance = far;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = U.Col(th, "hemiSky", Color.white); RenderSettings.ambientGroundColor = U.Col(th, "hemiGround", Color.gray);
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = U.Col(th, "skyTop", new Color(0.3f, 0.6f, 1f)); }
#endif
        }

        void BuildScenery()
        {
            var prefab = Resources.Load<GameObject>("Levels/" + U.LevelKey(World, Index));
            if (prefab == null)
            {
                Toast($"Szenerie nicht importiert: Resources/Levels/{U.LevelKey(World, Index)}.glb – im Editor 'Lumi > Level importieren' ausführen", 30f);
                U.Shape(PrimitiveType.Cube, level, new Vector3(0, -0.5f, 0), new Vector3(400, 1, 400), new Color(0.3f, 0.6f, 0.3f), true);
                return;
            }
            var g = Instantiate(prefab, level, false);
            g.name = "Szenerie";
            // Kollision = exakte sichtbare Oberfläche (wie im Web-Spiel: Lumi läuft auf dem, was man sieht)
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.GetComponent<Collider>() || mf.sharedMesh == null) continue;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }

        static T Spawn<T>(string name, Transform parent, Vector3 pos) where T : LumiActor => LumiActor.Spawn<T>(name, parent, pos);

        static string QuestText(string type)
        {
            switch (type)
            {
                case "collect": return "Sammle die verstreuten Dinge ein";
                case "deliver": return "Bring ein Paket ans Ziel";
                case "race": return "Wettlauf";
                case "catch": return "Fang das flinke Wesen";
                case "defeat": return "Vertreibe die Unruhestifter";
                case "lanterns": return "Entzünde die Laternen";
                case "lost": return "Finde das Verlorene";
                case "view": return "Erreiche den Aussichtspunkt";
                default: return type;
            }
        }

        void BuildObjects()
        {
            string key = U.LevelKey(World, Index);
            foreach (var v in U.Arr(data, "sparks")) { Spawn<LumiPickup>("Funke", level, U.Vec(v)).Setup(PickupType.Spark, null); SparksTotal++; }
            foreach (var v in U.Arr(data, "hearts")) Spawn<LumiPickup>("Herz", level, U.Vec(v)).Setup(PickupType.Heart, null);
            foreach (var v in U.Arr(data, "moons"))
            {
                var o = U.Obj(v); string id = U.Str(o, "id");
                if (Save.moons.Contains(MoonKey(id))) continue;
                Spawn<LumiPickup>("Mondstein", level, U.Vec(U.Get(o, "pos"))).Setup(PickupType.Moon, id);
            }
            if (U.Get(data, "key") is List<object> kp && !Save.keys.Contains(World)) Spawn<LumiPickup>("Schlüssel", level, U.Vec(kp)).Setup(PickupType.Key, "key");
            if (U.Get(data, "goal") is List<object> gp) Spawn<LumiPickup>("Ziel", level, U.Vec(gp)).Setup(PickupType.Goal, "goal");
            hasShip = Index < 0 && U.Get(data, "ship") is List<object> sp && sp.Count == 3;
            if (hasShip) shipPos = U.Vec(U.Get(data, "ship"));

            foreach (var v in U.Arr(data, "checkpoints"))
            {
                var o = U.Obj(v);
                var c = Spawn<LumiCheckpoint>("Kontrollpunkt", level, U.XYZ(o));
                c.Yaw = U.YawToU(U.Num(o, "yaw"));
                checkpoints.Add(c);
            }

            // Röhren und Tore – Sperr-Regeln wie im Web-Spiel
            void AddPortal(Dictionary<string, object> o, bool pipe)
            {
                var tg = U.Obj(o, "target");
                string type = U.Str(tg, "type", "kingdom"); int idx = (int)U.Num(tg, "i");
                bool locked = U.Bool(o, "locked");
                if (type == "bonus") locked = !Save.keys.Contains(World);
                else if (type == "boss") locked = MoonsWorld < BossReq;
                else locked = false;
                float y = (float)U.Num(o, "y");
                var p = Spawn<LumiPortal>(pipe ? "Röhre" : "Tor", level, U.XYZ(o));
                p.Setup(type, idx, U.Str(o, "name"), locked, pipe, (float)U.Num(o, "top", y + 1.6) - y);
                portals.Add(p);
            }
            foreach (var v in U.Arr(data, "pipes")) AddPortal(U.Obj(v), true);
            foreach (var v in U.Arr(data, "gates")) AddPortal(U.Obj(v), false);

            int ni = 0;
            foreach (var v in U.Arr(data, "npcs"))
            {
                var o = U.Obj(v); string kind = U.Str(o, "kind");
                int q = U.Get(o, "quest") == null ? -1 : (int)U.Num(o, "quest");
                var n = Spawn<LumiNpc>("Figur", level, U.XYZ(o));
                n.Setup(kind, q, "", $"Levels/{key}_Npc_{ni++}");
                npcs.Add(n);
            }
            if (Index < 0 && U.Arr(data, "quests").Count > 0) Quests = new LumiQuests(this, World, level, U.Arr(data, "quests"));
            if (U.Obj(data, "lost") is Dictionary<string, object> lo && !Save.moons.Contains(MoonKey("lost")))
            {
                lostHome = U.XYZ(lo);
                lostObj = U.Model("Models/Brummel", level) ?? U.Shape(PrimitiveType.Sphere, level, Vector3.zero, Vector3.one * 0.7f, new Color(0.69f, 0.54f, 0.85f));
                lostObj.transform.position = lostHome; lostState = "lying";
            }

            foreach (var v in U.Arr(data, "enemies"))
            {
                var o = U.Obj(v); string type = U.Str(o, "type", "nebling");
                var e = Spawn<LumiEnemy>("Gegner " + type, level, U.Vec(U.Get(o, "pos")));
                e.Setup(type, $"Levels/{key}_Enemy_{type}", (float)U.Num(o, "range", 3), U.Str(o, "axis", "x") == "x", (float)U.Num(o, "speed", 2.2), U.Bool(o, "chase"));
                enemies.Add(e);
            }

            foreach (var v in U.Arr(data, "movers"))
            {
                var o = U.Obj(v);
                var m = Spawn<LumiMover>("Bewegte Plattform", level, U.Vec(U.Get(o, "from")));
                m.Shape(U.Str(o, "shape") == "cyl", (float)U.Num(o, "r"), (float)U.Num(o, "w"), (float)U.Num(o, "d"), (float)U.Num(o, "h", 0.8), new Color(0.95f, 0.75f, 0.45f));
                m.From = U.Vec(U.Get(o, "from")); m.To = U.Vec(U.Get(o, "to"));
                m.Period = (float)U.Num(o, "period", 5); m.Phase = (float)U.Num(o, "phase");
                var c = U.Obj(o, "circle");
                if (c != null)
                {
                    m.Circle = true;
                    m.CircleCenter = U.ToU(U.Num(c, "cx"), U.Num(c, "cy"), U.Num(c, "cz"));
                    m.CircleR = (float)U.Num(c, "R"); m.CircleSpeed = (float)U.Num(c, "speed", 1); m.Angle = (float)U.Num(c, "phase");
                }
            }
            foreach (var v in U.Arr(data, "crumbles"))
            {
                var o = U.Obj(v);
                var c = Spawn<LumiCrumble>("Bröckel-Plattform", level, U.Vec(U.Get(o, "pos")));
                c.Shape(U.Str(o, "shape") == "cyl", (float)U.Num(o, "r"), (float)U.Num(o, "w"), (float)U.Num(o, "d"), 0.8f, new Color(1f, 0.8f, 0.6f));
                c.Home = c.transform.position;
            }
            foreach (var v in U.Arr(data, "blinks"))
            {
                var o = U.Obj(v);
                var b = Spawn<LumiBlink>("Blink-Plattform", level, U.Vec(U.Get(o, "pos")));
                b.Group = (int)U.Num(o, "group"); b.Period = (float)U.Num(o, "period", 4);
                b.Col = b.Group != 0 ? new Color(0.42f, 0.83f, 1f) : new Color(1f, 0.48f, 0.72f);
                b.Shape(true, (float)U.Num(o, "r", 1.5), 0, 0, 0.6f, b.Col);
            }
            foreach (var v in U.Arr(data, "ghosts"))
            {
                var o = U.Obj(v);
                Spawn<LumiGhost>("Geister-Plattform", level, U.XYZ(o) - Vector3.up * 0.3f).Shape(true, (float)U.Num(o, "r", 1.4), 0, 0, 0.6f, new Color(0.9f, 0.94f, 1f));
            }
            foreach (var v in U.Arr(data, "bouncers"))
            {
                var o = U.Obj(v);
                Spawn<LumiBouncer>("Trampolin", level, U.XYZ(o)).Strength = (float)U.Num(o, "strength", 23);
            }
            foreach (var v in U.Arr(data, "updrafts"))
            {
                var o = U.Obj(v); double y0 = U.Num(o, "y0");
                var u = Spawn<LumiUpdraft>("Aufwind", level, U.ToU(U.Num(o, "x"), y0, U.Num(o, "z")));
                u.R = (float)U.Num(o, "r", 2); u.Y0 = (float)y0; u.Y1 = (float)U.Num(o, "y1", y0 + 10); u.Strength = (float)U.Num(o, "strength", 55);
            }
            foreach (var v in U.Arr(data, "geysers"))
            {
                var o = U.Obj(v);
                var gz = Spawn<LumiGeyser>("Geysir", level, U.ToU(U.Num(o, "x"), U.Num(o, "top"), U.Num(o, "z")));
                gz.Phase = (float)U.Num(o, "phase"); gz.Period = (float)U.Num(o, "period", 4);
            }
            foreach (var v in U.Arr(data, "firebars"))
            {
                var o = U.Obj(v);
                Spawn<LumiFirebar>("Feuerstange", level, U.Vec(U.Get(o, "pos"))).Setup((float)U.Num(o, "len", 4), (float)U.Num(o, "speed", 1.4), (int)U.Num(o, "balls", 5), new Color(1f, 0.54f, 0.24f));
            }
            foreach (var v in U.Arr(data, "crates"))
            {
                var o = U.Obj(v);
                var c = Spawn<LumiCrate>("Kiste", level, U.Vec(U.Get(o, "pos")));
                c.Sparks = (int)U.Num(o, "sparks", 3);
                c.MoonId = U.Get(o, "moon") as string;
                if (!string.IsNullOrEmpty(c.MoonId) && Save.moons.Contains(MoonKey(c.MoonId))) c.MoonId = null;
                SparksTotal += c.Sparks;
                crates.Add(c);
            }
            foreach (var v in U.Arr(data, "poundSpots"))
            {
                var o = U.Obj(v); string id = U.Str(o, "id");
                if (Save.moons.Contains(MoonKey(id))) continue;
                var p = Spawn<LumiPoundSpot>("Stampf-Punkt", level, U.XYZ(o));
                p.Id = id; poundSpots.Add(p);
            }

            string style = U.Str(data, "hazardStyle", "meadow");
            foreach (var v in U.Arr(data, "hazards"))
            {
                var o = U.Obj(v);
                var h = Spawn<LumiHazard>("Senke", level, Vector3.zero);
                h.Setup((float)U.Num(o, "minX"), (float)U.Num(o, "maxX"), (float)U.Num(o, "minZ"), (float)U.Num(o, "maxZ"), (float)U.Num(o, "level"), style);
                hazards.Add(h);
            }
            killY = U.Get(data, "killY") == null ? -60f : (float)U.Num(data, "killY");
            var bd = U.Obj(data, "bound");
            boundR = bd != null ? (float)U.Num(bd, "r") : 0f;
            boundC = bd != null ? new Vector2(-(float)U.Num(bd, "cx"), (float)U.Num(bd, "cz")) : Vector2.zero;

            BuildExtras(); // nach den Gegnern: Nester verweisen auf sie
            var bo = U.Obj(data, "boss");
            if (bo != null && !Save.bosses.Contains($"W{World}"))
            {
                boss = LumiBossBase.Create(level, bo, key, World);
            }
        }

        void PlacePlayer(string from)
        {
            var sp = U.Obj(data, "spawn");
            respawn = U.XYZ(sp); respawnYaw = U.YawToU(U.Num(sp, "yaw"));
            if (!string.IsNullOrEmpty(from) && Index < 0)
            {
                // zurück aus einem Sublevel: an der Röhre/dem Tor auftauchen
                string[] parts = from.Split(':');
                foreach (var p in portals)
                {
                    if (p.TargetType != parts[0] || (parts[0] == "challenge" && parts.Length > 1 && p.TargetIndex.ToString() != parts[1])) continue;
                    respawn = p.Pipe ? p.transform.position + Vector3.up * (p.Top + 0.3f) : p.transform.position + p.transform.forward * 3f;
                    if (p.Pipe)
                    {
                        // aus der Röhre herausspringen, Richtung Startpunkt (≈ Inselmitte)
                        Vector3 dir = U.XYZ(sp) - p.transform.position; dir.y = 0;
                        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                        pipeLaunch = dir * 3.2f + Vector3.up * 13f;
                        respawnYaw = Quaternion.LookRotation(dir).eulerAngles.y;
                    }
                    break;
                }
            }
            Player.GravityMul = (float)U.Num(data, "gravity", 1);
            Player.Health = Player.MaxHealth;
            Player.ResetAt(respawn, respawnYaw);
            if (pipeLaunch.HasValue)
            {
                Player.Launch(pipeLaunch.Value);
                pipeLaunch = null;
            }
            pipeExit = false;
        }
        Vector3? pipeLaunch;

        // ---------- Laufzeit ----------
        void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH) { lastW = Screen.width; lastH = Screen.height; LumiGraphics.Apply(cam); }
            if (toastT > 0f) toastT -= Time.unscaledDeltaTime;
            if (fadeOut && !Busy) { LumiHud.FadeA -= Time.unscaledDeltaTime * 3f; if (LumiHud.FadeA <= 0f) { LumiHud.FadeA = 0f; fadeOut = false; } }
            if (bannerT > 0f) bannerT -= Time.unscaledDeltaTime;

            // Esc/Start öffnet das Menü (LumiMenu)
            var st = LumiSettings.Current;
            if (LumiInput.GraphicsDown) { st.upscaler = (st.upscaler + 1) % (int)Upscaler.Count; LumiSettings.Store(); LumiSettings.Apply(cam, false); Toast(LumiGraphics.Describe(), 4f); }
            if (LumiInput.RayTracingDown) { st.rayTracing = !st.rayTracing; LumiSettings.Store(); LumiSettings.Apply(cam, false); Toast(LumiGraphics.Describe(), 4f); }
            if (LumiInput.InfoDown) Toast(LumiGraphics.Describe() + $"   ·   {1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0} FPS", 4f);
            if (LumiInput.QuitDown) Quit();
            if (LumiInput.InteractDown && !Paused && !LumiDialog.Open && Time.frameCount != LumiDialog.ClosedFrame) Interact();
            if (Paused || Busy) return;

            LevelTime += Time.deltaTime;
            if (Quests != null && !LumiDialog.Open) Quests.Update(Time.deltaTime, Player);
            UpdateExtras(Time.deltaTime);
            UpdateCourses(Time.deltaTime);
            if (lostObj)
            {
                if (lostState == "carried") { lostObj.transform.position = Player.Feet + Vector3.up * 1.9f; lostObj.transform.rotation = Player.transform.rotation; }
                else if (lostState == "lying")
                {
                    lostObj.transform.position = lostHome + Vector3.up * Mathf.Sin(LevelTime * 2f) * 0.1f;
                    if ((lostObj.transform.position - (Player.Feet + Vector3.up * 0.6f)).sqrMagnitude < 1.6f) { lostState = "carried"; Sfx("heart"); Toast(LumiText.T("ui.carry"), 2.5f); }
                }
            }
            var f = Player.Feet;
            if (f.y < killY) { Fell(); return; }
            foreach (var h in hazards) if (h.Kills(f)) { Fell(); return; }
            if (boundR > 0f)
            {
                var d = new Vector2(f.x, f.z) - boundC;
                if (d.magnitude > boundR)
                {
                    var inside = boundC + d.normalized * boundR;
                    var cc = Player.GetComponent<CharacterController>();
                    cc.Move(new Vector3(inside.x - f.x, 0, inside.y - f.z));
                }
            }
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            Cursor.lockState = p ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = p;
        }

        public void Collect(LumiPickup pk)
        {
            switch (pk.Type)
            {
                case PickupType.Spark:
                    SparksHere++; Save.sparks++; Sfx("spark"); sparkPop = 0.25f;
                    LumiFx.Burst(pk.transform.position, LumiUi.Hex(0xffe066), 6, speed: 3f, size: 0.5f, life: 0.5f);
                    if (sparkMoonId != null && !allSparksDone && SparksTotal > 0 && SparksHere >= SparksTotal)
                    {
                        allSparksDone = true;
                        Toast(LumiText.T("ui.moonstoneAll"), 3f);
                        SpawnMoon(Player.Feet + Vector3.up * 2.6f, sparkMoonId);
                        Sfx("oneup");
                    }
                    if (Save.sparks % 50 == 0) Player.Heal();
                    break;
                case PickupType.Heart: Player.Heal(); Sfx("heart"); LumiFx.Burst(pk.transform.position, LumiUi.Hex(0xff6d8a), 8, speed: 3f, size: 0.6f, sparkle: false, mixWhite: false); break;
                case PickupType.Moon:
                    if (Index < 0 && pk.Id != null && pk.Id.Length == 3 && pk.Id[0] == 'c' && pk.Id[2] == 'g' && char.IsDigit(pk.Id[1])) FinishCourse(pk.Id[1] - '0');
                    int before = MoonsWorld;
                    if (!Save.moons.Contains(MoonKey(pk.Id))) Save.moons.Add(MoonKey(pk.Id));
                    Save.Store();
                    ShipReadyHint(before);
                    Toast($"{LumiText.T("ui.moonstone")}  {MoonsWorld} {LumiText.T("ui.moonstones")}");
                    Sfx("moon");
                    LumiFx.Burst(pk.transform.position, LumiUi.Hex(0x9ab8ff), 28, speed: 7f, size: 0.9f, life: 1f);
                    foreach (var p in portals) if (p.TargetType == "boss" && p.Locked && MoonsWorld >= BossReq) { p.Locked = false; p.Refresh(); Toast(LumiText.T("ui.gateOpen"), 3f); }
                    break;
                case PickupType.Key:
                    if (!Save.keys.Contains(World)) Save.keys.Add(World);
                    Save.Store();
                    Toast(LumiText.T("ui.keyFound"), 3.5f);
                    Sfx("key");
                    LumiFx.Burst(pk.transform.position, LumiUi.Hex(0xffe066), 24, speed: 7f, size: 0.8f);
                    break;
                case PickupType.Goal:
                    int before2 = MoonsWorld;
                    if (!Save.moons.Contains(MoonKey("goal"))) Save.moons.Add(MoonKey("goal"));
                    LumiFx.Burst(pk.transform.position, LumiUi.Hex(0x9ff4ff), 30, speed: 9f, size: 0.8f, life: 1f);
                    Save.Store();
                    ShipReadyHint(before2);
                    LevelCleared();
                    break;
            }
        }

        void BackToKingdom() { Travel("kingdom", 0); }

        void ShipReadyHint(int before)
        {
            int now = MoonsWorld;
            if (World < 7 && Save.bosses.Contains($"W{World}") && before < LumiSave.TravelReq[World] && now >= LumiSave.TravelReq[World])
                Toast(LumiText.T("ui.shipReady"), 3.5f);
        }

        public void ReachCheckpoint(LumiCheckpoint c)
        {
            foreach (var o in checkpoints) o.Active = false;
            c.Active = true;
            respawn = c.transform.position; respawnYaw = c.Yaw;
            Sfx("checkpoint");
            LumiFx.Burst(c.transform.position + Vector3.up * 2f, LumiUi.Hex(0xffc070), 12, speed: 3f, size: 0.6f, sparkle: false, mixWhite: false);
        }

        public void OnSpin(LumiPlayer p)
        {
            Vector3 c = p.Center;
            foreach (var e in enemies) if (e && e.Alive && Flat(e.transform.position, c) < 1.7f && Mathf.Abs(e.transform.position.y + 0.5f - c.y) < 1.6f) e.Defeat();
            foreach (var k in crates) if (k && !k.Broken && Vector3.Distance(k.transform.position + Vector3.up * 0.5f, c) < 1.7f) k.Smash();
        }

        public void OnPound(LumiPlayer p, Vector3 feet)
        {
            foreach (var s in poundSpots)
                if (s && !s.Done && Flat(s.transform.position, feet) < 1.8f && Mathf.Abs(s.transform.position.y - feet.y) < 0.6f)
                {
                    s.Done = true; s.gameObject.SetActive(false);
                    SpawnMoon(s.transform.position + Vector3.up * 2.2f, s.Id);
                }
            foreach (var k in crates) if (k && !k.Broken && Vector3.Distance(k.transform.position, feet) < 1.9f) k.Smash();
            foreach (var e in enemies) if (e && e.Alive && Flat(e.transform.position, feet) < 2.3f && Mathf.Abs(e.transform.position.y - feet.y) < 1.2f) e.Defeat();
            Sfx("land");
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- für die Bosse ----------
        public void Banner(string title, string sub) { bannerA = title; bannerB = sub; bannerT = bannerDur = 4f; }
        public int AliveEnemies() { int n = 0; foreach (var e in enemies) if (e && e.Alive) n++; return n; }
        void BuildExtras()
        {
            // lebendige Umgebung: bewegte Szenerie, Gras (ab Qualität „Mittel“), Partikelmenge nach Qualität
            int q = LumiSettings.Current.quality;
            LumiFx.Rate = q <= 0 ? 0.4f : q == 1 ? 0.7f : 1f;
            LumiAnimProp.BuildAll(level, data, U.LevelKey(World, Index));
            LumiGrass.Build(level, data, q <= 0 ? 0 : q == 1 ? 1 : 2);
            // Mondfunken: blaue Kristalle, alle 5 → Mondsplitter „pieces“
            var pm = U.Obj(data, "piecesMoon");
            piecesMoonId = pm != null ? U.Str(pm, "id") : null;
            if (pm != null) piecesMoonPos = U.Vec(U.Get(pm, "pos"));
            if (piecesMoonId == null || !Save.moons.Contains(MoonKey(piecesMoonId)))
                foreach (var v in U.Arr(data, "pieces"))
                {
                    var p = U.Vec(v);
                    var o = U.Model("Models/Shard", level) ?? U.Shape(PrimitiveType.Sphere, level, Vector3.zero, Vector3.one * 0.6f, LumiUi.Hex(0xbfd8ff));
                    o.transform.position = p; o.transform.localScale = Vector3.one * 0.5f;
                    LumiFx.Glow(o, LumiUi.Hex(0x6a9aff), 1.8f);
                    pieces.Add(new Piece { Obj = o, Pos = p, Base = p.y });
                }
            // Ringlauf: erster Ring türkis (Start), dann goldene Ringe in Zeit
            var ro = U.Obj(data, "rings");
            if (ro != null && !Save.moons.Contains(MoonKey(U.Str(ro, "id", "rings"))))
            {
                ringsId = U.Str(ro, "id", "rings"); ringsTime = (float)U.Num(ro, "time", 14);
                var pts = U.Arr(ro, "points");
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p = U.Vec(pts[i]), nx = U.Vec(pts[(i + 1) % pts.Count]);
                    var col = i == 0 ? LumiUi.Hex(0x6fe8d8) : LumiUi.Hex(0xffd23f);
                    var r = LumiFx.Ring(level, p, 1.36f, 1.64f, col);
                    r.transform.rotation = Quaternion.LookRotation(new Vector3(nx.x - p.x, 0, nx.z - p.z).normalized + new Vector3(0, 0.0001f, 0)) * Quaternion.Euler(90, 0, 0);
                    LumiFx.Glow(r, i == 0 ? LumiUi.Hex(0x2fb5a8) : LumiUi.Hex(0xffa000), 2f);
                    r.SetActive(i == 0);
                    rings.Add(new Ring { Obj = r, Pos = p });
                }
            }
            // Nebelnester: dunkler Kegel, die 4 Gegner drumherum gehören dazu
            foreach (var v in U.Arr(data, "nests"))
            {
                var o = U.Obj(v);
                var n = new Nest { Id = U.Str(o, "id", "nest"), Pos = U.Vec(U.Get(o, "pos")) };
                n.Done = Save.moons.Contains(MoonKey(n.Id));
                foreach (var ix in U.Arr(o, "enemies")) { int k = (int)U.D(ix); if (k >= 0 && k < enemies.Count) n.Enemies.Add(enemies[k]); }
                if (n.Done) foreach (var e in n.Enemies) if (e) Destroy(e.gameObject);
                else
                {
                    var c = LumiFx.Cone(level, Vector3.zero, 0.6f, 2.2f, LumiUi.Hex(0x4a2f73));
                    c.transform.position = n.Pos; LumiFx.Glow(c, LumiUi.Hex(0x2a1048), 2f);
                }
                nests.Add(n);
            }
            sparkMoonId = U.Get(data, "sparkMoon") as string;
            if (sparkMoonId != null && Save.moons.Contains(MoonKey(sparkMoonId))) allSparksDone = true;
            foreach (var v in U.Arr(data, "ice"))
            {
                var o = U.Obj(v);
                if (U.Str(o, "t") == "cyl") { var c = U.ToU(U.Num(o, "x"), 0, U.Num(o, "z")); iceAreas.Add(new IceArea { Cyl = true, X = c.x, Z = c.z, R = (float)U.Num(o, "r"), Top = (float)U.Num(o, "top") }); }
                else iceAreas.Add(new IceArea { MinX = -(float)U.Num(o, "maxX"), MaxX = -(float)U.Num(o, "minX"), MinZ = (float)U.Num(o, "minZ"), MaxZ = (float)U.Num(o, "maxZ"), Top = (float)U.Num(o, "top") });
            }
        }

        void UpdateExtras(float dt)
        {
            AmbientFx(dt);
            Vector3 f = Player.Feet, pc = f + Vector3.up * 0.6f; float t = LevelTime;
            // Mondfunken
            int got = 0; foreach (var pc2 in pieces) if (pc2.Taken) got++;
            foreach (var pc2 in pieces)
            {
                if (pc2.Taken) continue;
                pc2.Obj.transform.position = new Vector3(pc2.Pos.x, pc2.Base + Mathf.Sin(t * 3 + pc2.Base) * 0.15f, pc2.Pos.z);
                pc2.Obj.transform.rotation = Quaternion.Euler(0, t * 2 * Mathf.Rad2Deg, 0);
                if ((pc2.Obj.transform.position - pc).sqrMagnitude > 1.4f) continue;
                pc2.Taken = true; pc2.Obj.SetActive(false); got++;
                Sfx("heart");
                Toast(LumiText.T("ui.piece", "n", got, "m", pieces.Count), 2f);
                if (got == pieces.Count && piecesMoonId != null) SpawnMoon(piecesMoonPos, piecesMoonId);
            }
            // Ringlauf (world.js updateRings)
            if (rings.Count > 1)
            {
                if (!ringsRunning)
                {
                    if (Vector3.Distance(rings[0].Pos, pc) < 1.7f)
                    {
                        ringsRunning = true; ringsIdx = 1; ringsT = ringsTime;
                        for (int i = 0; i < rings.Count; i++) rings[i].Obj.SetActive(i > 0);
                        Sfx("checkpoint");
                        Toast(LumiText.T("ui.ringsStart", "n", rings.Count - 1, "s", ringsTime), 2.5f);
                    }
                }
                else
                {
                    ringsT -= dt;
                    var cur = rings[ringsIdx];
                    cur.Obj.transform.localScale = Vector3.one * (1 + Mathf.Sin(t * 10) * 0.08f);
                    if (Vector3.Distance(cur.Pos, pc) < 1.7f)
                    {
                        cur.Obj.SetActive(false); Sfx("spark"); ringsIdx++;
                        if (ringsIdx >= rings.Count) { ringsRunning = false; SpawnMoon(cur.Pos, ringsId); rings[0].Obj.SetActive(true); return; }
                    }
                    if (ringsT <= 0f)
                    {
                        ringsRunning = false; Sfx("hurt");
                        Toast(LumiText.T("ui.ringsFail"), 2.5f);
                        for (int i = 0; i < rings.Count; i++) { rings[i].Obj.SetActive(i == 0); rings[i].Obj.transform.localScale = Vector3.one; }
                    }
                }
            }
            // Nebelnester
            foreach (var n in nests)
            {
                if (n.Done || n.Enemies.Count == 0) continue;
                bool all = true; foreach (var e in n.Enemies) if (e && e.Alive) { all = false; break; }
                if (all) { n.Done = true; SpawnMoon(n.Pos + Vector3.up * 2f, n.Id); }
            }
            // Eis
            bool ice = false;
            if (Player.Grounded)
                foreach (var a in iceAreas)
                {
                    if (Mathf.Abs(f.y - a.Top) > 0.4f) continue;
                    if (a.Cyl ? new Vector2(f.x - a.X, f.z - a.Z).magnitude < a.R : (f.x >= a.MinX && f.x <= a.MaxX && f.z >= a.MinZ && f.z <= a.MaxZ)) { ice = true; break; }
                }
            Player.OnIce = ice;
        }

        public void AddSparks(int n) { Save.sparks += n; Sfx("oneup"); }

        // Gespräch: Quest-Glimmling, Händlerin Kupferlicht (Laden), Glimmling Pip (Fundbüro) – wie main.js interact()
        void Talk(LumiNpc n)
        {
            Sfx("talk");
            Vector3 front = n.transform.position + (Player.Feet - n.transform.position) * 0.5f + Vector3.up * 2.2f;
            if (n.Kind == "quest" && Quests != null)
            {
                string text = Quests.Talk(n.Quest);
                Say(LumiQuests.QuestName(World, n.Quest), text, "q", n.transform.position);
                return;
            }
            string who = LumiText.T("npc." + n.Kind + "Name");
            if (n.Kind == "shop")
            {
                Vector3 at = n.transform.position;
                if (Save.moons.Contains(MoonKey("shop"))) Say(who, LumiText.T("npc.shopDone"), "e", at);
                else if (Save.sparks < ShopPrice) Say(who, LumiText.T("npc.shopPoor", "n", ShopPrice), "e", at);
                else Say(who, LumiText.T("npc.shopSold", "n", ShopPrice), "e", at, () => { Save.sparks -= ShopPrice; SpawnMoon(front, "shop"); Save.Store(); });
            }
            else if (n.Kind == "lost")
            {
                Vector3 at = n.transform.position;
                if (Save.moons.Contains(MoonKey("lost"))) Say(who, LumiText.T("npc.lostDone"), "l", at);
                else if (lostState == "carried")
                    Say(who, LumiText.T("npc.lostThanks"), "l", at, () => { lostState = "home"; lostObj.transform.position = n.transform.position + new Vector3(0.6f, 0.3f, 0); SpawnMoon(front, "lost"); });
                else Say(who, LumiText.T("npc.lostAsk"), "l", at);
            }
        }

        /// Flügel-Gelenke je Gegnertyp aus dem Export (data.enemyRig), Web-Koordinaten → Unity (X gespiegelt)
        public List<Vector3> EnemyWings(string type)
        {
            var l = new List<Vector3>();
            var rig = U.Obj(data, "enemyRig");
            var r = rig != null ? U.Obj(rig, type) : null;
            if (r != null) foreach (var v in U.Arr(r, "wings")) l.Add(U.Vec(v));
            return l;
        }

        // Umgebungspartikel je Welt (world.js AMB) + Schnee/Blasen
        float ambAcc;
        void AmbientFx(float dt)
        {
            if (!Player || Paused || LumiFx.Rate <= 0f) return;
            string id = U.Str(data, "worldId", "");
            var th = U.Obj(data, "theme");
            Color c = Color.white; bool sparkle = true, add = true; float size = 0.3f, speed = 0.3f;
            bool have = true;
            switch (id)
            {
                case "meadow": c = LumiUi.Hex(0xfff6a0); sparkle = false; size = 0.25f; speed = 0.4f; break;
                case "crystal": c = LumiUi.Hex(0x9ff4ff); size = 0.35f; break;
                case "lava": c = LumiUi.Hex(0xffa040); size = 0.3f; speed = 1.2f; break;
                case "desert": c = LumiUi.Hex(0xffe0a0); sparkle = false; add = false; size = 0.6f; speed = 0.6f; break;
                case "fog": c = LumiUi.Hex(0xb8a0ff); sparkle = false; add = false; size = 1.6f; speed = 0.25f; break;
                case "sky": c = Color.white; size = 0.25f; break;
                default: have = false; break;
            }
            Vector3 p = Player.Feet;
            if (have && UnityEngine.Random.value < dt * 14f * LumiFx.Rate)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2, rr = 4 + UnityEngine.Random.value * 22;
                float x = p.x + Mathf.Cos(a) * rr, z = p.z + Mathf.Sin(a) * rr, y = p.y;
                if (Physics.Raycast(new Vector3(x, p.y + 30f, z), Vector3.down, out var hit, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)) y = hit.point.y;
                y += 0.5f + UnityEngine.Random.value * 3f;
                LumiFx.Burst(new Vector3(x, y, z), c, 1, speed: speed, up: 0.3f, size: size, add: add, sparkle: sparkle, mixWhite: false,
                    gravity: id == "lava" ? 0.8f : 0.05f, life: 3.5f, drag: 0.3f);
            }
            bool snow = th != null && U.Bool(th, "snow"), bubbles = th != null && U.Bool(th, "bubbles");
            if ((snow || bubbles) && UnityEngine.Random.value < dt * 25f * LumiFx.Rate)
            {
                var pos = new Vector3(p.x + (UnityEngine.Random.value - 0.5f) * 30, p.y + (snow ? 12 : -6), p.z + (UnityEngine.Random.value - 0.5f) * 30);
                if (snow) LumiFx.Burst(pos, Color.white, 1, speed: 0.3f, size: 0.25f, add: false, gravity: -1.2f, life: 6f, drag: 0f);
                else LumiFx.Burst(pos, LumiUi.Hex(0xbff8ff), 1, speed: 0.3f, size: 0.3f, add: false, gravity: 1.5f, life: 6f, drag: 0f);
            }
        }

        public LumiEnemy SpawnEnemy(string type, Vector3 at, float range)
        {
            string model = null;
            foreach (var cand in new[] { $"Levels/{U.LevelKey(World, Index)}_Enemy_{type}", $"Levels/W{World}_Reich_Enemy_{type}", $"Levels/W0_Reich_Enemy_{type}", $"Levels/W1_Reich_Enemy_{type}", $"Levels/W2_Reich_Enemy_{type}" })
                if (Resources.Load<GameObject>(cand) != null) { model = cand; break; }
            var e = Spawn<LumiEnemy>(type, level, at);
            e.Setup(type, model, range, true, 2.2f, true);
            enemies.Add(e);
            return e;
        }

        void Interact()
        {
            if (Paused) { if (Index >= 0) { SetPaused(false); Travel("kingdom", 0); } return; }
            if (Busy) return;
            Vector3 f = Player.Feet;
            foreach (var p in portals)
            {
                if (Flat(p.transform.position, f) > p.Radius || Mathf.Abs(p.transform.position.y - f.y) > 4f) continue;
                if (p.Locked)
                {
                    Toast(p.TargetType == "boss" ? LumiText.T("u.needMoons", "n", BossReq, "m", MoonsWorld) : LumiText.T("ui.needKey"), 3f);
                    Sfx("hurt");
                    return;
                }
                if (p.Pipe) StartCoroutine(PipeIn(p)); else Travel(p.TargetType, p.TargetIndex);
                return;
            }
            foreach (var n in npcs) if (n && Vector3.Distance(n.transform.position, f) < 3f) { Talk(n); return; }
            if (NearShip(f)) { LumiMenu.Instance.ShowTravel(); Sfx("talk"); }
        }

        // Röhre (main.js state 'pipe'): auf den Rand hüpfen, hineinsinken und schrumpfen, ausblenden, dann das Level laden
        System.Collections.IEnumerator PipeIn(LumiPortal p)
        {
            Busy = true;
            Sfx("jump");
            Vector3 from = Player.transform.position, top = p.transform.position + Vector3.up * p.Top;
            var vis = Player.VisualRoot;
            float t = 0f; bool sank = false;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                if (t < 0.45f)
                {
                    float k = t / 0.45f;
                    Player.transform.position = Vector3.Lerp(from, top, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.6f;
                    Vector3 d = top - from; d.y = 0; if (d.sqrMagnitude > 0.01f) Player.transform.rotation = Quaternion.LookRotation(d);
                }
                else
                {
                    if (!sank) { sank = true; Sfx("pound"); LumiFx.Burst(top + Vector3.up * 0.3f, LumiUi.Hex(0x9ff4ff), 18, speed: 4f, size: 0.6f); }
                    float k = Mathf.Min(1f, (t - 0.45f) / 0.6f);
                    Player.transform.position = top - Vector3.up * k * 1.7f;
                    if (vis) vis.localScale = Vector3.one * (1f - k * 0.45f);
                    Player.transform.Rotate(0, Time.deltaTime * 8f * Mathf.Rad2Deg, 0);
                    if (t > 0.85f) LumiHud.FadeA = Mathf.Clamp01((t - 0.85f) / 0.3f);
                }
                yield return null;
            }
            if (vis) vis.localScale = Vector3.one;
            Busy = false;
            pipeExit = true;
            Travel(p.TargetType, p.TargetIndex);
            LumiHud.FadeA = 1f; fadeOut = true;
        }
        bool pipeExit, fadeOut;

        public void Travel(string type, int idx)
        {
            CancelInvoke();
            int target = type == "challenge" ? idx : type == "boss" ? 5 : type == "bonus" ? 6 : -1;
            string from = null;
            if (target < 0 && Index >= 0) from = Index == 5 ? "boss" : Index == 6 ? "bonus" : $"challenge:{Index}";
            Save.Store();
            Load(World, target, from);
        }

        public void SpawnMoon(Vector3 at, string id)
        {
            if (Save.moons.Contains(MoonKey(id))) return;
            Spawn<LumiPickup>("Mondstein", level, at).Setup(PickupType.Moon, id);
        }

        public void SpawnSparks(Vector3 at, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / Mathf.Max(1, n);
                Spawn<LumiPickup>("Funke", level, at + new Vector3(Mathf.Cos(a) * 0.9f, 0.6f, Mathf.Sin(a) * 0.9f)).Setup(PickupType.Spark, null);
            }
        }

        public void BossDefeated(LumiBossBase b)
        {
            if (!Save.bosses.Contains($"W{World}")) Save.bosses.Add($"W{World}");
            Save.Store();
            Sfx("shard");
            Toast(LumiText.T("ui.fogClears"), 3f);
            LumiAudio.Music("ending");
            Spawn<LumiPickup>("Ziel", level, b.Center + Vector3.up * 1.5f).Setup(PickupType.Goal, "goal");
        }

        void OnRespawn()
        {
            Quests?.OnRespawn();
            if (lostObj && lostState == "carried") { lostState = "lying"; lostObj.transform.position = lostHome; }
        }

        void Fell()
        {
            OnRespawn();
            Player.Health--;
            Sfx("fall");
            if (Player.Health <= 0) { PlayerDied(); return; }
            Player.ResetAt(respawn, respawnYaw);
        }

        // kein Game Over (main.js playerDied): Lumi verliert bis zu 10 Funken und leuchtet am letzten Checkpoint wieder auf
        public void PlayerDied()
        {
            if (dying) return;
            StartCoroutine(DieRoutine());
        }
        bool dying;
        System.Collections.IEnumerator DieRoutine()
        {
            dying = true; Busy = true;
            Sfx("die");
            LumiFx.Burst(Player.Feet + Vector3.up * 0.6f, LumiUi.Hex(0xffc070), 20, speed: 5f, size: 0.7f, sparkle: false);
            int lost = Mathf.Min(10, Save.sparks);
            Save.sparks -= lost; Save.Store();
            Toast(lost > 0 ? LumiText.T("ui.lostSparks", "n", lost) : LumiText.T("u.rest"), 2f);
            course = -1;
            float t = 0f; var tr = Player.transform;
            while (t < 1.4f)
            {
                t += Time.deltaTime;
                tr.localScale = Vector3.one * Mathf.Max(0.01f, 1f - t / 0.5f);
                if (t > 0.9f) LumiHud.FadeA = Mathf.Clamp01((t - 0.9f) / 0.3f);
                yield return null;
            }
            tr.localScale = Vector3.one;
            OnRespawn();
            Player.Health = Player.MaxHealth;
            Player.ResetAt(respawn, respawnYaw);
            if (LumiCamera.Main) LumiCamera.Main.SnapBehind(respawnYaw);
            Busy = false; dying = false; fadeOut = true;
        }

        // ---------- Zeitrennen in der offenen Welt (main.js startCourse/finishCourse) ----------
        int course = -1; float courseT, coursePar;
        public float? CourseTime => course >= 0 ? courseT : (float?)null;
        void UpdateCourses(float dt)
        {
            if (Index >= 0 || !Player) return;
            if (course >= 0) courseT += dt;
            Vector3 f = Player.Feet;
            foreach (var cv in U.Arr(data, "courses"))
            {
                var c = U.Obj(cv); var gv = U.Get(c, "gate");
                if (gv == null) continue;
                int k = (int)U.Num(c, "k");
                if (course == k && courseT < 3f) continue;
                Vector3 g = U.Vec(gv);
                if (Mathf.Abs(f.y - g.y) < 2.5f && Flat(f, g) < 2.2f)
                {
                    course = k; courseT = 0f; coursePar = (float)U.Num(c, "par", 60);
                    Sfx("checkpoint");
                    Banner(LumiText.LevelName(World, k), $"{LumiText.T("ui.challenge")} · {LumiText.T("ui.par")}: {Fmt(coursePar)}");
                    bannerT = bannerDur = 2.2f;
                }
            }
        }
        static string Fmt(float s) => $"{Mathf.FloorToInt(s / 60)}:{Mathf.FloorToInt(s % 60):00}";
        void FinishCourse(int k)
        {
            var r = Save.Rec(World, k);
            bool timed = course == k;
            if (!timed && r.done) return;
            r.done = true;
            if (timed)
            {
                r.time = r.time > 0 ? Mathf.Min(r.time, courseT) : courseT;
                if (courseT <= coursePar) { r.medal = true; Toast($"{LumiText.T("ui.medal")}", 3f); }
                Banner(LumiText.T("ui.cleared", "name", LumiText.LevelName(World, k)), $"{Fmt(courseT)}");
                bannerT = bannerDur = 2.4f;
            }
            course = -1;
            Sfx("clear");
            Save.Store();
        }

        /// Bestzeit/Medaille für die Beschriftung von Röhren und Zeitrennen
        public string RecordText(int w, int i)
        {
            var r = Save.recs.Find(x => x.key == $"W{w}_{i}");
            if (r == null || r.time <= 0f) return null;
            return $"{Fmt(r.time)}" + (r.medal ? " ★" : "");
        }

        public void Toast(string text, float seconds = 2.5f) { toast = text; toastT = seconds; Debug.Log("[Lumi] " + text); }

        // Töne: siehe LumiAudio (Effekte/Musik aus dem Web-Spiel)
        public static void Sfx(string name) => LumiAudio.Play(name);

        void Quit()
        {
            Save.Store();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Anzeige ----------
        GUIStyle big, mid, small;

        void Label(string s, float x, float y, GUIStyle st, Color c, bool center = false)
        {
            var size = st.CalcSize(new GUIContent(s));
            var r = new Rect(center ? x - size.x / 2f : x, y, size.x, size.y);
            var old = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.55f * c.a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            st.normal.textColor = old;
        }

        void OnGUI()
        {
            if (LumiMenu.InTitle || LumiDirector.Active) return; // Titelbildschirm / Zwischensequenz: keine Spielanzeige
            float k = Screen.height / 1080f;
            // ohne Umbruch: sonst bricht CalcSize-Text um und die zweite Zeile wird abgeschnitten ("Herzen 3 /")
            if (big == null) { big = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false }; mid = new GUIStyle(GUI.skin.label) { wordWrap = false }; small = new GUIStyle(GUI.skin.label) { wordWrap = false }; }
            big.fontSize = Mathf.RoundToInt(40 * k); mid.fontSize = Mathf.RoundToInt(28 * k); small.fontSize = Mathf.RoundToInt(22 * k);

            // Schilder über Röhren und Figuren
            if (cam && !Paused)
                foreach (var (text, pos, col) in Signs())
                {
                    Vector3 sp = cam.WorldToScreenPoint(pos);
                    if (sp.z <= 0f || sp.z > 60f) continue;
                    int fs = Mathf.RoundToInt((sp.z < 25f ? 28 : 22) * k);
                    var sz = LumiUi.Measure(text, fs);
                    LumiUi.Outlined(new Rect(sp.x - sz.x / 2f, Screen.height - sp.y, sz.x + 10, sz.y), text, fs, col, LumiUi.Brown, TextAnchor.MiddleLeft, 2f * k);
                }

            // Spielanzeige im Stil der HTML-Version (LumiHud)
            var bossName = boss != null && boss.Active;
            LumiHud.Hearts(Player.Health, Player.MaxHealth, k);
            float y = 18 * k;
            y = LumiHud.Pill(y, LumiIcons.Star(), Save.sparks.ToString(), SparksTotal > 0 ? $"{SparksHere}/{SparksTotal}" : null, k, sparkPop);
            y = LumiHud.Pill(y, LumiIcons.Moon(true), MoonsWorld.ToString(), Index < 0 ? LumiText.T("u.bossGateAt", "n", BossReq) : null, k, 0f);
            y = LumiHud.Shards(y, Save.BossCount, k);
            if (Index >= 0 && !Busy) y = LumiHud.Pill(y, null, Fmt(LevelTime), Par > 0 && !BossLevel ? Fmt(Par) : null, k, 0f, 0.75f);
            else if (course >= 0) y = LumiHud.Pill(y, null, Fmt(courseT), Fmt(coursePar), k, 0f, 0.75f);
            if (sparkPop > 0f) sparkPop -= Time.unscaledDeltaTime;
            if (Quests != null && Quests.Active != null && !LumiMenu.Open)
            {
                var (qt, qg) = Quests.Tracker(Quests.Active);
                LumiHud.Quest(qt, qg, k, y + 6 * k);
                var left = Quests.RaceLeft; if (left.HasValue) LumiHud.Race(left.Value, k);
            }
            if (RingsLeft.HasValue && !LumiMenu.Open) LumiHud.Race(RingsLeft.Value, k);
            if (!LumiMenu.Open && !LumiDialog.Open) { var pr = PromptText(); if (pr != null) LumiHud.Prompt("E", pr, k); }
            if (bannerT > 0f)
                LumiHud.Banner(bannerA ?? Title, bannerB ?? (Index < 0 ? LumiText.T("ui.kingdom", "n", World + 1) : Index == 5 ? LumiText.T("ui.boss") : Index == 6 ? LumiText.T("ui.bonusLevel") : LumiText.T("ui.challenge")), bannerT, bannerDur, k);
            if (toastT > 0f && toast.Length > 0) LumiHud.Toast(toast, toastT, k);
        }

        float sparkPop, bannerDur = 5f;

        // Hinweis „[E] Betreten / Sprechen / Reisekarte“ beim nächsten Interaktionsziel (main.js promptText)
        string PromptText()
        {
            if (Busy || !Player) return null;
            Vector3 f = Player.Feet;
            foreach (var p in portals) if (p && Flat(p.transform.position, f) <= p.Radius && Mathf.Abs(p.transform.position.y - f.y) <= 4f) return p.Locked ? LumiText.T("ui.locked") : LumiText.T("ui.enter");
            foreach (var n in npcs) if (n && Vector3.Distance(n.transform.position, f) < 3f) return LumiText.T("ui.talk");
            if (NearShip(f)) return LumiText.T("ui.travel");
            return null;
        }

        IEnumerable<(string, Vector3, Color)> Signs()
        {
            foreach (var p in portals) if (p) yield return (p.Label2 != null ? p.Label + "\n" + p.Label2 : p.Label, p.LabelPos, p.Locked ? Color.gray : p.TargetType == "bonus" ? new Color(1f, 0.82f, 0.25f) : new Color(0.44f, 0.91f, 0.85f));
            foreach (var n in npcs) if (n) yield return (n.Label, n.LabelPos, new Color(1f, 0.9f, 0.47f));
            if (hasShip) yield return ("Leuchtfeder – " + LumiText.T("ui.travel") + " (E)", shipPos + Vector3.up * 2.5f, new Color(1f, 0.85f, 0.5f));
        }
    }
}
