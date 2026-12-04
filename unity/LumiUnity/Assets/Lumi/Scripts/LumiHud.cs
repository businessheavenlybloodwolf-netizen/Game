// Spielanzeige-Bausteine (im Stil der HTML-Version, src/style.css). Weitere Teile folgen im HUD-Punkt der Liste.
using UnityEngine;

namespace Lumi
{
    public static class LumiHud
    {
        static GUIStyle name;
        static readonly Color Cream = new Color(1f, 0.945f, 0.839f), Dark = new Color(0.078f, 0.04f, 0.118f, 0.7f);

        static void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }

        /// Quest-Anzeige oben rechts: Titel + Ziel in einer dunklen Pille mit hellem Rand (wie .pill)
        public static void Quest(string title, string goal, float k, float top = 20f)
        {
            int f1 = Mathf.RoundToInt(22 * k), f2 = Mathf.RoundToInt(19 * k);
            float w = Mathf.Max(LumiUi.Measure(title, f1).x, LumiUi.Measure(goal, f2, false).x) + 48 * k, h = 82 * k;
            var r = new Rect(Screen.width - w - 22 * k, top == 20f ? 20 * k : top, w, h);
            LumiUi.Panel(r, new Color(0.157f, 0.078f, 0.196f, 0.55f), new Color(1f, 0.945f, 0.839f, 0.85f), 22 * k, 3 * k);
            LumiUi.Outlined(new Rect(r.x + 24 * k, r.y + 8 * k, w, 36 * k), title, f1, new Color(1f, 0.85f, 0.42f), LumiUi.Brown, TextAnchor.MiddleLeft, 1.5f * k);
            LumiUi.Outlined(new Rect(r.x + 24 * k, r.y + 42 * k, w, 32 * k), goal, f2, Color.white, LumiUi.Brown, TextAnchor.MiddleLeft, 1.5f * k);
        }

        /// Schwarzblende (Röhre, Levelwechsel), gezeichnet von LumiMenu über allem
        public static float FadeA;

        static readonly Color PillFill = new Color(0.157f, 0.078f, 0.196f, 0.45f), PillRim = new Color(1f, 0.945f, 0.839f, 0.85f);

        /// Herzen oben links (#hearts): volle rote / leere dunkle Herzen, kurzer Puls bei Änderung
        static int lastHp = -1; static float hpPulse;
        public static void Hearts(int n, int max, float k)
        {
            if (n != lastHp) { if (lastHp >= 0) hpPulse = 0.35f; lastHp = n; }
            if (hpPulse > 0f) hpPulse -= Time.unscaledDeltaTime;
            float s = 1f + (hpPulse > 0f ? Mathf.Sin((1f - hpPulse / 0.35f) * Mathf.PI) * 0.25f : 0f);
            float w = 46 * k * s, h = 40 * k * s, x = 22 * k, y = 20 * k;
            for (int i = 0; i < max; i++) GUI.DrawTexture(new Rect(x + i * (w + 5 * k), y, w, h), LumiIcons.Heart(i < n));
        }

        /// Pille oben rechts (.pill): Symbol + Zahl (+ kleiner Zusatz), rechtsbündig; gibt die nächste y-Position zurück
        public static float Pill(float y, Texture2D icon, string text, string small, float k, float pop, float scale = 1f)
        {
            int fs = Mathf.RoundToInt(30 * k * scale), fsS = Mathf.RoundToInt(18 * k * scale);
            float iw = icon ? 32 * k * scale : 0f, gap = 10 * k * scale;
            float tw = LumiUi.Measure(text, fs).x, sw = small != null ? LumiUi.Measure(small, fsS).x + 8 * k : 0f;
            float h = 50 * k * scale, w = 30 * k * scale + iw + (icon ? gap : 0) + tw + sw;
            float p = pop > 0f ? 1f + Mathf.Sin((1f - pop / 0.25f) * Mathf.PI) * 0.18f : 1f;
            var r = new Rect(Screen.width - 22 * k - w * p, y, w * p, h * p);
            LumiUi.Panel(r, PillFill, PillRim, h * p / 2f, 3 * k);
            float x = r.x + 15 * k * scale;
            if (icon) { GUI.DrawTexture(new Rect(x, r.y + (r.height - iw) / 2f, iw, iw), icon, ScaleMode.ScaleToFit); x += iw + gap; }
            LumiUi.Outlined(new Rect(x, r.y, tw + 20, r.height), text, Mathf.RoundToInt(fs * p), Color.white, LumiUi.Brown, TextAnchor.MiddleLeft, 2f * k);
            if (small != null) LumiUi.Outlined(new Rect(x + tw * p + 8 * k, r.y + 3 * k, sw + 20, r.height), small, fsS, new Color(1, 1, 1, 0.8f), LumiUi.Brown, TextAnchor.MiddleLeft, 1.5f * k);
            return y + r.height + 8 * k;
        }

        /// 7 Splitter des Morgenlichts (#shards) – je besiegtem Boss einer
        public static float Shards(float y, int got, float k)
        {
            float sw = 20 * k, sh = 30 * k, gap = 5 * k, w = 7 * sw + 6 * gap + 30 * k, h = 48 * k;
            var r = new Rect(Screen.width - 22 * k - w, y, w, h);
            LumiUi.Panel(r, PillFill, PillRim, h / 2f, 3 * k);
            for (int i = 0; i < 7; i++) GUI.DrawTexture(new Rect(r.x + 15 * k + i * (sw + gap), r.y + (h - sh) / 2f, sw, sh), LumiIcons.Shard(i < got));
            return y + h + 8 * k;
        }

