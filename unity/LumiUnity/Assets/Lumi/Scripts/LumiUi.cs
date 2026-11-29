// UI-Bausteine im Stil der HTML-Version (src/style.css): runde Panels/Pillen mit Rand und Schattenkante, Text mit Kontur.
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public static class LumiUi
    {
        public static readonly Color Cream = Hex(0xfff1d6), CreamBtn = Hex(0xfff8e6), Brown = Hex(0x3a1f14), Ink = Hex(0x4a2a1e), Gold = Hex(0xffd23f);
        public static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        static readonly Dictionary<long, GUIStyle> styles = new Dictionary<long, GUIStyle>();

        // Textur einer abgerundeten Fläche mit Rand (9-Slice); r und bw in Pixeln
        static Texture2D RoundTex(int r, int bw, Color fill, Color border)
        {
            int n = r * 2 + 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            float c = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Abstand zur abgerundeten Kante (Ecken: Kreis mit Radius r; Mitte: gerade Kanten)
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float qx = Mathf.Max(Mathf.Abs(fx - c) - (c - r), 0f), qy = Mathf.Max(Mathf.Abs(fy - c) - (c - r), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - r + Mathf.Min(Mathf.Max(Mathf.Abs(fx - c) - (c - r), Mathf.Abs(fy - c) - (c - r)), 0f);
                    // d < 0 innen; Kante bei 0 (außen), Rand bis -bw
                    float aOut = Mathf.Clamp01(0.5f - d);
                    float inner = Mathf.Clamp01(0.5f - (d + bw));
                    Color col = Color.Lerp(border, fill, inner);
                    col.a *= aOut;
                    px[y * n + x] = col;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        public static GUIStyle Round(int r, int bw, Color fill, Color border)
        {
            r = Mathf.Clamp(r, 2, 60); bw = Mathf.Clamp(bw, 0, r);
            long key = ((long)r << 48) ^ ((long)bw << 40) ^ ((long)ColorKey(fill) << 20) ^ ColorKey(border);
            if (styles.TryGetValue(key, out var st) && st.normal.background) return st;
            st = new GUIStyle { normal = { background = RoundTex(r, bw, fill, border) }, border = new RectOffset(r + 2, r + 2, r + 2, r + 2) };
            styles[key] = st;
            return st;
        }
        static int ColorKey(Color c) => (Mathf.RoundToInt(c.r * 31) << 15) | (Mathf.RoundToInt(c.g * 31) << 10) | (Mathf.RoundToInt(c.b * 31) << 5) | Mathf.RoundToInt(c.a * 31);

        /// abgerundetes Panel mit Rand und optionaler Schattenkante unten (box-shadow: 0 Npx 0)
        public static void Panel(Rect r, Color fill, Color border, float radius, float bw, float shadow = 0f, Color? shadowColor = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            int ri = Mathf.RoundToInt(radius), bi = Mathf.Max(0, Mathf.RoundToInt(bw));
            if (shadow > 0f) Round(ri, 0, shadowColor ?? new Color(Brown.r, Brown.g, Brown.b, 0.45f), Color.clear).Draw(new Rect(r.x, r.y + shadow, r.width, r.height), false, false, false, false);
            Round(ri, bi, fill, border).Draw(r, false, false, false, false);
        }

        static GUIStyle text;
        /// Text mit Kontur (wie text-shadow im Web: 2 px rundum + 3 px unten)
        public static void Outlined(Rect r, string s, int size, Color fill, Color outline, TextAnchor align = TextAnchor.MiddleLeft, float ow = 2f, bool bold = true)
        {
            if (text == null) text = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false };
            text.fontSize = size; text.alignment = align; text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.normal.textColor = outline;
            foreach (var o in new[] { new Vector2(ow, 0), new Vector2(-ow, 0), new Vector2(0, -ow), new Vector2(0, ow * 1.5f), new Vector2(ow, ow), new Vector2(-ow, ow) })
                GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), s, text);
            text.normal.textColor = fill;
            GUI.Label(r, s, text);
        }

        static GUIStyle plain;
        public static void Text(Rect r, string s, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, bool bold = true, bool wrap = false)
        {
            if (plain == null) plain = new GUIStyle(GUI.skin.label);
            plain.fontSize = size; plain.alignment = align; plain.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; plain.wordWrap = wrap;
            plain.normal.textColor = c;
            GUI.Label(r, s, plain);
        }
        public static Vector2 Measure(string s, int size, bool bold = true)
        {
            if (plain == null) plain = new GUIStyle(GUI.skin.label);
            plain.fontSize = size; plain.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; plain.wordWrap = false;
            return plain.CalcSize(new GUIContent(s));
        }
    }
}
