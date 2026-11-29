// Spielanzeige-Bausteine (im Stil der HTML-Version, src/style.css). Weitere Teile folgen im HUD-Punkt der Liste.
using UnityEngine;

namespace Lumi
{
    public static class LumiHud
    {
        static GUIStyle name;
        static readonly Color Cream = new Color(1f, 0.945f, 0.839f), Dark = new Color(0.078f, 0.04f, 0.118f, 0.7f);

        static void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }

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