        /// Meldung (#toast): gelblich mit dunkler Kontur, oben in der Mitte, erscheint mit kleinem Zoom
        public static void Toast(string text, float left, float k)
        {
            float a = Mathf.Clamp01(left * 2f), s = 0.9f + 0.1f * Mathf.Clamp01(a * 2f);
            int fs = Mathf.RoundToInt(34 * k * s);
            var o = GUI.color; GUI.color = new Color(1, 1, 1, a);
            LumiUi.Outlined(new Rect(0, Screen.height * 0.22f, Screen.width, 60 * k), text, fs, LumiUi.Hex(0xfff6d0), LumiUi.Brown, TextAnchor.MiddleCenter, 2.5f * k);
            GUI.color = o;
        }

        /// Banner (#banner): kleine Zeile in Großbuchstaben darüber, großer gelber Titel mit dicker Kontur, „ploppt“ auf
        public static void Banner(string title, string sub, float left, float dur, float k)
        {
            float age = dur - left, a = Mathf.Clamp01(left) * Mathf.Clamp01(age / 0.25f);
            float pt = Mathf.Clamp01(age / 0.45f), s = 0.7f + 0.3f * (1f + 2.6f * Mathf.Pow(pt - 1f, 3) + 1.6f * Mathf.Pow(pt - 1f, 2)); // Überschwingen
            var o = GUI.color; GUI.color = new Color(1, 1, 1, a);
            float y = Screen.height * 0.34f;
            LumiUi.Outlined(new Rect(0, y - 44 * k, Screen.width, 40 * k), (sub ?? "").ToUpperInvariant(), Mathf.RoundToInt(26 * k * s), LumiUi.Cream, LumiUi.Brown, TextAnchor.MiddleCenter, 2f * k);
            LumiUi.Outlined(new Rect(0, y, Screen.width, 100 * k), title, Mathf.RoundToInt(76 * k * s), LumiUi.Hex(0xffe066), LumiUi.Brown, TextAnchor.MiddleCenter, 4f * k);
            GUI.color = o;
        }

        /// Interaktionshinweis unten (#prompt): dunkle Pille mit hellem Rand, Taste in heller Kapsel
        public static void Prompt(string key, string text, float k)
        {
            int fs = Mathf.RoundToInt(26 * k), fk = Mathf.RoundToInt(20 * k);
            float kw = LumiUi.Measure(key, fk).x + 18 * k, tw = LumiUi.Measure(text, fs).x;
            float w = kw + tw + 46 * k, h = 52 * k;
            var r = new Rect((Screen.width - w) / 2f, Screen.height - 140 * k - h, w, h);
            LumiUi.Panel(r, new Color(0.157f, 0.078f, 0.196f, 0.8f), LumiUi.Cream, 16 * k, 3 * k);
            var kr = new Rect(r.x + 14 * k, r.y + (h - 34 * k) / 2f, kw, 34 * k);
            LumiUi.Panel(kr, LumiUi.Cream, LumiUi.Cream, 8 * k, 0);
            LumiUi.Text(kr, key, fk, LumiUi.Brown, TextAnchor.MiddleCenter);
            LumiUi.Text(new Rect(kr.xMax + 10 * k, r.y, tw + 20, h), text, fs, Color.white, TextAnchor.MiddleLeft);
        }

        /// Rennzeit oben in der Mitte (#race: türkis, dunkle Kontur)
        public static void Race(float seconds, float k)
        {
            string s = seconds.ToString(seconds < 10 ? "0.0" : "0");
            LumiUi.Outlined(new Rect(0, Screen.height * 0.12f, Screen.width, 80 * k), s, Mathf.RoundToInt(62 * k), LumiUi.Hex(0x6fe8d8), LumiUi.Hex(0x1a3a3a), TextAnchor.MiddleCenter, 3 * k);
        }

        /// Boss-Lebensleiste oben in der Mitte (#bossbar): Name, cremefarbener Rahmen, lila Füllung
        public static void BossBar(string bossName, float frac, float k)
        {
            if (name == null) name = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            name.fontSize = Mathf.RoundToInt(28 * k);
            float w = Mathf.Min(620 * k, Screen.width * 0.6f), x = (Screen.width - w) / 2f, y = 18 * k;
            var nr = new Rect(x, y, w, 40 * k);
            name.normal.textColor = new Color(0.1f, 0.04f, 0.14f); GUI.Label(new Rect(nr.x + 2, nr.y + 2, nr.width, nr.height), bossName, name);
            name.normal.textColor = new Color(0.9f, 0.82f, 1f); GUI.Label(nr, bossName, name);
            var bar = new Rect(x, y + 44 * k, w, 26 * k);
            float b = 4 * k;
            Box(bar, Cream);
            var inner = new Rect(bar.x + b, bar.y + b, bar.width - 2 * b, bar.height - 2 * b);
            Box(inner, Dark);
            var fill = new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(frac), inner.height);
            Box(new Rect(fill.x, fill.y, fill.width, fill.height * 0.5f), new Color(0.77f, 0.61f, 1f));
            Box(new Rect(fill.x, fill.y + fill.height * 0.5f, fill.width, fill.height * 0.5f), new Color(0.48f, 0.24f, 1f));
        }
    }
}
