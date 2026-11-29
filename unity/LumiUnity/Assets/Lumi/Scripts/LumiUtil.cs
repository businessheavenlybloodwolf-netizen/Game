// Gemeinsame Hilfen: Umrechnung Web-Spiel → Unity, JSON-Lesen, einfache Formen.
// Web-Spiel: Meter, Y oben, rechtshändig. Unity: Meter, Y oben, linkshändig.
// glTFast spiegelt beim Import die X-Achse – genau dieselbe Umrechnung steht hier an EINER Stelle.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Lumi
{
    public static class U
    {
        public static Vector3 ToU(double x, double y, double z) => new Vector3(-(float)x, (float)y, (float)z);

        // facing f zeigt im Spiel nach (sin f, cos f) in X/Z → gespiegelt (-sin f, cos f) → Unity-Yaw = -f
        public static float YawToU(double facing) => -(float)facing * Mathf.Rad2Deg;

        // ---------- JSON-Zugriff ----------
        public static double D(object v) => v is double d ? d : v is long l ? l : v is bool b ? (b ? 1 : 0) : 0;
        public static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        public static List<object> List(object v) => v as List<object> ?? Empty;
        static readonly List<object> Empty = new List<object>();

        public static object Get(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        public static double Num(Dictionary<string, object> o, string k, double def = 0) { var v = Get(o, k); return v is double || v is long ? D(v) : def; }
        public static string Str(Dictionary<string, object> o, string k, string def = "") => Get(o, k) as string ?? def;
        public static bool Bool(Dictionary<string, object> o, string k, bool def = false) { var v = Get(o, k); return v is bool b ? b : def; }
        public static Dictionary<string, object> Obj(Dictionary<string, object> o, string k) => Get(o, k) as Dictionary<string, object>;
        public static List<object> Arr(Dictionary<string, object> o, string k) => Get(o, k) as List<object> ?? Empty;

        public static Vector3 Vec(object v)
        {
            var l = v as List<object>;
            return l == null || l.Count < 3 ? Vector3.zero : ToU(D(l[0]), D(l[1]), D(l[2]));
        }
        public static Vector3 XYZ(Dictionary<string, object> o) => ToU(Num(o, "x"), Num(o, "y"), Num(o, "z"));
        public static Color Col(Dictionary<string, object> o, string k, Color def) => ColorUtility.TryParseHtmlString(Str(o, k), out var c) ? c : def;

        // ---------- Formen (Platzhalter, falls kein importiertes Modell da ist) ----------
        static Material litBase;
        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 size, Color color, bool collider = false)
        {
            var g = GameObject.CreatePrimitive(type);
            // CreatePrimitive bringt Unitys Built-in-Material mit – in HDRP-Builds pink. Darum das HDRP-Lit-Material aus Resources.
            if (litBase == null) litBase = Resources.Load<Material>("LumiLit");
            if (litBase != null) g.GetComponent<Renderer>().sharedMaterial = litBase;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            // Unity-Zylinder sind 2 m hoch (Radius 0,5) – size ist immer die echte Größe in Metern
            g.transform.localScale = type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule ? new Vector3(size.x, size.y / 2f, size.z) : size;
            var col = g.GetComponent<Collider>();
            if (!collider) UnityEngine.Object.DestroyImmediate(col); // sofort, damit GetComponent<Collider>() danach nichts Veraltetes liefert
            else if (type == PrimitiveType.Cylinder && col is CapsuleCollider)
            {
                // Zylinder bekommt eine echte Zylinder-Kollision statt der runden Kapsel
                UnityEngine.Object.DestroyImmediate(col); // sofort: Aufrufer holen danach GetComponent<Collider>()
                g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
            }
            Tint(g, color);
            return g;
        }

        public static void Tint(GameObject g, Color c, float emissive = 0f)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var m = r.material; // Instanz
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);        // HDRP/Lit
                if (emissive > 0f && m.HasProperty("_EmissiveColor"))
                {
                    m.SetColor("_EmissiveColor", c * emissive);
                    // HDRP: Leuchten nicht mit der (Sonnenlicht-)Belichtung abdunkeln – leuchtet wie im Web-Spiel
                    if (m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight", 0f);
                }
            }
        }

        // Importiertes Modell (glTF über glTFast) aus Resources laden und einsetzen
        public static GameObject Model(string resourcePath, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;
            var g = UnityEngine.Object.Instantiate(prefab, parent, false);
            g.transform.localPosition = Vector3.zero;
            g.transform.localRotation = Quaternion.identity;
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            return g;
        }

        public static string LevelKey(int world, int index) => index < 0 ? $"W{world}_Reich" : $"W{world}_{index}";
    }

    // Kleiner JSON-Leser (Objekte → Dictionary, Arrays → List, Zahlen → double)
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; var v = Value(s, ref i); return v; }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Text(s, ref i);
                    Ws(s, ref i); i++; // ':'
                    d[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return d; // '}'
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return l; // ']'
                }
            }
            if (c == '"') return Text(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        static string Text(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // '"'
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            i++;
            return sb.ToString();
        }
    }

    [Serializable]
    public class LevelRec { public string key; public bool done, medal, all; public int best; public float time; }

    // Spielstand – 3 Speicherplätze wie im Web-Spiel (JSON-Dateien im Benutzerordner).
    // Platz 1 = lumi-save.json (ältere Spielstände bleiben gültig), Platz 2/3 = lumi-save-2.json / -3.json
    [Serializable]
    /// Speicherstand als Datei (main.js exportSave/importSave): Dokumente\LUMI\LUMI-Platz1-JJJJ-MM-TT.lumi-save
    public static class LumiSaveFile
    {
        public static string Folder
        {
            get
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return System.IO.Path.Combine(string.IsNullOrEmpty(docs) ? Application.persistentDataPath : docs, "LUMI");
            }
        }

        public static string Export(int slot, string folder = null)
        {
            try
            {
                folder = folder ?? Folder;
                System.IO.Directory.CreateDirectory(folder);
                var d = DateTime.Now;
                string name = $"LUMI-Platz{slot}-{d:yyyy-MM-dd}.lumi-save", path = System.IO.Path.Combine(folder, name);
                string text = "{\"game\":\"LUMI\",\"format\":\"unity-1\",\"exported\":\"" + DateTime.UtcNow.ToString("o") + "\",\"save\":" + JsonUtility.ToJson(LumiSave.Load(slot)) + "}";
                System.IO.File.WriteAllText(path, text);
                return path;
            }
            catch (Exception e) { Debug.LogWarning("[Lumi] Export fehlgeschlagen: " + e.Message); return null; }
        }

        public static string Newest()
        {
            try
            {
                if (!System.IO.Directory.Exists(Folder)) return null;
                string best = null; DateTime bt = DateTime.MinValue;
                foreach (var f in System.IO.Directory.GetFiles(Folder, "*.lumi-save"))
                { var t = System.IO.File.GetLastWriteTimeUtc(f); if (t > bt) { bt = t; best = f; } }
                return best;
            }
            catch (Exception) { return null; }
        }

        /// Liest eine Speicherdatei; null, wenn es keine gültige LUMI-Datei (Unity-Format) ist
        public static LumiSave Read(string path)
        {
            try
            {
                string text = System.IO.File.ReadAllText(path);
                if (!(MiniJson.Parse(text) is Dictionary<string, object> o) || U.Str(o, "game") != "LUMI" || !U.Str(o, "format").StartsWith("unity")) return null;
                int i = text.IndexOf("\"save\":", StringComparison.Ordinal), j = text.LastIndexOf('}');
                if (i < 0 || j <= i) return null;
                var sv = JsonUtility.FromJson<LumiSave>(text.Substring(i + 7, j - i - 7));
                return sv != null && sv.moons != null ? sv : null;
            }
            catch (Exception) { return null; }
        }
    }

    public class LumiSave
    {
        public const int Slots = 3;
        public const int BossIndex = 5;
        public static readonly int[] TravelReq = { 10, 12, 14, 16, 18, 20, 22 }; // Mondsplitter für die Weiterreise (main.js)

        public List<string> moons = new List<string>();   // "W0:peak0", "W0:L2:goal"
        public List<int> keys = new List<int>();          // Welten mit gefundenem Schlüssel
        public List<string> bosses = new List<string>();  // "W0"
        public List<int> seen = new List<int>();          // Welten, deren Einführung gezeigt wurde
        public List<string> quests = new List<string>();  // erledigte Quests "<welt>-<i>"
        public List<LevelRec> recs = new List<LevelRec>();   // Rekorde der Herausforderungen
        public LevelRec Rec(int w, int i)
        {
            string k = $"W{w}_{i}";
            var r = recs.Find(x => x.key == k);
            if (r == null) { r = new LevelRec { key = k }; recs.Add(r); }
            return r;
        }
        public int sparks;
        public int lastWorld;
        public int upscaler;                              // alt – steht jetzt in LumiSettings
        public bool rayTracing = true;                    // alt – steht jetzt in LumiSettings

        public static int Slot = 1;
        static string PathOf(int slot) => System.IO.Path.Combine(Application.persistentDataPath, slot <= 1 ? "lumi-save.json" : $"lumi-save-{slot}.json");

        public static bool Exists(int slot) => System.IO.File.Exists(PathOf(slot));

        /// Früher hieß das Spiel intern „Lumi“ (Ordner …\LocalLow\Lumi\Lumi). Beim ersten Start unter neuem Namen
        /// werden Spielstände und Einstellungen von dort kopiert (nur Dateien, die es im neuen Ordner noch nicht gibt).
        public static void MigrateOldFolder()
        {
            try
            {
                string now = Application.persistentDataPath;
                string old = System.IO.Path.Combine(System.IO.Directory.GetParent(now).FullName, "Lumi");
                if (string.Equals(System.IO.Path.GetFullPath(old).TrimEnd('\\'), System.IO.Path.GetFullPath(now).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || !System.IO.Directory.Exists(old)) return;
                System.IO.Directory.CreateDirectory(now);
                foreach (var f in System.IO.Directory.GetFiles(old, "lumi-*.json"))
                {
                    string to = System.IO.Path.Combine(now, System.IO.Path.GetFileName(f));
                    if (!System.IO.File.Exists(to)) { System.IO.File.Copy(f, to); Debug.Log("[Lumi] übernommen: " + System.IO.Path.GetFileName(f)); }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Lumi] Alte Spielstände nicht übernommen: " + e.Message); }
        }

        public static LumiSave Load() => Load(Slot);
        public static LumiSave Load(int slot)
        {
            try { if (System.IO.File.Exists(PathOf(slot))) return JsonUtility.FromJson<LumiSave>(System.IO.File.ReadAllText(PathOf(slot))) ?? new LumiSave(); }
            catch (Exception e) { Debug.LogWarning("[Lumi] Spielstand nicht lesbar: " + e.Message); }
            return new LumiSave();
        }

        public void Store() => Store(Slot);
        public void Store(int slot)
        {
            try { System.IO.File.WriteAllText(PathOf(slot), JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Debug.LogWarning("[Lumi] Speichern fehlgeschlagen: " + e.Message); }
        }

        public static void Delete(int slot) { try { System.IO.File.Delete(PathOf(slot)); } catch (Exception) { } }
        public static void Copy(int from, int to) { Load(from).Store(to); }

        public bool HasProgress => moons.Count > 0 || bosses.Count > 0 || seen.Count > 0;

        // Mondsplitter einer Welt – der Boss zählt 3 (wie im Web-Spiel)
        public int MoonCount(int world)
        {
            string p = $"W{world}:", bossKey = $"W{world}:L{BossIndex}:"; int n = 0;
            foreach (var m in moons) if (m.StartsWith(p, StringComparison.Ordinal)) n += m.StartsWith(bossKey, StringComparison.Ordinal) ? 3 : 1;
            return n;
        }

        public int MoonCountAll() { int n = 0; for (int w = 0; w < 8; w++) n += MoonCount(w); return n; }
        public int BossCount => bosses.Count;

        /// Reich w erreichbar: Reich 0 immer, sonst Boss der Welt davor besiegt + genug Mondsplitter dort
        public bool KingdomOpen(int w) => w == 0 || (w < 8 && bosses.Contains($"W{w - 1}") && MoonCount(w - 1) >= TravelReq[w - 1]);
    }
}
