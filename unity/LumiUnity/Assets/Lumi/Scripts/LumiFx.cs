// Einfache Effekt-Bausteine: Ringe/Scheiben (Warnringe, Schockwellen, Schatten), Flächen, Kegel, Leuchten.
// Partikel (Burst) siehe Abschnitt unten.
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public static class LumiFx
    {
        static Material baseMat;
        static Material NewMat(Color c)
        {
            if (baseMat == null) baseMat = Resources.Load<Material>("LumiLit");
            var m = baseMat ? new Material(baseMat) : new Material(Shader.Find("Standard"));
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        class RingData : MonoBehaviour { public int Seg = 48; }

        /// flacher Ring (rIn > 0) oder Scheibe (rIn = 0) in der XZ-Ebene
        public static GameObject Ring(Transform parent, Vector3 pos, float rIn, float rOut, Color color)
        {
            var g = new GameObject("Ring");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.AddComponent<RingData>();
            g.AddComponent<MeshFilter>().sharedMesh = new Mesh();
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = NewMat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetRing(g, rIn, rOut);
            return g;
        }

        public static void SetRing(GameObject g, float rIn, float rOut)
        {
            var mf = g.GetComponent<MeshFilter>(); if (!mf) return;
            int n = 48;
            var m = mf.sharedMesh; m.Clear();
            var v = new Vector3[(n + 1) * 2]; var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v[i * 2] = new Vector3(c * rIn, 0, s * rIn); v[i * 2 + 1] = new Vector3(c * rOut, 0, s * rOut);
                if (i < n)
                {
                    int k = i * 2;
                    tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });   // beide Seiten sichtbar
                    tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                }
            }
            m.vertices = v; m.SetTriangles(tri, 0);
            var nor = new Vector3[v.Length]; for (int i = 0; i < nor.Length; i++) nor[i] = Vector3.up; m.normals = nor;
            m.RecalculateBounds();
        }

        /// zweiseitige Fläche 1×1 in der XY-Ebene (mit Euler(90, …) flach auf den Boden legen)
        public static GameObject Quad(Transform parent, Color color)
        {
            var g = new GameObject("Fläche");
            g.transform.SetParent(parent, false);
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) },
                triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 },
            };
            m.RecalculateNormals(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = NewMat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// Kegel/Kegelstumpf entlang +Y (Fuß bei y = 0)
        public static GameObject Cone(Transform parent, Vector3 localPos, float rBase, float h, Color color, float rTop = 0f)
        {
            var g = new GameObject("Kegel");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            int n = 16;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * rBase, 0, s * rBase)); v.Add(new Vector3(c * rTop, h, s * rTop));
            }
            for (int i = 0; i < n; i++) { int k = i * 2; tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
            int cb = v.Count; v.Add(Vector3.zero);
            for (int i = 0; i < n; i++) tri.AddRange(new[] { cb, i * 2 + 2, i * 2 });
            if (rTop > 0f) { int ct = v.Count; v.Add(new Vector3(0, h, 0)); for (int i = 0; i < n; i++) tri.AddRange(new[] { ct, i * 2 + 1, i * 2 + 3 }); }
            var m = new Mesh { vertices = v.ToArray(), triangles = tri.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = NewMat(color);
            return g;
        }

        /// Leuchten (HDRP-Emission, nicht von der Sonnen-Belichtung abgedunkelt)
        public static void Glow(GameObject g, Color c, float intensity)
        {
            if (!g) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var m = r.material;
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", c * intensity);
                if (m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight", 0f);
            }
        }

        // ---------------- Partikel (nach src/particles.js) ----------------
        // Je Farbe/Art ein ParticleSystem mit HDRP-Unlit-Material (Farbe über Emission, unabhängig von der Belichtung).
        // Ausblenden wie im Web über die Lebenszeit (hier: Größe schrumpft, da HDRP-Unlit keine Vertexfarben nutzt).
        static readonly Dictionary<string, ParticleSystem> systems = new Dictionary<string, ParticleSystem>();
        static Material addBase, alphaBase;
        static Texture2D dotTex, starTex;
        static Transform fxRoot;
        public static float Rate = 1f; // Umgebungspartikel (Einstellung „Effekte“)

        static Texture2D Dot()
        {
            if (dotTex) return dotTex;
            int n = 64; dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            dotTex.SetPixels(px); dotTex.Apply(); return dotTex;
        }
        static Texture2D StarTex()
        {
            if (starTex) return starTex;
            int n = 64; starTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n * 2 - 1), dy = Mathf.Abs((y + 0.5f) / n * 2 - 1), d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(1 - d * 2.2f), rays = Mathf.Clamp01(1 - Mathf.Min(dx, dy) * 9f) * Mathf.Clamp01(1 - Mathf.Max(dx, dy));
                    float a = Mathf.Clamp01(core + rays * 0.9f);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            starTex.SetPixels(px); starTex.Apply(); return starTex;
        }

        static ParticleSystem Sys(Color c, bool add, bool sparkle, float gravity, float drag)
        {
            string key = ColorUtility.ToHtmlStringRGB(c) + (add ? "a" : "n") + (sparkle ? "s" : "d") + gravity.ToString("0.0") + "_" + drag.ToString("0.0");
            if (systems.TryGetValue(key, out var ps) && ps) return ps;
            if (!fxRoot) { var r = new GameObject("Partikel"); Object.DontDestroyOnLoad(r); fxRoot = r.transform; r.AddComponent<FxRunner>(); }
            var go = new GameObject("Partikel " + key);
            go.transform.SetParent(fxRoot, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = add ? 400 : 300;
            main.startSpeed = 0f; main.startLifetime = 1f; main.startSize = 1f;
            main.gravityModifier = -gravity / Mathf.Max(0.1f, Mathf.Abs(Physics.gravity.y));
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            if (drag > 0f)
            {
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 1000f; lv.drag = drag;
                lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = false;
            }
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.6f, 0.75f), new Keyframe(1, 0)));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false;
            rend.material = ParticleMat(c, add, sparkle);
            ps.Play();
            systems[key] = ps;
            return ps;
        }

        static Material ParticleMat(Color c, bool add, bool sparkle)
        {
            if (addBase == null) addBase = Resources.Load<Material>("LumiParticleAdd");
            if (alphaBase == null) alphaBase = Resources.Load<Material>("LumiParticle");
            var b = add ? addBase : alphaBase;
            Material m;
            if (b) m = new Material(b);
            else { var sh = Shader.Find("HDRP/Unlit") ?? Shader.Find("Sprites/Default"); m = new Material(sh); }
            var tex = sparkle ? StarTex() : Dot();
            if (m.HasProperty("_UnlitColorMap")) m.SetTexture("_UnlitColorMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            float e = add ? 2.2f : 1.1f;
            if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", new Color(c.r * 0.05f, c.g * 0.05f, c.b * 0.05f, add ? 1f : 0.85f));
            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", new Color(c.r, c.g, c.b) * e);
            if (m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight", 0f);
            if (m.HasProperty("_Color")) m.color = c;
            return m;
        }

        /// Partikelwolke wie particles.burst im Web: zufällige Richtung, leicht nach oben, Größe/Lebenszeit gestreut.
        /// add = leuchtend (additiv); sparkle = Stern- statt Punkt-Textur (Standard: wie add); mixWhite = jedes 2. Teilchen weiß.
        public static void Burst(Vector3 pos, Color color, int count, float speed = 4f, float size = 0.7f, bool add = true, float life = 0.6f,
            float gravity = -4f, bool flat = false, float spread = 0f, float up = 0.5f, bool? sparkle = null, bool? mixWhite = null, float drag = 1.5f, float upRand = 1f)
        {
            if (count <= 0) return;
            bool sp = sparkle ?? add, mw = mixWhite ?? add;
            var a = Sys(color, add, sp, gravity, drag);
            var w = mw ? Sys(Color.white, add, sp, gravity, drag) : null;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = pos;
                if (spread > 0f) p += new Vector3((Random.value - 0.5f) * spread, (Random.value - 0.5f) * spread * 0.5f, (Random.value - 0.5f) * spread);
                float ang = Random.value * Mathf.PI * 2;
                var v = new Vector3(Mathf.Cos(ang), up + Random.value * upRand, Mathf.Sin(ang));
                v = v.normalized * speed * (0.5f + Random.value * 0.7f);
                if (flat) v.y *= 0.2f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = p, velocity = v, startSize = size * (0.6f + Random.value * 0.8f),
                    startLifetime = life * (0.7f + Random.value * 0.6f), startColor = Color.white, applyShapeToPosition = false,
                };
                ((w != null && (i & 1) == 1) ? w : a).Emit(ep, 1);
            }
        }

        /// Druckwellen-Ring (particles.ring): wächst von r0 auf r1 und blendet aus
        public static void ShockRing(Vector3 pos, Color color, float r1 = 3f, float life = 0.4f, float r0 = 0.3f)
        {
            if (!fxRoot) Sys(Color.white, true, true, -4f, 1.5f);
            var g = Ring(fxRoot, pos + Vector3.up * 0.1f, 0.85f, 1f, color);
            Glow(g, color, 1.5f);
            float t = 0f;
            FxRunner.Add(dt =>
            {
                if (!g) return true;
                t += dt; float k = t / life;
                if (k >= 1f) { Object.Destroy(g); return true; }
                float s = r0 + (r1 - r0) * k;
                g.transform.localScale = new Vector3(s, 1f, s);
                var r = g.GetComponent<Renderer>();
                if (r && r.material.HasProperty("_EmissiveColor")) r.material.SetColor("_EmissiveColor", color * 1.5f * (1f - k));
                return false;
            });
        }

        public static void ClearParticles() { foreach (var ps in systems.Values) if (ps) ps.Clear(); }

        class FxRunner : MonoBehaviour
        {
            static readonly List<System.Func<float, bool>> jobs = new List<System.Func<float, bool>>();
            public static void Add(System.Func<float, bool> j) => jobs.Add(j);
            void Update()
            {
                float dt = Time.deltaTime;
                for (int i = jobs.Count - 1; i >= 0; i--) { bool end; try { end = jobs[i](dt); } catch { end = true; } if (end) jobs.RemoveAt(i); }
            }
        }
    }
}
