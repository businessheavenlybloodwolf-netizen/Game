// Auto-Update der Unity-Fassung über GitHub-Releases (Tag „unity-v<version>“ im Repo Game).
// Beim Start (Einstellung „Nach Updates suchen“) wird die neueste Version abgefragt. Ist sie neuer als
// Application.version, erscheint im Titelmenü „Update installieren“. Dann werden alle Installer-Teile
// (LUMI-und-das-Morgenlicht-Setup-<v>.exe + …-N.bin) in einen Temp-Ordner geladen, Größe und SHA-256 geprüft,
// der Installer still gestartet (er schließt das Spiel, aktualisiert den Ordner und startet LUMI neu).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Lumi
{
    public class LumiUpdater : MonoBehaviour
    {
        public const string Api = "https://api.github.com/repos/businessheavenlybloodwolf-netizen/Game/releases?per_page=30";
        public const string TagPrefix = "unity-v";

        public static LumiUpdater Instance;
        public static string NewVersion;            // != null → Update verfügbar
        public static string Notes = "";
        public static bool Busy;                    // Download läuft
        public static float Progress;               // 0..1
        public static string Status = "";

        class Asset { public string Name, Url, Sha; public long Size; }
        static readonly List<Asset> assets = new List<Asset>();

        public static void Create()
        {
            if (Instance) return;
            var g = new GameObject("Updater"); DontDestroyOnLoad(g);
            Instance = g.AddComponent<LumiUpdater>();
        }

        void Start()
        {
            if (LumiGame.DiagMode || Application.isEditor || !LumiSettings.Current.autoUpdate) return;
            StartCoroutine(Check());
        }

        /// Versionen vergleichen: „1.2.10“ > „1.2.9“
        public static int Compare(string a, string b)
        {
            var x = (a ?? "0").Split('.', '-'); var y = (b ?? "0").Split('.', '-');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length && int.TryParse(x[i], out var px) ? px : 0, q = i < y.Length && int.TryParse(y[i], out var qy) ? qy : 0;
                if (p != q) return p.CompareTo(q);
            }
            return 0;
        }

        IEnumerator Check()
        {
            using (var req = UnityWebRequest.Get(Api))
            {
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("User-Agent", "LUMI-Updater");
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Debug.Log("[Lumi] Update-Prüfung: " + req.error); yield break; }
                if (!(MiniJson.Parse(req.downloadHandler.text) is List<object> list)) yield break;
                string best = null; Dictionary<string, object> bestRel = null;
                foreach (var o in list)
                {
                    var r = o as Dictionary<string, object>;
                    if (r == null || U.Bool(r, "draft") || U.Bool(r, "prerelease")) continue;
                    string tag = U.Str(r, "tag_name");
                    if (!tag.StartsWith(TagPrefix)) continue;
                    string v = tag.Substring(TagPrefix.Length);
                    if (best == null || Compare(v, best) > 0) { best = v; bestRel = r; }
                }
                if (best == null || Compare(best, Application.version) <= 0) { Debug.Log($"[Lumi] Kein Update (installiert {Application.version}, neueste {best ?? "-"})"); yield break; }
                assets.Clear();
                foreach (var ao in U.Arr(bestRel, "assets"))
                {
                    var a = ao as Dictionary<string, object>;
                    string n = U.Str(a, "name");
                    if (!n.StartsWith("LUMI-und-das-Morgenlicht-Setup-") && !n.StartsWith("LUMI-Setup-")) continue;
                    string dg = U.Str(a, "digest");
                    assets.Add(new Asset { Name = n, Url = U.Str(a, "browser_download_url"), Size = (long)U.Num(a, "size"), Sha = dg.StartsWith("sha256:") ? dg.Substring(7) : null });
                }
                if (!assets.Exists(x => x.Name.EndsWith(".exe"))) { Debug.Log("[Lumi] Update " + best + " ohne Installer – übersprungen"); yield break; }
                NewVersion = best;
                Notes = (U.Str(bestRel, "body") ?? "").Split('\n')[0].Trim();
                Debug.Log($"[Lumi] Update verfügbar: {Application.version} → {best} ({assets.Count} Dateien)");
                if (LumiGame.Instance) LumiGame.Instance.Toast(LumiText.T("u.updateAvail", "v", best), 5f);
            }
        }

        public void Install() { if (!Busy && NewVersion != null) StartCoroutine(DownloadAndRun()); }

        IEnumerator DownloadAndRun()
        {
            Busy = true; Progress = 0f;
            string dir = Path.Combine(Path.GetTempPath(), "LUMI-Update", NewVersion);
            try { Directory.CreateDirectory(dir); } catch (Exception e) { Fail(e.Message); yield break; }
            long total = 0, done = 0; foreach (var a in assets) total += a.Size;
            foreach (var a in assets)
            {
                string path = Path.Combine(dir, a.Name);
                if (File.Exists(path) && new FileInfo(path).Length == a.Size && (a.Sha == null || Sha256(path) == a.Sha)) { done += a.Size; continue; } // schon geladen
                using (var req = new UnityWebRequest(a.Url, UnityWebRequest.kHttpVerbGET))
                {
                    req.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                    req.SetRequestHeader("User-Agent", "LUMI-Updater");
                    var op = req.SendWebRequest();
                    while (!op.isDone)
                    {
                        Progress = total > 0 ? (done + (long)req.downloadedBytes) / (float)total : 0f;
                        Status = $"{a.Name}  ·  {(done + (long)req.downloadedBytes) / 1048576f:0} / {total / 1048576f:0} MB";
                        yield return null;
                    }
                    if (req.result != UnityWebRequest.Result.Success) { Fail(req.error); yield break; }
                }
                Status = LumiText.T("u.updateVerify");
                yield return null;
                if (new FileInfo(path).Length != a.Size || (a.Sha != null && Sha256(path) != a.Sha)) { try { File.Delete(path); } catch (Exception) { } Fail(a.Name + ": Prüfsumme falsch"); yield break; }
                done += a.Size;
            }
            Progress = 1f; Status = LumiText.T("u.updateStart");
            LumiGame.Instance?.Save?.Store();
            yield return new WaitForSecondsRealtime(0.5f);
            var exe = assets.Find(x => x.Name.EndsWith(".exe"));
            try
            {
                // still installieren; der Installer schließt LUMI, ersetzt die Dateien und startet das Spiel danach wieder
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Path.Combine(dir, exe.Name),
                    Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
                    WorkingDirectory = dir, UseShellExecute = true,
                });
            }
            catch (Exception e) { Fail(e.Message); yield break; }
            Application.Quit();
        }

        static void Fail(string why)
        {
            Busy = false; Status = "";
            Debug.LogWarning("[Lumi] Update fehlgeschlagen: " + why);
            LumiGame.Instance?.Toast(LumiText.T("u.updateFail") + "  " + why, 5f);
        }

        static string Sha256(string path)
        {
            using (var s = File.OpenRead(path)) using (var h = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        void OnGUI()
        {
            if (!Busy) return;
            GUI.depth = -30;
            float k = Screen.height / 1080f;
            var o = GUI.color; GUI.color = new Color(0, 0, 0, 0.7f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = o;
            float w = 900 * k, h = 230 * k;
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            LumiUi.Panel(r, LumiUi.Cream, LumiUi.Brown, 26 * k, 4 * k, 8 * k, new Color(0.23f, 0.12f, 0.08f, 0.6f));
            LumiUi.Outlined(new Rect(r.x, r.y + 20 * k, w, 60 * k), LumiText.T("u.updating", "v", NewVersion), Mathf.RoundToInt(40 * k), LumiUi.Hex(0xffe066), LumiUi.Brown, TextAnchor.MiddleCenter, 3f * k);
            var bar = new Rect(r.x + 50 * k, r.y + 105 * k, w - 100 * k, 36 * k);
            LumiUi.Panel(bar, LumiUi.Hex(0xf3dfb8), LumiUi.Brown, 18 * k, 3 * k);
            if (Progress > 0.01f) LumiUi.Panel(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(Progress), bar.height), LumiUi.Gold, LumiUi.Brown, 18 * k, 3 * k);
            LumiUi.Text(new Rect(r.x, r.y + 155 * k, w, 50 * k), $"{Progress * 100f:0} %  ·  {Status}", Mathf.RoundToInt(24 * k), LumiUi.Ink, TextAnchor.MiddleCenter);
        }
    }
}
