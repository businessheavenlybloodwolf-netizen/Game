// Lebendige Umgebung (Punkt 6 der Liste): bewegte Szenerie aus world.js (Wolken, Zahnräder, Windmühlen, Luftschiffe),
// Gras wie src/grass.js (Halme per Instancing, Wind, Lumi drückt die Halme zur Seite) und Wellen auf Wasser/Lava.
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    // ---------------- bewegte Szenerie ----------------
    public class LumiAnimProp : MonoBehaviour
    {
        public string Kind; public float Sp, Ph, BaseY, X0, X1, Angle;
        public Quaternion Q0; public Transform Prop;

        /// Web-Quaternion (x, y, z, w) → Unity (X gespiegelt)
        public static Quaternion WebQ(List<object> q) => q != null && q.Count == 4 ? new Quaternion((float)U.D(q[0]), -(float)U.D(q[1]), -(float)U.D(q[2]), (float)U.D(q[3])) : Quaternion.identity;

        public static void BuildAll(Transform level, Dictionary<string, object> data, string key)
        {
            foreach (var v in U.Arr(data, "anims"))
            {
                var o = U.Obj(v);
                var g = new GameObject("Bewegt " + U.Str(o, "kind"));
                g.transform.SetParent(level, false);
                g.transform.position = U.Vec(U.Get(o, "pos"));
                var a = g.AddComponent<LumiAnimProp>();
                a.Kind = U.Str(o, "kind"); a.Sp = (float)U.Num(o, "sp"); a.Ph = (float)U.Num(o, "ph");
                a.Q0 = WebQ(U.Arr(o, "q")); g.transform.rotation = a.Q0;
                a.BaseY = g.transform.position.y;
                a.X0 = -(float)U.Num(o, "x1"); a.X1 = -(float)U.Num(o, "x0"); // gespiegelt: Unity zieht nach −X
                if (U.Model($"Levels/{key}_{U.Str(o, "model")}", g.transform) == null) { Destroy(g); continue; }
                if (U.Get(o, "prop") != null)
                {
                    var pt = new GameObject("Propeller").transform; pt.SetParent(g.transform, false); pt.localPosition = U.Vec(U.Get(o, "prop"));
                    if (U.Model($"Levels/{key}_{U.Str(o, "model")}_Prop", pt) != null) a.Prop = pt; else Destroy(pt.gameObject);
                }
                foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = a.Kind == "drift" ? UnityEngine.Rendering.ShadowCastingMode.Off : r.shadowCastingMode;
            }
        }

        void Update()
        {
            var G = LumiGame.Instance;
            if (G == null || G.Paused) return;
            float dt = Time.deltaTime, t = G.LevelTime;
            switch (Kind)
            {
                case "drift":
                    var p = transform.position; p.x -= Sp * dt; if (p.x < X0) p.x = X1; transform.position = p; break;
                case "spin":
                    Angle += Sp * dt; transform.rotation = Q0 * Quaternion.AngleAxis(-Angle * Mathf.Rad2Deg, Vector3.forward); break;
                case "windmill":
                    transform.rotation = Q0 * Quaternion.AngleAxis(-t * 0.9f * Mathf.Rad2Deg, Vector3.forward); break;
                case "ship":
                    var sp = transform.position; sp.y = BaseY + Mathf.Sin(t * 0.6f + Ph) * 0.8f; transform.position = sp;
                    transform.rotation = Q0 * Quaternion.AngleAxis(-Mathf.Sin(t * 0.5f + Ph) * 0.04f * Mathf.Rad2Deg, Vector3.forward);
                    if (Prop) Prop.localRotation = Quaternion.AngleAxis(t * 12f * Mathf.Rad2Deg, Vector3.right);
                    break;
            }
        }
    }

    // ---------------- Gras ----------------
    public class LumiGrass : MonoBehaviour
    {
        const float CELL = 24f;
        class Cell { public Vector3 C; public Vector3[] P; public Quaternion[] R; public Vector3[] S; public Matrix4x4[] M; }
        readonly List<Cell> cells = new List<Cell>();
        Mesh blade; Material mat; RenderParams rp;
        float far = 48f;
        public int Count;

        static Mesh Blade()
        {
            // spitz zulaufender Halm aus 3 Segmenten (7 Ecken), leicht gebogen (grass.js bladeGeometry, X gespiegelt)
            float[] H = { 0, 0.35f, 0.7f, 1 }, W = { 0.07f, 0.06f, 0.04f, 0 };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                float z = H[i] * H[i] * 0.12f;
                if (i < 3) { v.Add(new Vector3(W[i], H[i], z)); v.Add(new Vector3(-W[i], H[i], z)); uv.Add(new Vector2(0, H[i])); uv.Add(new Vector2(1, H[i])); n.Add(new Vector3(0, 1, 0.35f).normalized); n.Add(new Vector3(0, 1, 0.35f).normalized); }
                else { v.Add(new Vector3(0, H[i], z)); uv.Add(new Vector2(0.5f, 1)); n.Add(new Vector3(0, 1, 0.35f).normalized); }
            }
            var m = new Mesh { name = "Halm" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n);
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 4, 6, 5 }, 0);
            m.bounds = new Bounds(new Vector3(0, 0.5f, 0), Vector3.one * 2f);
            return m;
        }

        static Texture2D Gradient(Color root, Color tip)
        {
            var t = new Texture2D(2, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 32; y++) { var c = Color.Lerp(Color.Lerp(root, tip, 0.35f), tip, Mathf.Pow(y / 31f, 0.8f)) * 1.15f; c.a = 1f; /* heller, wie das Zusatzlicht im Web */ t.SetPixel(0, y, c); t.SetPixel(1, y, c); }
            t.Apply(); return t;
        }

        public static LumiGrass Build(Transform level, Dictionary<string, object> data, int quality)
        {
            var gr = U.Obj(data, "grass");
            if (gr == null || quality <= 0) return null;
            var areas = U.Arr(gr, "areas");
            if (areas.Count == 0) return null;
            var baseMat = Resources.Load<Material>("LumiGrass");
            if (!baseMat) return null;
            var go = new GameObject("Gras"); go.transform.SetParent(level, false);
            var g = go.AddComponent<LumiGrass>();
            g.mat = new Material(baseMat) { enableInstancing = true };
            var tex = Gradient(U.Col(gr, "root", new Color(0.18f, 0.48f, 0.17f)), U.Col(gr, "tip", new Color(0.71f, 0.91f, 0.42f)));
            if (g.mat.HasProperty("_BaseColorMap")) g.mat.SetTexture("_BaseColorMap", tex);
            if (g.mat.HasProperty("_BaseColor")) g.mat.SetColor("_BaseColor", Color.white);
            g.blade = Blade();
            g.rp = new RenderParams(g.mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e5f) };
            g.far = 30f + 12f * quality;
            float density = quality >= 2 ? 9f : 5f;
            int max = quality >= 2 ? 120000 : 60000;
            var hz = U.Arr(data, "hazards");
            var rnd = new System.Random(4711);
            float R() => (float)rnd.NextDouble();
            var map = new Dictionary<long, List<(Vector3, Quaternion, Vector3)>>();
            int total = 0;
            var hits = new RaycastHit[8];
            foreach (var av in areas)
            {
                var a = U.Obj(av);
                string k = U.Str(a, "k");
                float ax = (float)U.Num(a, "x"), az = (float)U.Num(a, "z"), r = (float)U.Num(a, "r"), w = (float)U.Num(a, "w"), d = (float)U.Num(a, "d"), top = (float)U.Num(a, "top");
                float area = k == "box" ? w * d : Mathf.PI * r * r;
                int n = Mathf.RoundToInt(area * density);
                if (total + n > max) n = max - total;
                if (n <= 0) break;
                for (int i = 0; i < n; i++)
                {
                    float x, z, y = top - 0.02f;
                    if (k == "box") { x = ax + (R() - 0.5f) * (w - 0.4f); z = az + (R() - 0.5f) * (d - 0.4f); }
                    else
                    {
                        float rr = (k == "cyl" ? r - 0.25f : r) * Mathf.Sqrt(R()), aa = R() * Mathf.PI * 2;
                        x = ax + Mathf.Cos(aa) * rr; z = az + Mathf.Sin(aa) * rr;
                    }
                    var up = U.ToU(x, y, z);
                    if (k == "terrain")
                    {
                        // Geländehöhe: nur Treffer auf dem Gelände (Terrain_*), nicht zu steil, nicht in Wasser/Lava
                        int c = Physics.RaycastNonAlloc(new Vector3(up.x, 400f, up.z), Vector3.down, hits, 900f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                        bool ok = false; float best = float.MinValue; Vector3 nor = Vector3.up;
                        for (int h = 0; h < c; h++) if (hits[h].collider.name.StartsWith("Terrain") && hits[h].point.y > best) { best = hits[h].point.y; nor = hits[h].normal; ok = true; }
                        if (!ok || nor.y < 0.8f) { R(); R(); R(); R(); R(); R(); R(); continue; }
                        up.y = best - 0.03f;
                        bool wet = false;
                        foreach (var hv in hz)
                        {
                            var ho = U.Obj(hv);
                            if (x >= U.Num(ho, "minX") && x <= U.Num(ho, "maxX") && z >= U.Num(ho, "minZ") && z <= U.Num(ho, "maxZ") && up.y < U.Num(ho, "level") + 0.1) { wet = true; break; }
                        }
                        if (wet) { R(); R(); R(); R(); R(); R(); R(); continue; }
                    }
                    float hgt = 0.22f + R() * 0.3f + (R() < 0.07f ? 0.25f : 0f);
                    var q = Quaternion.Euler((R() - 0.5f) * 0.35f * Mathf.Rad2Deg, -R() * 360f, (R() - 0.5f) * 0.35f * Mathf.Rad2Deg);
                    var s = new Vector3(0.8f + R() * 0.6f, hgt, 1f);
                    long key = ((long)Mathf.FloorToInt(up.x / CELL) << 32) ^ (uint)Mathf.FloorToInt(up.z / CELL);
                    if (!map.TryGetValue(key, out var l)) map[key] = l = new List<(Vector3, Quaternion, Vector3)>();
                    l.Add((up, q, s)); total++;
                }
            }
            foreach (var l in map.Values)
            {
                var c = new Cell { P = new Vector3[l.Count], R = new Quaternion[l.Count], S = new Vector3[l.Count], M = new Matrix4x4[l.Count] };
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < l.Count; i++) { c.P[i] = l[i].Item1; c.R[i] = l[i].Item2; c.S[i] = l[i].Item3; c.M[i] = Matrix4x4.TRS(c.P[i], c.R[i], c.S[i]); sum += c.P[i]; }
                c.C = sum / l.Count;
                g.cells.Add(c);
            }
            g.Count = total;
            return g;
        }

        void Update()
        {
            var G = LumiGame.Instance;
            var cam = LumiCamera.Main;
            if (G == null || cam == null || blade == null) return;
            float t = G.LevelTime;
            Vector3 cp = cam.transform.position, pl = G.Player ? G.Player.Feet : new Vector3(0, -999, 0);
            float lim = far + CELL * 0.75f;
            foreach (var c in cells)
            {
                if ((c.C - cp).sqrMagnitude > lim * lim) continue;
                bool near = (c.C - pl).sqrMagnitude < (CELL * 0.75f + 2f) * (CELL * 0.75f + 2f);
                // Wind nur in der Nähe neu berechnen (spart CPU), weiter weg bleiben die Halme in der letzten Lage
                bool animate = (c.C - cp).sqrMagnitude < (CELL + 14f) * (CELL + 14f);
                for (int i = 0; animate && i < c.P.Length; i++)
                {
                    Vector3 p = c.P[i];
                    // Wind wie im Vertex-Shader von grass.js (Web-Koordinaten: x gespiegelt)
                    float wx = -p.x, wz = p.z;
                    float w = Mathf.Sin(t * 1.5f + wx * 0.21f + wz * 0.16f) * 0.5f + 0.5f;
                    float dx = 0.20f * (w * 0.85f + 0.15f) + 0.05f * Mathf.Sin(t * 3.7f + wz * 1.1f);
                    float dz = 0.11f * (w * 0.85f + 0.15f) + 0.05f * Mathf.Cos(t * 3.1f + wx * 1.3f);
                    dx = -dx; // zurück nach Unity
                    if (near)
                    {
                        float ex = p.x - pl.x, ez = p.z - pl.z, dl = Mathf.Sqrt(ex * ex + ez * ez);
                        if (dl < 1.3f && Mathf.Abs(p.y - pl.y) < 1.6f)
                        {
                            float push = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1.3f, dl));
                            dx += ex / Mathf.Max(dl, 0.001f) * push * 0.75f; dz += ez / Mathf.Max(dl, 0.001f) * push * 0.75f;
                        }
                    }
                    // Scherung um die Wurzel: Spitze wandert mit dem Wind, sinkt etwas ab
                    var m = Matrix4x4.TRS(p, c.R[i], c.S[i]);
                    var shear = Matrix4x4.identity;
                    shear.m01 = dx; shear.m21 = dz; shear.m11 = 1f - Mathf.Sqrt(dx * dx + dz * dz) * 0.35f;
                    c.M[i] = Matrix4x4.Translate(p) * shear * Matrix4x4.Translate(-p) * m;
                }
                for (int s0 = 0; s0 < c.M.Length; s0 += 1023) Graphics.RenderMeshInstanced(rp, blade, 0, c.M, Mathf.Min(1023, c.M.Length - s0), s0);
            }
        }
    }

    // ---------------- Wellen auf Wasser/Lava ----------------
    public class LumiWaves : MonoBehaviour
    {
        Mesh mesh; Vector3[] basev, v; bool lava; Material m; Color emis; float ph;

        public static void Make(GameObject g, float w, float d, bool lava, Color c, float emissive)
        {
            var mf = g.GetComponent<MeshFilter>(); if (!mf) return;
            int nx = Mathf.Clamp(Mathf.CeilToInt(w / 2.5f), 2, 64), nz = Mathf.Clamp(Mathf.CeilToInt(d / 2.5f), 2, 64);
            var mesh = new Mesh { name = "Wellen" };
            var verts = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[verts.Length]; var tri = new int[nx * nz * 6];
            for (int j = 0, k = 0; j <= nz; j++) for (int i = 0; i <= nx; i++, k++)
                {
                    verts[k] = new Vector3((i / (float)nx - 0.5f) * w, 0, (j / (float)nz - 0.5f) * d);
                    uv[k] = new Vector2(verts[k].x / 6f, verts[k].z / 6f);
                }
            for (int j = 0, t = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, cc = a + nx + 1, dd = cc + 1;
                    tri[t++] = a; tri[t++] = cc; tri[t++] = b; tri[t++] = b; tri[t++] = cc; tri[t++] = dd;
                }
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            g.transform.localScale = Vector3.one;
            var wv = g.AddComponent<LumiWaves>();
            wv.mesh = mesh; wv.basev = verts; wv.v = (Vector3[])verts.Clone(); wv.lava = lava;
            var r = g.GetComponent<Renderer>(); wv.m = r ? r.material : null; wv.emis = c * emissive; wv.ph = Random.value * 10f;
            // Wasser: helles Glitzermuster als Grundfarbe, das langsam wandert (world.js seaTex/flow)
            if (wv.m && wv.m.HasProperty("_BaseColorMap")) { wv.m.SetTexture("_BaseColorMap", Pattern(c, lava)); wv.m.SetTextureScale("_BaseColorMap", Vector2.one); }
            if (wv.m && wv.m.HasProperty("_BaseColor")) wv.m.SetColor("_BaseColor", Color.white);
        }

        static Texture2D Pattern(Color c, bool lava)
        {
            int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n * Mathf.PI * 2, vv = y / (float)n * Mathf.PI * 2;
                    float f = Mathf.Sin(u * 2 + Mathf.Sin(vv * 3) * 1.3f) * Mathf.Sin(vv * 2 + Mathf.Sin(u * 3) * 1.1f);
                    float k = Mathf.Pow(Mathf.Abs(f), lava ? 0.6f : 3f);
                    var col = lava ? Color.Lerp(c * 0.45f, Color.Lerp(c, new Color(1f, 0.85f, 0.3f), 0.5f), k) : Color.Lerp(c, Color.Lerp(c, Color.white, 0.55f), k);
                    col.a = 1f; t.SetPixel(x, y, col);
                }
            t.Apply(true); return t;
        }

        void Update()
        {
            var G = LumiGame.Instance;
            if (G == null || G.Paused || mesh == null) return;
            float t = G.LevelTime + ph;
            float amp = lava ? 0.12f : 0.08f, sp = lava ? 0.6f : 1.6f;
            for (int i = 0; i < v.Length; i++)
            {
                var b = basev[i];
                v[i].y = (Mathf.Sin(b.x * 0.35f + t * sp) + Mathf.Sin(b.z * 0.45f - t * sp * 0.8f) * 0.7f) * amp;
            }
            mesh.vertices = v; mesh.RecalculateNormals();
            if (m)
            {
                if (m.HasProperty("_BaseColorMap")) m.SetTextureOffset("_BaseColorMap", new Vector2(t * (lava ? 0.012f : 0.02f), t * (lava ? 0.004f : 0.011f)));
                if (lava && m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", emis * (0.75f + 0.25f * Mathf.Sin(t * 1.3f)));
            }
        }
    }
}
