// Alle Spielobjekte, die LumiGame aus den Level-Daten erzeugt. Verhalten nach src/world.js (gleiche Zeiten, Radien, Formeln).
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    [DefaultExecutionOrder(-50)]
    public abstract class LumiActor : MonoBehaviour
    {
        protected static LumiPlayer P => LumiGame.Instance ? LumiGame.Instance.Player : null;
        protected static LumiGame G => LumiGame.Instance;
        protected static float T => LumiGame.Instance ? LumiGame.Instance.LevelTime : Time.time;
        protected static bool Frozen => LumiGame.Instance == null || LumiGame.Instance.Paused;

        public static T Spawn<T>(string name, Transform parent, Vector3 pos) where T : LumiActor
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            return g.AddComponent<T>();
        }

        // Modell aus Resources oder Grundform als Kind
        protected GameObject Visual(string model, PrimitiveType fallback, Vector3 size, Color color, Vector3 fallbackOffset)
        {
            var m = model != null ? U.Model(model, transform) : null;
            return m != null ? m : U.Shape(fallback, transform, fallbackOffset, size, color);
        }
    }

    // ---------------- Sammelobjekte ----------------
    public enum PickupType { Spark, Heart, Moon, Key, Goal }

    public class LumiPickup : LumiActor
    {
        public PickupType Type;
        public string Id;
        Vector3 home; float ph, radius = 1f; bool taken; Transform vis;

        public void Setup(PickupType t, string id)
        {
            Type = t; Id = id; home = transform.position; ph = Random.value * 6f;
            GameObject v;
            switch (t)
            {
                case PickupType.Spark: v = Visual("Models/Spark", PrimitiveType.Sphere, Vector3.one * 0.4f, new Color(1f, 0.85f, 0.2f), Vector3.zero); radius = 1f; U.Tint(v, new Color(1f, 0.85f, 0.2f), 2f); break;
                case PickupType.Heart: v = Visual("Models/Heart", PrimitiveType.Sphere, Vector3.one * 0.6f, new Color(1f, 0.25f, 0.4f), Vector3.zero); radius = 1.1f; break;
                case PickupType.Moon: v = Visual("Models/Moonstone", PrimitiveType.Sphere, Vector3.one * 0.7f, new Color(0.5f, 0.7f, 1f), Vector3.zero); radius = 1.4f; break;
                case PickupType.Key: v = Visual("Models/Key", PrimitiveType.Cube, new Vector3(0.3f, 0.6f, 0.2f), new Color(1f, 0.8f, 0.2f), Vector3.zero); radius = 1.3f; break;
                default: v = Visual("Models/Shard", PrimitiveType.Capsule, new Vector3(0.8f, 1.2f, 0.8f), new Color(0.8f, 0.9f, 1f), Vector3.zero); radius = 1.7f; break;
            }
            vis = v.transform;
            if (t != PickupType.Spark && t != PickupType.Heart)
            {
                var l = new GameObject("Licht").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.range = 6f; l.intensity = t == PickupType.Goal ? 8000f : 3000f; // HDRP: Lumen
                l.color = t == PickupType.Key ? new Color(1f, 0.8f, 0.3f) : new Color(0.6f, 0.75f, 1f);
                l.shadows = LightShadows.None;
            }
        }

        void Update()
        {
            if (taken || Frozen) return;
            if (Type != PickupType.Spark) vis.Rotate(0, (Type == PickupType.Key ? 143f : 115f) * Time.deltaTime, 0);
            transform.position = home + Vector3.up * Mathf.Sin(T * 2f + ph) * 0.13f;
            var p = P;
            if (p && Vector3.Distance(p.Center, transform.position) < radius)
            {
                taken = true;
                G.Collect(this);
                Destroy(gameObject);
            }
        }
    }

    public class LumiCheckpoint : LumiActor
    {
        public float Yaw; public bool Active;
        Light lamp;

        void Start()
        {
            if (U.Model("Models/Checkpoint", transform) == null) U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.8f, 0), new Vector3(0.25f, 1.6f, 0.25f), new Color(0.6f, 0.55f, 0.7f));
            lamp = new GameObject("Lampe").AddComponent<Light>();
            lamp.transform.SetParent(transform, false); lamp.transform.localPosition = Vector3.up * 1.7f;
            lamp.type = LightType.Point; lamp.range = 7f; lamp.intensity = 0f; lamp.color = new Color(1f, 0.65f, 0.25f); lamp.shadows = LightShadows.None;
        }

        void Update()
        {
            if (lamp) lamp.intensity = Mathf.Lerp(lamp.intensity, Active ? 5000f : 0f, 1f - Mathf.Exp(-4f * Time.deltaTime));
            var p = P;
            if (p && !Active)
            {
                Vector3 d = p.Feet - transform.position;
                if (new Vector2(d.x, d.z).magnitude < 1.5f && Mathf.Abs(d.y) < 2.5f) G.ReachCheckpoint(this);
            }
        }
    }

    // Röhre (Herausforderungen/Bonus) oder Tor (Boss). Die Röhre selbst gehört zur importierten Szenerie.
    public class LumiPortal : LumiActor
    {
        public string TargetType = "kingdom"; public int TargetIndex; public string Title = ""; public bool Locked, Pipe = true;
        public float Radius = 2.9f, Top = 1.6f;
        Transform swirl;

        public void Setup(string type, int idx, string title, bool locked, bool pipe, float top)
        {
            TargetType = type; TargetIndex = idx; Title = title; Locked = locked; Pipe = pipe; Top = top;
            Radius = pipe ? 2.9f : 2.6f;
            Refresh();
        }

        public void Refresh()
        {
            if (swirl) Destroy(swirl.gameObject);
            Color c = Locked ? new Color(0.3f, 0.3f, 0.35f) : TargetType == "bonus" ? new Color(1f, 0.82f, 0.25f) : new Color(0.44f, 0.91f, 0.85f);
            var s = U.Shape(PrimitiveType.Cylinder, transform, Pipe ? new Vector3(0, Top, 0) : new Vector3(0, 1.7f, 0), Pipe ? new Vector3(2.2f, 0.03f, 2.2f) : new Vector3(3f, 0.03f, 3f), c);
            U.Tint(s, c, Locked ? 0f : 3f);
            if (!Pipe) s.transform.localRotation = Quaternion.Euler(90, 0, 0);
            swirl = s.transform;
        }

        public string Label => Locked ? Title + "  (" + LumiText.T("u.lockedTag") + ")" : Title;
        public Vector3 LabelPos => transform.position + Vector3.up * ((Pipe ? Top : 0f) + 3f);

        void Update() { if (Pipe && swirl) swirl.Rotate(0, 86f * Time.deltaTime, 0, Space.Self); }
    }

    // ---------------- Plattformen ----------------
    public class LumiPlatform : LumiActor
    {
        protected GameObject vis;
        public void Shape(bool cyl, float r, float w, float d, float h, Color c)
        {
            vis = U.Shape(cyl ? PrimitiveType.Cylinder : PrimitiveType.Cube, transform, Vector3.zero, cyl ? new Vector3(2 * r, h, 2 * r) : new Vector3(w, h, d), c, true);
        }
    }

    public class LumiMover : LumiPlatform
    {
        public Vector3 From, To; public float Period = 5f, Phase;
        public bool Circle; public Vector3 CircleCenter; public float CircleR, CircleSpeed = 1f, Angle;

        void Update()
        {
            if (Frozen) return;
            Phase += Time.deltaTime;
            if (Circle)
            {
                // Spiel: (cx + cos a·R, cz + sin a·R) → X gespiegelt
                Angle += Time.deltaTime * CircleSpeed;
                transform.position = CircleCenter + new Vector3(-Mathf.Cos(Angle) * CircleR, 0, Mathf.Sin(Angle) * CircleR);
            }
            else
            {
                float t = (1f - Mathf.Cos(Phase / Mathf.Max(0.01f, Period) * Mathf.PI * 2f)) / 2f;
                transform.position = Vector3.Lerp(From, To, t);
            }
        }
    }

    public class LumiCrumble : LumiPlatform
    {
        public Vector3 Home; int state; float t, vy, grow = 1f; Collider col;

        void Start() { col = GetComponentInChildren<Collider>(); }

        void Update()
        {
            if (Frozen) return;
            var p = P;
            if (state == 0 && p && p.Grounded && p.Ground == col) { state = 1; t = 0f; }
            if (state == 1)
            {
                t += Time.deltaTime;
                transform.position = Home + new Vector3(Random.Range(-0.06f, 0.06f), 0, Random.Range(-0.06f, 0.06f));
                if (t > 0.55f) { state = 2; t = 0f; vy = 0f; if (col) col.enabled = false; LumiGame.Sfx("crumble"); }
            }
            else if (state == 2)
            {
                t += Time.deltaTime; vy -= 30f * Time.deltaTime;
                transform.position += Vector3.up * vy * Time.deltaTime;
                transform.Rotate(0.8f * Mathf.Rad2Deg * Time.deltaTime, 0, 0);
                if (t > 3.2f) { state = 0; transform.SetPositionAndRotation(Home, Quaternion.identity); if (col) col.enabled = true; grow = 0.01f; }
            }
            if (grow < 1f) { grow = Mathf.Min(1f, grow + Time.deltaTime * 3f); transform.localScale = Vector3.one * grow; }
        }
    }

    public class LumiBlink : LumiPlatform
    {
        public int Group; public float Period = 4f; public Color Col;
        Collider col; Renderer rend; Vector3 baseScale; bool lastWarn, lastOn = true;

        void Start() { col = GetComponentInChildren<Collider>(); rend = GetComponentInChildren<Renderer>(); if (vis) baseScale = vis.transform.localScale; }

        void Update()
        {
            float per = Mathf.Max(0.1f, Period);
            float t = Mathf.Repeat(T + Group * per / 2f, per) / per;
            bool on = t < 0.5f, warn = t > 0.38f && t < 0.5f;
            if (col) col.enabled = on;
            if (vis) vis.transform.localScale = new Vector3(baseScale.x, on ? baseScale.y : 0.3f * baseScale.y, baseScale.z);
            if (rend) rend.enabled = on || Mathf.Repeat(T, 0.5f) < 0.12f;
            bool flash = warn && Mathf.Sin(T * 40f) > 0;
            if (rend && (flash != lastWarn || on != lastOn)) { U.Tint(rend.gameObject, flash ? Color.white : Col, 0.35f); lastWarn = flash; lastOn = on; }
        }
    }

    public class LumiGhost : LumiPlatform
    {
        Renderer rend;
        void Start() { rend = GetComponentInChildren<Renderer>(); }
        void Update()
        {
            // unsichtbare Plattform: nur in Lumis Nähe sichtbar (Kollision immer da)
            var p = P;
            if (rend) rend.enabled = p && Vector3.Distance(p.Feet, transform.position) < 6f;
        }
    }

    public class LumiBouncer : LumiActor
    {
        public float Strength = 23f; float wobble; Transform vis; Vector3 baseScale;

        void Start()
        {
            var m = U.Model("Models/Bouncer", transform);
            if (m == null) m = U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.36f, 0), new Vector3(1.9f, 0.72f, 1.9f), new Color(1f, 0.48f, 0.72f));
            vis = m.transform; baseScale = vis.localScale;
            // Kollision wie im Spiel: Zylinder r 0,95, Höhe 0,72
            var c = U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.36f, 0), new Vector3(1.9f, 0.72f, 1.9f), Color.white, true);
            c.GetComponent<Renderer>().enabled = false;
        }

        public void Boing() { wobble = 0.4f; }

        void Update()
        {
            if (wobble > 0f) wobble -= Time.deltaTime;
            float k = wobble > 0f ? Mathf.Sin(wobble * 30f) * wobble * 1.2f : 0f;
            if (vis) vis.localScale = Vector3.Scale(baseScale, new Vector3(1 + k * 0.3f, 1 - k * 0.6f, 1 + k * 0.3f));
        }
    }

    // ---------------- Gefahren & Helfer ----------------
    public class LumiUpdraft : LumiActor
    {
        public float R = 2f, Y0, Y1 = 10f, Strength = 55f;
        void Start()
        {
            var ring = U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.05f, 0), new Vector3(2 * R, 0.03f, 2 * R), new Color(0.8f, 0.95f, 1f));
            U.Tint(ring, new Color(0.8f, 0.95f, 1f), 1.5f);
        }
        void Update()
        {
            var p = P; if (!p || Frozen) return;
            Vector3 f = p.Feet;
            if (new Vector2(f.x - transform.position.x, f.z - transform.position.z).magnitude < R && f.y > Y0 - 1f && f.y < Y1) p.AddUpdraft(Strength, Time.deltaTime);
        }
    }

    public class LumiGeyser : LumiActor
    {
        public float Phase, Period = 4f;
        GameObject jet; Transform pad;

        void Start()
        {
            pad = U.Shape(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(2.4f, 0.1f, 2.4f), new Color(0.25f, 0.15f, 0.12f)).transform;
            jet = U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 3f, 0), new Vector3(1.8f, 6f, 1.8f), new Color(1f, 0.55f, 0.1f));
            U.Tint(jet, new Color(1f, 0.55f, 0.1f), 4f);
        }

        void Update()
        {
            float per = Mathf.Max(2f, Period), t = Mathf.Repeat(T + Phase, per);
            bool erupt = t >= per - 1.2f, warn = !erupt && t >= per - 1.9f;
            jet.SetActive(erupt);
            pad.localScale = new Vector3(2.4f, (warn ? 0.1f + Mathf.Abs(Mathf.Sin(T * 30f)) * 0.08f : 0.1f) / 2f, 2.4f);
            if (!erupt) return;
            jet.transform.localScale = new Vector3(1.8f + Mathf.Sin(T * 30f) * 0.18f, 3f, 1.8f + Mathf.Cos(T * 30f) * 0.18f);
            var p = P;
            if (p)
            {
                Vector3 f = p.Feet, o = transform.position;
                if (new Vector2(f.x - o.x, f.z - o.z).magnitude < 1.1f && f.y < o.y + 6f && f.y > o.y - 1f) p.Hurt(o);
            }
        }
    }

    public class LumiFirebar : LumiActor
    {
        public float Len = 4f, Speed = 1.4f; public int Balls = 5;
        readonly List<Transform> balls = new List<Transform>();

        public void Setup(float len, float speed, int n, Color c)
        {
            Len = len; Speed = speed; Balls = n;
            U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, -0.4f, 0), new Vector3(0.6f, 0.8f, 0.6f), new Color(0.29f, 0.23f, 0.37f), true);
            for (int i = 0; i < n; i++)
            {
                var b = U.Shape(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * 0.64f, c);
                U.Tint(b, c, 4f);
                balls.Add(b.transform);
            }
            var l = new GameObject("Glut").AddComponent<Light>();
            l.transform.SetParent(transform, false); l.type = LightType.Point; l.range = len + 3f; l.intensity = 2500f; l.color = c; l.shadows = LightShadows.None;
        }

        void Update()
        {
            // Spiel: Kugel i bei (d·cos θ, 0, −d·sin θ) mit θ = t·speed → X gespiegelt
            float th = T * Speed;
            var p = P;
            for (int i = 0; i < balls.Count; i++)
            {
                float d = (i + 0.6f) * Len / Balls;
                balls[i].localPosition = new Vector3(-d * Mathf.Cos(th), 0, -d * Mathf.Sin(th));
                if (p && Vector3.Distance(balls[i].position, p.Center) < 0.32f + 0.55f) p.Hurt(balls[i].position);
            }
        }
    }

    public class LumiHazard : LumiActor
    {
        public Rect Area; public float Level;

        public void Setup(float minX, float maxX, float minZ, float maxZ, float level, string style)
        {
            Vector3 a = U.ToU(minX, level, minZ), b = U.ToU(maxX, level, maxZ);
            Area = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            Level = level;
            transform.position = new Vector3(Area.center.x, level, Area.center.y);
            Color c = new Color(0.15f, 0.45f, 0.85f); float e = 0f;
            switch (style)
            {
                case "lava": c = new Color(1f, 0.35f, 0.08f); e = 6f; break;
                case "crystal": c = new Color(0.35f, 0.75f, 1f); break;
                case "desert": c = new Color(0.75f, 0.6f, 0.35f); break;
                case "fog": c = new Color(0.4f, 0.3f, 0.65f); break;
                case "sky": c = new Color(0.95f, 0.95f, 1f); break;
                case "snow": case "ice": c = new Color(0.6f, 0.8f, 0.95f); break;
            }
            var g = U.Shape(PrimitiveType.Plane, transform, Vector3.zero, new Vector3(Area.width / 10f, 1f, Area.height / 10f), c);
            var r = g.GetComponent<Renderer>();
            if (r.material.HasProperty("_Smoothness")) r.material.SetFloat("_Smoothness", style == "lava" ? 0.3f : 0.95f);
            if (e > 0f) U.Tint(g, c, e);
        }

        public bool Kills(Vector3 feet) => Area.Contains(new Vector2(feet.x, feet.z)) && feet.y < Level - 0.2f;
    }

    // ---------------- Gegner ----------------
    public class LumiEnemy : LumiActor
    {
        public string Type = "nebling"; public Vector3 Home;
        public float Range = 3f, Speed = 2.2f, Radius = 0.62f, Height = 1.15f;
        public bool AxisX = true, Chase, Alive = true, Stompable = true;
        float t, dying;

        public void Setup(string type, string model, float range, bool axisX, float speed, bool chase)
        {
            Type = type; Range = range; AxisX = axisX; Speed = speed; Chase = chase;
            Radius = type == "flatterling" ? 0.55f : 0.62f; Height = type == "flatterling" ? 0.9f : 1.15f;
            Stompable = type != "dornling";
            Home = transform.position + (type == "flatterling" ? Vector3.up * 1.8f : Vector3.zero);
            transform.position = Home; t = Random.value * 10f;
            Visual(model, PrimitiveType.Sphere, new Vector3(Radius * 2, Height, Radius * 2), type == "dornling" ? new Color(0.5f, 0.3f, 0.6f) : new Color(0.55f, 0.45f, 0.8f), new Vector3(0, Height / 2f, 0));
        }

        public void Defeat()
        {
            if (!Alive) return;
            Alive = false; dying = 0.4f;
            LumiGame.Sfx("stomp");
            G.SpawnSparks(transform.position, 1);
        }

        void Update()
        {
            if (Frozen) return;
            if (!Alive)
            {
                dying -= Time.deltaTime;
                transform.localScale = Vector3.one * Mathf.Max(0.01f, dying / 0.4f);
                if (dying <= 0f) Destroy(gameObject);
                return;
            }
            t += Time.deltaTime;
            var p = P;
            Vector3 pos = transform.position, goal;
            if (Chase && p && Vector3.Distance(new Vector3(p.Feet.x, Home.y, p.Feet.z), Home) < Range * 2f + 6f && Mathf.Abs(p.Feet.y - Home.y) < 3f)
            {
                Vector3 d = Vector3.ClampMagnitude(new Vector3(p.Feet.x - Home.x, 0, p.Feet.z - Home.z), Range * 2f);
                goal = Home + d;
                pos = Vector3.MoveTowards(pos, new Vector3(goal.x, pos.y, goal.z), Speed * 1.3f * Time.deltaTime);
            }
            else
            {
                float off = Mathf.Sin(t * Speed / Mathf.Max(0.1f, Range)) * Range;
                goal = Home + (AxisX ? new Vector3(-off, 0, 0) : new Vector3(0, 0, off));
                pos = Vector3.MoveTowards(pos, new Vector3(goal.x, pos.y, goal.z), Speed * 1.5f * Time.deltaTime);
            }
            if (Type == "flatterling") pos.y = Home.y + Mathf.Sin(t * 3f) * 0.25f;
            Vector3 mv = pos - transform.position; mv.y = 0;
            transform.position = pos;
            if (mv.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(mv);

            if (!p) return;
            Vector3 f = p.Feet;
            if (new Vector2(f.x - pos.x, f.z - pos.z).magnitude < Radius + 0.4f && f.y < pos.y + Height + 0.1f && f.y + LumiPlayer.H > pos.y)
            {
                bool fromAbove = p.Velocity.y < 0f && f.y > pos.y + Height * 0.5f;
                if (fromAbove && Stompable) { Defeat(); p.Bounce(12f); }
                else if (p.Spinning && Stompable) Defeat();
                else p.Hurt(pos);
            }
        }
    }

    public class LumiCrate : LumiActor
    {
        public int Sparks = 3; public string MoonId; public bool Broken;

        void Start()
        {
            if (U.Model("Models/Crate", transform) == null) U.Shape(PrimitiveType.Cube, transform, new Vector3(0, 0.5f, 0), Vector3.one, new Color(0.75f, 0.5f, 0.28f));
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.5f, 0); box.size = Vector3.one * 1.1f;
        }

        public void Smash()
        {
            if (Broken) return;
            Broken = true;
            LumiGame.Sfx("crate");
            G.SpawnSparks(transform.position, Sparks);
            if (!string.IsNullOrEmpty(MoonId)) G.SpawnMoon(transform.position + Vector3.up * 1.5f, MoonId);
            Destroy(gameObject);
        }
    }

    public class LumiPoundSpot : LumiActor
    {
        public string Id; public bool Done; Transform disc;
        void Start()
        {
            var g = U.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.05f, 0), new Vector3(2.6f, 0.04f, 2.6f), new Color(1f, 0.85f, 0.3f));
            U.Tint(g, new Color(1f, 0.85f, 0.3f), 1.5f);
            disc = g.transform;
        }
        void Update() { if (disc) { float k = 1f + Mathf.Sin(T * 4f) * 0.06f; disc.localScale = new Vector3(2.6f * k, 0.02f, 2.6f * k); } }
    }

    public class LumiNpc : LumiActor
    {
        public string Kind; public int Quest = -1; public string Text = "";
        Transform vis; bool model;

        public void Setup(string kind, int quest, string text, string modelPath)
        {
            Kind = kind; Quest = quest; Text = text;
            var m = U.Model(modelPath, transform);
            model = m != null;
            if (!model) m = U.Shape(PrimitiveType.Capsule, transform, new Vector3(0, 0.75f, 0), new Vector3(0.7f, 1.5f, 0.7f),
                kind == "shop" ? new Color(1f, 0.7f, 0.3f) : kind == "lost" ? new Color(0.6f, 0.8f, 1f) : new Color(0.75f, 1f, 0.6f));
            vis = m.transform;
            var c = gameObject.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, 0.75f, 0); c.height = 1.5f; c.radius = 0.4f;
        }

        public string Label => Kind == "quest" ? "!" : Kind == "shop" ? LumiText.T("u.shop") : "?";
        public Vector3 LabelPos => transform.position + Vector3.up * 2.3f;

        void Update() { if (vis) vis.localPosition = new Vector3(0, (model ? 0f : 0.75f) + Mathf.Abs(Mathf.Sin(T * 3f)) * 0.08f, 0); }
    }

    // Boss (Phase 1: verfolgt Lumi, Treffer durch Stampfen/Drehung/Draufspringen; die echten Angriffs-Muster folgen)
    public class LumiBoss : LumiActor
    {
        public string Type; public Vector3 Center; public float ArenaR = 18f; public int Hp = 3, MaxHp = 3; public bool Alive = true;
        float t, hitCd, dying, radius = 1.5f;

        public void Setup(string type, string model, float arenaR, int hp)
        {
            Type = type; ArenaR = arenaR; Hp = MaxHp = Mathf.Max(1, hp); Center = transform.position;
            var m = Visual(model, PrimitiveType.Sphere, Vector3.one * 4f, new Color(0.6f, 0.3f, 0.5f), new Vector3(0, 2f, 0));
            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); radius = Mathf.Max(1.5f, b.extents.magnitude * 0.55f); }
        }

        public bool TryHit()
        {
            if (!Alive || hitCd > 0f) return false;
            Hp--; hitCd = 1.2f;
            LumiGame.Sfx("bosshit");
            G.Toast(LumiText.T("u.hit", "n", MaxHp - Hp, "m", MaxHp), 1.5f);
            if (Hp <= 0) { Alive = false; dying = 2.5f; }
            return true;
        }

        void Update()
        {
            if (Frozen) return;
            t += Time.deltaTime;
            if (hitCd > 0f) hitCd -= Time.deltaTime;
            if (!Alive)
            {
                dying -= Time.deltaTime;
                transform.localScale = Vector3.one * Mathf.Max(0.01f, dying / 2.5f);
                transform.Rotate(0, (240f + (2.5f - dying) * 300f) * Time.deltaTime, 0);
                if (dying <= 0f) { G.BossDefeated(this); Destroy(gameObject); }
                return;
            }
            var p = P;
            float orbit = ArenaR * 0.45f;
            Vector3 goal = Center + new Vector3(Mathf.Cos(t * 0.4f) * orbit, 0, Mathf.Sin(t * 0.4f) * orbit);
            if (p && Mathf.Repeat(t, 8f) > 5f) goal = new Vector3(p.Feet.x, Center.y, p.Feet.z);
            Vector3 pos = Vector3.MoveTowards(transform.position, goal, (hitCd > 0f ? 1.5f : 4.2f) * Time.deltaTime);
            pos.y = Center.y + Mathf.Abs(Mathf.Sin(t * 2f)) * 0.4f;
            transform.position = pos;
            if (!p) return;
            Vector3 look = p.Feet - pos; look.y = 0;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            Vector3 f = p.Feet;
            if (new Vector2(f.x - pos.x, f.z - pos.z).magnitude < radius + 0.4f && f.y < pos.y + radius * 1.6f)
            {
                bool fromAbove = p.Velocity.y < 0f && f.y > pos.y + radius * 0.8f;
                if (fromAbove) { TryHit(); p.Bounce(16f); }
                else if (hitCd <= 0f) p.Hurt(pos);
            }
        }
    }
}
