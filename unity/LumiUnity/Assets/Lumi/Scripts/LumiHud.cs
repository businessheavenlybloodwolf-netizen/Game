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
        public static void Quest(string title, string goal, float k)
        {
            int f1 = Mathf.RoundToInt(22 * k), f2 = Mathf.RoundToInt(19 * k);
            float w = Mathf.Max(LumiUi.Measure(title, f1).x, LumiUi.Measure(goal, f2, false).x) + 48 * k, h = 82 * k;
            var r = new Rect(Screen.width - w - 22 * k, 20 * k, w, h);
            LumiUi.Panel(r, new Color(0.157f, 0.078f, 0.196f, 0.55f), new Color(1f, 0.945f, 0.839f, 0.85f), 22 * k, 3 * k);
            LumiUi.Outlined(new Rect(r.x + 24 * k, r.y + 8 * k, w, 36 * k), title, f1, new Color(1f, 0.85f, 0.42f), LumiUi.Brown, TextAnchor.MiddleLeft, 1.5f * k);
            LumiUi.Outlined(new Rect(r.x + 24 * k, r.y + 42 * k, w, 32 * k), goal, f2, Color.white, LumiUi.Brown, TextAnchor.MiddleLeft, 1.5f * k);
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
