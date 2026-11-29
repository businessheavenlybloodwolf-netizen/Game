// Symbole der HTML-Version (SVG-Pfade aus src/style.css) als Texturen: Herz, Funken-Stern, Splitter-Raute, Mondsichel.
// Gerastert mit 4×4-Überabtastung (Füllung: Polygon gerade/ungerade, Rand: Abstand zur Kante).
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public static class LumiIcons
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static Color H(int rgb) => LumiUi.Hex(rgb);

        // ---------- Pfade (Koordinaten wie im SVG-viewBox) ----------
        static List<Vector2> Cubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int n = 12)
        {
            var l = new List<Vector2>();
            for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; l.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3); }
            return l;
        }
        static List<Vector2> HeartPath()
        {
            // M16 27 C6 19 1 14 1 8 C1 3 5 1 8.5 1 C12 1 14.5 3.5 16 6 C17.5 3.5 20 1 23.5 1 C27 1 31 3 31 8 C31 14 26 19 16 27Z
            var p = new List<Vector2> { new Vector2(16, 27) };
            p.AddRange(Cubic(new Vector2(16, 27), new Vector2(6, 19), new Vector2(1, 14), new Vector2(1, 8)));
            p.AddRange(Cubic(new Vector2(1, 8), new Vector2(1, 3), new Vector2(5, 1), new Vector2(8.5f, 1)));
            p.AddRange(Cubic(new Vector2(8.5f, 1), new Vector2(12, 1), new Vector2(14.5f, 3.5f), new Vector2(16, 6)));
            p.AddRange(Cubic(new Vector2(16, 6), new Vector2(17.5f, 3.5f), new Vector2(20, 1), new Vector2(23.5f, 1)));
            p.AddRange(Cubic(new Vector2(23.5f, 1), new Vector2(27, 1), new Vector2(31, 3), new Vector2(31, 8)));
            p.AddRange(Cubic(new Vector2(31, 8), new Vector2(31, 14), new Vector2(26, 19), new Vector2(16, 27)));
            return p;
        }
        static List<Vector2> Pts(params float[] xy) { var l = new List<Vector2>(); for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new Vector2(xy[i], xy[i + 1])); return l; }
        static List<Vector2> Circle(float cx, float cy, float r, int n = 40) { var l = new List<Vector2>(); for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2; l.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r)); } return l; }

        // ---------- Rastern ----------
        static bool Inside(List<Vector2> poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) && (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)) c = !c;
            return c;
        }
        static float EdgeDist(List<Vector2> poly, Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                d = Mathf.Min(d, (a + ab * t - p).magnitude);
            }
            return d;
        }

        public class Layer { public List<Vector2> Poly; public List<Vector2> Cut; public Color Fill; public Color Stroke; public float Sw; }

        /// Textur aus Schichten (je Polygon Füllung + Rand); vb = Größe des viewBox, px = Kantenlänge der Textur
        static Texture2D Render(string key, Vector2 vbMin, Vector2 vbSize, int pxW, int pxH, params Layer[] layers)
        {
            if (cache.TryGetValue(key, out var tex) && tex) return tex;
            tex = new Texture2D(pxW, pxH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[pxW * pxH];
            const int SS = 4;
            for (int y = 0; y < pxH; y++)
                for (int x = 0; x < pxW; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                        {
                            // Texturzeile 0 = unten, SVG-y nach unten → spiegeln
                            var p = new Vector2(vbMin.x + (x + (sx + 0.5f) / SS) / pxW * vbSize.x, vbMin.y + (1f - (y + (sy + 0.5f) / SS) / pxH) * vbSize.y);
                            Color c = Color.clear;
                            foreach (var L in layers)
                            {
                                bool inPoly = Inside(L.Poly, p) && (L.Cut == null || !Inside(L.Cut, p));
                                float e = EdgeDist(L.Poly, p); if (L.Cut != null) e = Mathf.Min(e, Inside(L.Poly, p) ? EdgeDist(L.Cut, p) : float.MaxValue);
                                Color lc = Color.clear;
                                if (inPoly) lc = L.Fill;
                                if (L.Sw > 0f && e <= L.Sw / 2f) lc = L.Stroke;
                                if (lc.a > 0f) c = Color.Lerp(c, new Color(lc.r, lc.g, lc.b, 1f), lc.a) + new Color(0, 0, 0, 0) ; // übereinander
                                if (lc.a > 0f) c.a = Mathf.Max(c.a, lc.a);
                            }
                            acc += c;
                        }
                    px[y * pxW + x] = acc / (SS * SS);
                }
            tex.SetPixels(px); tex.Apply();
            cache[key] = tex;
            return tex;
        }

        public static Texture2D Heart(bool full) => Render("heart" + full, Vector2.zero, new Vector2(32, 28), 64, 56,
            new Layer { Poly = HeartPath(), Fill = full ? H(0xff4f6d) : H(0x503040), Stroke = H(0x3a1f14), Sw = 2.4f },
            full ? new Layer { Poly = Circle(9, 8, 1, 24).ConvertAll(v => new Vector2(9 + (v.x - 9) * 3, 8 + (v.y - 8) * 2)), Fill = H(0xffc0cc) } : new Layer { Poly = new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero }, Fill = Color.clear });

        public static Texture2D Star() => Render("star", new Vector2(-12, -12), new Vector2(24, 24), 48, 48,
            new Layer { Poly = Pts(0, -11, 3, -3.5f, 11, -3.5f, 4.5f, 1.5f, 7, 10, 0, 5, -7, 10, -4.5f, 1.5f, -11, -3.5f, -3, -3.5f), Fill = H(0xffd23f), Stroke = H(0x3a1f14), Sw = 1.8f });

        public static Texture2D Shard(bool full) => Render("shard" + full, Vector2.zero, new Vector2(20, 30), 40, 60,
            new Layer { Poly = Pts(10, 1, 19, 15, 10, 29, 1, 15), Fill = full ? H(0x9ff4ff) : H(0x403050), Stroke = full ? Color.white : H(0xfff1d6), Sw = 1.8f },
            full ? new Layer { Poly = Pts(10, 4, 6, 15, 10, 12), Fill = Color.white } : new Layer { Poly = new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero }, Fill = Color.clear });

        // Mondsichel: großer Kreis minus versetzter Kreis (≈ M13 2 A9 9 0 1 0 18 17 A7 7 0 1 1 13 2Z)
        public static Texture2D Moon(bool full) => Render("moon" + full, Vector2.zero, new Vector2(20, 22), 40, 44,
            new Layer { Poly = Circle(9.6f, 11.2f, 9f), Cut = Circle(14.6f, 7.4f, 7f), Fill = full ? H(0xd8e8ff) : H(0x403050), Stroke = full ? H(0x3a1f14) : H(0xfff1d6), Sw = 1.6f });
    }
}
