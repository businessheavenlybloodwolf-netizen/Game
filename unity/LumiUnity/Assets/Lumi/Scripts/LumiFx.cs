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

        // ---------------- Partikel ----------------
        /// Funken-/Staubwolke (Platzhalter bis zum Partikel-Punkt der Liste)
        public static void Burst(Vector3 pos, Color color, int count) { }
    }
}
