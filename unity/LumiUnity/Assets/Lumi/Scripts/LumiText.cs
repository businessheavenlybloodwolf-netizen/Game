// Texte in 6 Sprachen – dieselben Wörterbücher wie im Web-Spiel (src/i18n, exportiert mit tools/export-i18n.mjs).
// T("ui.slot", "n", 2) → "Spielstand 2". Fehlt ein Text in der gewählten Sprache, wird Deutsch genommen (wie t() im Web).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Lumi
{
    public static class LumiText
    {
        public static string Lang { get; private set; } = "de";
        static readonly Dictionary<string, Dictionary<string, object>> dicts = new Dictionary<string, Dictionary<string, object>>();
        static List<KeyValuePair<string, string>> langs;

        /// Verfügbare Sprachen (Code, Name), Reihenfolge wie im Web-Spiel
        public static List<KeyValuePair<string, string>> Languages
        {
            get
            {
                if (langs != null) return langs;
                langs = new List<KeyValuePair<string, string>>();
                var idx = Resources.Load<TextAsset>("Lang/index");
                if (idx && MiniJson.Parse(idx.text) is List<object> l)
                    foreach (var o in l) if (o is Dictionary<string, object> d) langs.Add(new KeyValuePair<string, string>(U.Str(d, "code"), U.Str(d, "name")));
                if (langs.Count == 0) langs.Add(new KeyValuePair<string, string>("de", "Deutsch"));
                return langs;
            }
        }

        /// "" = Systemsprache (wie detectLang im Web: unbekannt → Englisch)
        public static void SetLang(string code)
        {
            if (string.IsNullOrEmpty(code)) code = Detect();
            Lang = Dict(code) != null ? code : "de";
        }

        static string Detect()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.German: return "de";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Turkish: return "tr";
                default: return "en";
            }
        }

        static Dictionary<string, object> Dict(string code)
        {
            if (dicts.TryGetValue(code, out var d)) return d;
            var ta = Resources.Load<TextAsset>("Lang/" + code);
            d = ta ? MiniJson.Parse(ta.text) as Dictionary<string, object> : null;
            dicts[code] = d;
            return d;
        }

        static object Walk(object o, string key)
        {
            foreach (var part in key.Split('.'))
            {
                if (o is Dictionary<string, object> d) { if (!d.TryGetValue(part, out o)) return null; }
                else if (o is List<object> l && int.TryParse(part, out int i)) { if (i < 0 || i >= l.Count) return null; o = l[i]; }
                else return null;
            }
            return o;
        }

        /// Roher Wert (Text, Liste, Objekt) – mit Rückfall auf Deutsch
        public static object Get(string key) => Walk(Dict(Lang), key) ?? LumiTextExtra.Get(key, Lang) ?? Walk(Dict("de"), key);

        /// Text mit Platzhaltern: T("ui.needTravel", "boss", "Moderich", "n", 10, "name", "Blütenwiesen")
        public static string T(string key, params object[] kv)
        {
            var v = Get(key) as string;
            if (v == null) return key;
            if (kv != null && kv.Length > 1)
            {
                var p = new Dictionary<string, string>();
                for (int i = 0; i + 1 < kv.Length; i += 2) p[kv[i].ToString()] = kv[i + 1]?.ToString() ?? "";
                v = Regex.Replace(v, @"\{(\w+)\}", m => p.TryGetValue(m.Groups[1].Value, out var s) ? s : "");
            }
            return v;
        }

        /// Liste von Texten (z. B. bossHit) oder Dialogzeilen [[rolle, text], …]
        public static List<object> Arr(string key) => Get(key) as List<object> ?? new List<object>();

        public static string WorldName(int w) => T($"worlds.{w}.name");
        public static string BossName(int w) => T($"worlds.{w}.boss");
        public static string LevelName(int w, int i) => i >= 0 && i < 5 ? T($"worlds.{w}.levels.{i}") : WorldName(w);
    }
}
