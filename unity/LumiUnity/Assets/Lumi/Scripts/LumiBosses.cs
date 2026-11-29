// Die acht Bosse von Lumeria – 1:1 nach src/boss.js (Zustände, Zeiten, Formeln, Hitbox-Zonen).
// Modelle: Hauptteil + bewegliche Teile aus dem Export (Levels/<Level>_Boss, _Boss_<teil>, Ruhelage in data.boss.parts).
// Koordinaten: alles wird direkt in Unity-Weltkoordinaten gerechnet; Teil-Drehungen wie im Web als Euler XYZ (gespiegelt).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public struct BossZone
    {
        public Vector3 C; public float R, Ry; public bool Cap; public Vector3 A, B; public string Mode; public object Tag;
        public static BossZone Ell(Vector3 c, float r, float ry = -1f) => new BossZone { C = c, R = r, Ry = ry < 0 ? r : ry };
        public static BossZone Capsule(Vector3 a, Vector3 b, float r) => new BossZone { Cap = true, A = a, B = b, R = r, Ry = r, C = (a + b) * 0.5f };
        public static BossZone Weak(string mode, Vector3 c, float r, float ry = -1f, object tag = null) => new BossZone { Mode = mode, C = c, R = r, Ry = ry < 0 ? r : ry, Tag = tag };
    }

    // ======================================================================
    public abstract class LumiBossBase : LumiActor
    {
        protected const float PLAYER_R = 0.35f, HURT_FORGIVE = 0.92f, STOMP_EXTRA = 0.12f, STOMP_CAP = 0.35f;
        protected static readonly float[] SAMPLE_H = { 0.25f, 0.65f, 1.05f };

        public string Type, Name;
        public Vector3 Center; public float Top, ArenaR = 14f, Speed = 1f;
        public int Hp = 3, MaxHp = 3; public bool Final;
        public bool Alive => state != "dying" && state != "dead";
        public bool Active => state != "wait" && state != "dead" && state != "dying";
        public int Phase => MaxHp - Hp + 1;
        /// Auftritt läuft (für die Kino-Einstellung der Kamera), Zeit seit Beginn
        public bool InIntro => state == "intro";
        public float StateTime => t;
        public Vector3 ModelPos => model ? model.position : transform.position;

        protected string state = "wait";
        protected float t, time, flash, hitCd;
        protected Transform model;                  // „this.model“ im Web
        protected readonly List<BossZone> hz = new List<BossZone>(), wz = new List<BossZone>();
        readonly List<Func<float, bool>> effects = new List<Func<float, bool>>();
        protected readonly List<Solid> solids = new List<Solid>();
        protected string levelKey;
        readonly List<Renderer> flashR = new List<Renderer>();

        // ---------- Teile ----------
        protected class Part { public Transform T; public Vector3 RestPos, RestScale, Euler; public float R; }
        protected readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
        protected Part P_(string n) => parts.TryGetValue(n, out var p) ? p : null;

        public static LumiBossBase Create(Transform level, Dictionary<string, object> bo, string levelKey, int world)
        {
            string type = U.Str(bo, "type", "final");
            Vector3 c = U.Vec(U.Get(bo, "center"));
            var g = new GameObject("Boss");
            g.transform.SetParent(level, false);
            g.transform.position = c;
            LumiBossBase b;
            switch (type)
            {
                case "bulb": b = g.AddComponent<BulbBoss>(); break;
                case "beast": b = g.AddComponent<BeastBoss>(); break;
                case "ship": b = g.AddComponent<ShipBoss>(); break;
                case "golem": b = g.AddComponent<GolemBoss>(); break;
                case "frost": b = g.AddComponent<FrostBoss>(); break;
                case "worm": b = g.AddComponent<WormBoss>(); break;
                case "squid": b = g.AddComponent<SquidBoss>(); break;
                default: b = g.AddComponent<FinalBoss>(); break;
            }
            b.Type = type; b.levelKey = levelKey; b.Center = c; b.Top = c.y;
            b.ArenaR = (float)U.Num(bo, "arenaR", 14);
            b.Hp = b.MaxHp = Mathf.Max(1, (int)U.Num(bo, "hp", 3));
            b.Speed = (float)U.Num(bo, "speed", DefaultSpeed(type));
            b.Final = U.Bool(bo, "final", type == "final");
            b.Name = LumiText.BossName(world);
            b.BuildModel(U.Arr(bo, "parts"));
            b.Init();
            return b;
        }

        static float DefaultSpeed(string t) { switch (t) { case "bulb": return 0.8f; case "beast": return 0.95f; case "golem": return 1.1f; case "frost": return 1.15f; case "worm": return 1.2f; case "squid": return 1.25f; case "final": return 1.35f; default: return 1f; } }

        void BuildModel(List<object> meta)
        {
            model = new GameObject("Modell").transform;
            model.SetParent(transform, false);
            var main = U.Model($"Levels/{levelKey}_Boss", model);
            if (!main && meta.Count == 0) U.Shape(PrimitiveType.Sphere, model, new Vector3(0, 2f, 0), Vector3.one * 4f, new Color(0.6f, 0.3f, 0.5f));
            // erst alle Teile anlegen, dann Eltern setzen (Reihenfolge im Export: Eltern vor Kindern nicht garantiert)
            var objs = new List<(Part, string, Dictionary<string, object>)>();
            foreach (var v in meta)
            {
                var o = U.Obj(v); string n = U.Str(o, "name");
                var tr = new GameObject("Teil_" + n).transform;
                var part = new Part { T = tr, R = (float)U.Num(o, "r", 0) };
                parts[n] = part;
                if (U.Bool(o, "mesh", true)) U.Model($"Levels/{levelKey}_Boss_{n}", tr);
                objs.Add((part, U.Str(o, "parent", "root"), o));
            }
            foreach (var (part, parent, o) in objs)
            {
                part.T.SetParent(parent != "root" && parts.TryGetValue(parent, out var pp) ? pp.T : model, false);
                var p = U.Arr(o, "p"); var q = U.Arr(o, "q"); var s = U.Arr(o, "s");
                part.RestPos = p.Count == 3 ? new Vector3(-(float)U.D(p[0]), (float)U.D(p[1]), (float)U.D(p[2])) : Vector3.zero;
                var qw = q.Count == 4 ? new Quaternion((float)U.D(q[0]), (float)U.D(q[1]), (float)U.D(q[2]), (float)U.D(q[3])) : Quaternion.identity;
                part.Euler = EulerFromWeb(qw);
                part.RestScale = s.Count == 3 ? new Vector3((float)U.D(s[0]), (float)U.D(s[1]), (float)U.D(s[2])) : Vector3.one;
                part.T.localPosition = part.RestPos;
                part.T.localRotation = Mirror(qw);
                part.T.localScale = part.RestScale;
            }
            foreach (var r in GetComponentsInChildren<Renderer>()) flashR.Add(r);
        }

        // ---------- Web-Drehungen (three.js Euler XYZ, rechtshändig) → Unity (X gespiegelt) ----------
        public static Quaternion WebQuat(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        public static Quaternion Mirror(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
        static Vector3 EulerFromWeb(Quaternion q)
        {
            // three.js Euler.setFromQuaternion(q, 'XYZ')
            float x2 = q.x + q.x, y2 = q.y + q.y, z2 = q.z + q.z, xx = q.x * x2, xy = q.x * y2, xz = q.x * z2, yy = q.y * y2, yz = q.y * z2, zz = q.z * z2, wx = q.w * x2, wy = q.w * y2, wz = q.w * z2;
            float m11 = 1 - (yy + zz), m12 = xy - wz, m13 = xz + wy, m22 = 1 - (xx + zz), m23 = yz - wx, m32 = yz + wx, m33 = 1 - (xx + yy);
            float ey = Mathf.Asin(Mathf.Clamp(m13, -1, 1)), ex, ez;
            if (Mathf.Abs(m13) < 0.9999999f) { ex = Mathf.Atan2(-m23, m33); ez = Mathf.Atan2(-m12, m11); } else { ex = Mathf.Atan2(m32, m22); ez = 0; }
            return new Vector3(ex, ey, ez);
        }
        /// wie u.teil.rotation.x/y/z = … im Web (nicht gesetzte Achsen behalten ihren Wert)
        protected void Rot(Part p, float? x = null, float? y = null, float? z = null)
        {
            if (p == null) return;
            if (x.HasValue) p.Euler.x = x.Value; if (y.HasValue) p.Euler.y = y.Value; if (z.HasValue) p.Euler.z = z.Value;
            p.T.localRotation = Mirror(WebQuat(p.Euler.x, p.Euler.y, p.Euler.z));
        }
        protected void SetRootRot(Transform tr, float yawDeg, float webX = 0, float webZ = 0) =>
            tr.rotation = Quaternion.Euler(0, yawDeg, 0) * Mirror(WebQuat(webX, 0, webZ));
        protected static float YawTo(Vector3 from, Vector3 to) { var d = to - from; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        protected float yawDeg;
        protected void FaceLerp(Vector3 target, float k) { yawDeg = Mathf.LerpAngle(yawDeg, YawTo(transform.position, target), Mathf.Min(1, k)); }

        // ---------- feste Körper (Lumi läuft dagegen / darauf) ----------
        protected class Solid
        {
            public GameObject Go;
            public bool Disabled { get => !Go.activeSelf; set => Go.SetActive(!value); }
            public float R;
        }
        protected Solid MakeSolid(float r, float h)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Boss-Körper";
            Destroy(g.GetComponent<Collider>()); Destroy(g.GetComponent<MeshRenderer>());
            var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; mc.convex = true;
            g.transform.SetParent(transform.parent, false);
            g.transform.localScale = new Vector3(2 * r, h / 2f, 2 * r);
            g.SetActive(false);
            var s = new Solid { Go = g, R = r };
            solids.Add(s);
            return s;
        }
        protected void PlaceSolid(Solid s, float x, float z, float h, float y0 = float.NaN)
        {
            if (float.IsNaN(y0)) y0 = Top;
            s.Go.transform.position = new Vector3(x, y0 + h / 2f, z);
            s.Go.transform.localScale = new Vector3(2 * s.R, h / 2f, 2 * s.R);
            s.Disabled = false;
        }

        protected Vector3 ArenaPoint(float minR = 0, float maxR = float.NaN)
        {
            if (float.IsNaN(maxR)) maxR = ArenaR - 3;
            float a = UnityEngine.Random.value * Mathf.PI * 2, r = minR + UnityEngine.Random.value * (maxR - minR);
            return new Vector3(Center.x + Mathf.Cos(a) * r, Top, Center.z + Mathf.Sin(a) * r);
        }
        protected Vector3 ClampArena(Vector3 v, float margin = 2.5f)
        {
            float dx = v.x - Center.x, dz = v.z - Center.z, l = Mathf.Sqrt(dx * dx + dz * dz), m = ArenaR - margin;
            if (l > m) { v.x = Center.x + dx / l * m; v.z = Center.z + dz / l * m; }
            v.y = Top;
            return v;
        }
        protected static float Rnd(float a, float b) => a + UnityEngine.Random.value * (b - a);
        protected static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        protected virtual void Init() { }

        void Start()
        {
            hpShown = 1f;
        }

        protected virtual void OnStart()
        {
            SetState("intro");
            LumiGame.Sfx("bossroar");
            LumiAudio.Music(Final ? "finalboss" : "boss");
            G.Banner(Name, LumiText.T(Final ? "ui.fogRuler" : "ui.fogLord"));
            if (!Final) G.Toast(LumiText.T("story.bossTaunt"), 3f);
            showBar = true;
        }

        protected void SetState(string s) { state = s; t = 0f; }

        // ---------- Effekte ----------
        protected void AddEffect(Func<float, bool> fn) => effects.Add(fn);

        public class Marker { public GameObject Go; public bool Done; public void Remove() { Done = true; } }
        protected Marker MakeMarker(Vector3 at, float r, Color color, float life, bool filled = false)
        {
            var go = LumiFx.Ring(transform.parent, at + Vector3.up * 0.06f, filled ? 0f : r * 0.72f, r, color);
            var h = new Marker { Go = go };
            float tt = 0f;
            AddEffect(dt =>
            {
                tt += dt;
                LumiFx.Glow(go, color, 0.6f + Mathf.Abs(Mathf.Sin(tt * 12f)) * 2.2f);
                if (h.Done || tt >= life) { Destroy(go); return true; }
                return false;
            });
            return h;
        }

        protected float GroundY(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return hit.point.y;
            return Top;
        }

        // Geschoss im Bogen mit Zielring
        protected void Orb(Vector3 from, Vector3 target, float time = 1.2f, float grav = -18f, Color? color = null, float size = 0.55f, float blast = 1.2f, Color? markColor = null)
        {
            target.y = GroundY(target);
            var col = color ?? Hex(0x8a3cff);
            var vel = new Vector3((target.x - from.x) / time, (target.y - from.y) / time - 0.5f * grav * time, (target.z - from.z) / time);
            var ball = U.Shape(PrimitiveType.Sphere, transform.parent, Vector3.zero, Vector3.one * size * 2f, Hex(0x3a2358));
            ball.transform.position = from;
            U.Tint(ball, col, 2f);
            var mk = MakeMarker(target, blast, markColor ?? Hex(0xff4070), time + 0.2f);
            LumiGame.Sfx("orb");
            float pt = 0f;
            AddEffect(dt =>
            {
                if (!ball) return true;
                pt += dt;
                vel.y += grav * dt;
                ball.transform.position += vel * dt;
                var pos = ball.transform.position;
                var p = P;
                if (p) foreach (var h in SAMPLE_H)
                        if ((p.Feet + Vector3.up * h - pos).sqrMagnitude < (size + PLAYER_R) * (size + PLAYER_R)) { p.Hurt(pos); break; }
                if (pos.y <= target.y + size * 0.6f || pt > time + 1.5f)
                {
                    Destroy(ball); mk.Remove();
                    LumiGame.Sfx("boom");
                    LumiFx.Burst(pos, col, 14);
                    if (p && Flat(p.Feet, pos) < blast + PLAYER_R && Mathf.Abs(p.Feet.y - pos.y) < 1.8f) p.Hurt(pos);
                    return true;
                }
                return false;
            });
        }

        // Schockwellen-Ring: trifft nur, wer am Boden steht
        protected void Wave(float x, float z, float life = 1.1f, float r0 = 2.5f, float r1 = float.NaN, Color? color = null)
        {
            if (float.IsNaN(r1)) r1 = ArenaR + 2f;
            var col = color ?? Hex(0xc59bff);
            var go = LumiFx.Ring(transform.parent, new Vector3(x, Top + 0.08f, z), r0 - 0.35f, r0 + 0.35f, col);
            LumiFx.Glow(go, col, 2f);
            float tt = 0f; bool hit = false;
            AddEffect(dt =>
            {
                tt += dt;
                float r = r0 + (r1 - r0) * Mathf.Min(1f, tt / life);
                LumiFx.SetRing(go, Mathf.Max(0f, r - 0.35f), r + 0.35f);
                var p = P;
                if (p && !hit)
                {
                    float d = Flat(p.Feet, new Vector3(x, 0, z));
                    if (Mathf.Abs(d - r) < 0.7f && p.Feet.y < Top + 0.6f) { hit = true; p.Hurt(new Vector3(x, Top, z)); }
                }
                if (tt >= life) { Destroy(go); return true; }
                return false;
            });
        }

        protected void Minions(string type, int n, int cap = 4)
        {
            int k = Mathf.Min(n, cap - G.AliveEnemies());
            for (int i = 0; i < k; i++)
            {
                var p = ArenaPoint(5, ArenaR - 3);
                G.SpawnEnemy(type, p, 3f);
                LumiFx.Burst(p + Vector3.up * 0.5f, Hex(0x6a4c99), 12, add: false);
            }
        }

        // ---------- Treffer ----------
        public bool TakeHit(Vector3 from, bool noBounce = false)
        {
            if (hitCd > 0f || !Active) return false;
            hitCd = 0.6f;
            Hp--;
            flash = 1f;
            LumiGame.Sfx("bosshit");
            LumiCamera.Shake(0.5f);
            LumiFx.Burst(from, Hex(0x9ff4ff), 22);
            var p = P;
            if (!noBounce && p)
            {
                float dx = p.Feet.x - from.x, dz = p.Feet.z - from.z, l = Mathf.Max(0.0001f, Mathf.Sqrt(dx * dx + dz * dz));
                p.Bounce(15f * Mathf.Sqrt(p.GravityMul));
                p.Velocity.x = dx / l * 8f; p.Velocity.z = dz / l * 8f;
            }
            var lines = LumiText.Arr("story.bossHit");
            if (lines.Count > 0) G.Toast(Hp <= 0 ? lines[lines.Count - 1] as string : lines[(MaxHp - Hp - 1) % Mathf.Max(1, lines.Count - 1)] as string, 2.5f);
            foreach (var s in solids) s.Disabled = true;
            if (Hp <= 0) { SetState("dying"); LumiGame.Sfx("bossroar"); OnDefeat(); }
            else OnHit(from);
            return true;
        }
        protected virtual void OnHit(Vector3 from) { }
        protected virtual void OnDefeat() { }
        protected virtual void Cleanup() { }

        protected virtual void UpdateDying(float dt)
        {
            float k = Mathf.Max(0f, 1f - t / 2.5f);
            transform.localScale = Vector3.one * Mathf.Max(0.01f, k);
            yawDeg += dt * (4f + t * 6f) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            if (UnityEngine.Random.value < dt * 20f) LumiFx.Burst(transform.position + Vector3.up * 2f * k, Hex(0x8f78c0), 3, add: false);
            if (t > 2.5f && state != "dead") Finish();
        }

        protected void Finish()
        {
            state = "dead";
            Cleanup();
            foreach (var s in solids) if (s.Go) Destroy(s.Go);
            showBar = false;
            G.BossDefeated(this);
            gameObject.SetActive(false);
        }

        void UpdateFlash(float dt)
        {
            if (hitCd > 0f) hitCd -= dt;
            bool blink = flash > 0f && Mathf.FloorToInt(flash * 20f) % 2 == 1;
            if (flash > 0f) flash -= dt;
            foreach (var r in flashR) if (r) r.enabled = !blink;
        }

        // ---------- Hauptschleife ----------
        void Update()
        {
            if (Frozen || state == "dead") return;
            float dt = Time.deltaTime;
            t += dt; time += dt;
            UpdateFlash(dt);
            var p = P;
            for (int i = effects.Count - 1; i >= 0; i--) if (effects[i](dt)) effects.RemoveAt(i);
            if (state == "wait")
            {
                Idle(dt);
                if (p && p.Health > 0 && Flat(p.Feet, Center) < ArenaR - 2f && Mathf.Abs(p.Feet.y - Top) < 3f) OnStart();
            }
            else if (state == "intro")
            {
                Idle(dt);
                model.localScale = Vector3.one * (1f + Mathf.Sin(t * 12f) * 0.03f);
                if (t > 1.8f) { model.localScale = Vector3.one; Begin(); }
            }
            else if (state == "dying") UpdateDying(dt);
            else if (p) Tick(dt, p);
            Zones();
            if (p && p.Health > 0 && Active) Interact(p);
        }
        protected virtual void Idle(float dt) { }
        protected virtual void Begin() { }
        protected virtual void Tick(float dt, LumiPlayer p) { }
        protected virtual void Zones() { hz.Clear(); wz.Clear(); }

        static float Ell(Vector3 p, Vector3 c, float rr, float ry) { float dx = (p.x - c.x) / rr, dy = (p.y - c.y) / ry, dz = (p.z - c.z) / rr; return Mathf.Sqrt(dx * dx + dy * dy + dz * dz); }
        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-6f) l2 = 1f;
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
            return (a + ab * k - p).magnitude;
        }

        void Interact(LumiPlayer player)
        {
            Vector3 p = player.Feet;
            foreach (var z in wz)
            {
                if (z.Mode == "stomp")
                {
                    float ry = z.Ry;
                    float e = Ell(p, z.C, z.R * (1 + STOMP_EXTRA), ry * (1 + STOMP_EXTRA));
                    if (e < 1f && p.y >= z.C.y - 0.2f)
                    {
                        if (player.Velocity.y <= 0.5f && p.y >= z.C.y + STOMP_CAP * ry) { OnWeak(z, player); return; }
                        // seitlich: an der Körperform abprallen
                        float dy = (p.y - z.C.y) / ry;
                        float rh = z.R * Mathf.Sqrt(Mathf.Max(0f, (1 + STOMP_EXTRA) * (1 + STOMP_EXTRA) - dy * dy));
                        float dx = p.x - z.C.x, dz = p.z - z.C.z, l = Mathf.Max(0.0001f, Mathf.Sqrt(dx * dx + dz * dz));
                        player.PushXZ(new Vector3(z.C.x + dx / l * rh - p.x, 0, z.C.z + dz / l * rh - p.z));
                        float vn = (player.Velocity.x * dx + player.Velocity.z * dz) / l;
                        if (vn < 0f) { player.Velocity.x -= vn * dx / l; player.Velocity.z -= vn * dz / l; }
                    }
                }
                else if (z.Mode == "pound")
                {
                    if (Ell(p, z.C, z.R + 0.3f, z.Ry + 0.3f) < 1f && (player.Pounding || player.PoundLand > 0f)) { OnWeak(z, player); return; }
                }
                else if (z.Mode == "spin")
                {
                    if (player.Spinning && (p + Vector3.up * 0.6f - z.C).magnitude < z.R + 1.5f) { OnWeak(z, player); return; }
                }
            }
            foreach (var z in hz)
                foreach (var h in SAMPLE_H)
                {
                    var q = p + Vector3.up * h;
                    bool inside = z.Cap ? SegDist(q, z.A, z.B) < z.R * HURT_FORGIVE + PLAYER_R
                                        : Ell(q, z.C, z.R * HURT_FORGIVE + PLAYER_R, z.Ry * HURT_FORGIVE + PLAYER_R) < 1f;
                    if (inside) { player.Hurt(z.Cap ? new Vector3((z.A.x + z.B.x) / 2, z.A.y, (z.A.z + z.B.z) / 2) : z.C); return; }
                }
        }
        protected virtual void OnWeak(BossZone z, LumiPlayer player) { TakeHit(z.C); }

        // ---------- Lebensleiste ----------
        bool showBar; float hpShown = 1f;
        void OnGUI()
        {
            if (!showBar || LumiMenu.InTitle) return;
            float k = Screen.height / 1080f;
            hpShown = Mathf.MoveTowards(hpShown, Mathf.Max(0, Hp) / (float)MaxHp, Time.unscaledDeltaTime);
            LumiHud.BossBar(Name, hpShown, k);
        }

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }

    // ======================================================================
    // 1 · Moderich der Welke – taucht aus Blumenlöchern auf, spuckt Samen, welkt dann
    public class BulbBoss : LumiBossBase
    {
        readonly List<Vector3> holes = new List<Vector3>();
        Vector3 hole; float depth, next; int shots; Solid sol;
        protected override void Init()
        {
            // Löcher wie im Web (die Blumenlöcher selbst sind Teil der Szenerie). Web-x gespiegelt: −cos
            for (int i = 0; i < 6; i++)
            {
                float a = i / 5f * Mathf.PI * 2 + 0.3f, r = i == 5 ? 0 : 7.5f;
                holes.Add(new Vector3(Center.x - Mathf.Cos(a) * r, Top, Center.z + Mathf.Sin(a) * r));
            }
            hole = holes[5];
            sol = MakeSolid(1.35f, 2.3f);
        }
        protected override void Idle(float dt)
        {
            var lv = P_("leaves"); if (lv != null) Rot(lv, y: lv.Euler.y + 0.01f);
            model.localPosition = new Vector3(0, Mathf.Sin(time * 2f) * 0.05f, 0);
        }
        protected override void Begin() => SetState("dive");
        void Pick(LumiPlayer p)
        {
            var s = holes.FindAll(h => h != hole);
            s.Sort((a, b) => Vector3.Distance(a, p.Feet).CompareTo(Vector3.Distance(b, p.Feet)));
            hole = s[UnityEngine.Random.Range(0, Mathf.Min(2, s.Count))];
        }
        protected override void Tick(float dt, LumiPlayer p)
        {
            int ph = Phase; float sp = Speed;
            switch (state)
            {
                case "dive": depth = Mathf.Min(1, t / 0.4f); if (t > 0.4f) SetState("under"); break;
                case "under":
                    if (t > 0.5f / sp) { Pick(p); MakeMarker(hole, 1.8f, Hex(0xd08040), 2f); SetState("warn"); }
                    break;
                case "warn":
                    if (UnityEngine.Random.value < dt * 25f) LumiFx.Burst(hole + Vector3.up * 0.3f, Hex(0x8a5a3a), 1, add: false);
                    if (t > Mathf.Max(0.55f, 1.1f - 0.12f * ph) / sp) { SetState("emerge"); LumiGame.Sfx("crumble"); }
                    break;
                case "emerge":
                    depth = Mathf.Max(0, 1 - t / 0.35f);
                    if (t > 0.35f) { SetState("attack"); shots = 0; next = 0.45f; if (ph >= 2) Minions("nebling", 1, 3); }
                    break;
                case "attack":
                    FaceLerp(p.Feet, dt * 6f);
                    next -= dt;
                    if (next <= 0f)
                    {
                        Vector3 from = transform.position + Vector3.up * 1.2f;
                        Vector3 lead = new Vector3(p.Velocity.x, 0, p.Velocity.z) * 0.35f;
                        Orb(from, p.Feet + lead, 1.0f, -18f, Hex(0x9ad04a), 0.4f, 1.1f, Hex(0xd0a040));
                        if (ph >= 2 && shots % 2 == 1)
                            for (int i = 0; i < 3; i++)
                            {
                                float a = UnityEngine.Random.value * Mathf.PI * 2;
                                Orb(from, ClampArena(p.Feet + new Vector3(Mathf.Cos(a) * 3, 0, Mathf.Sin(a) * 3)), 1.2f, -18f, Hex(0x9ad04a), 0.35f, 1.0f, Hex(0xd0a040));
                            }
                        shots++;
                        next = Mathf.Max(0.45f, 1.0f - 0.12f * ph) / sp;
                        if (shots >= 2 + ph) SetState("wilt");
                    }
                    break;
                case "wilt": if (t > Mathf.Max(1.7f, 3.0f - 0.35f * (ph - 1))) SetState("dive"); break;
                case "hit": if (t > 0.6f) SetState("dive"); break;
            }
            bool wilt = state == "wilt" || state == "hit";
            var body = P_("body");
            if (body != null)
            {
                var sc = body.T.localScale;
                sc.y += ((wilt ? 0.72f : 1f) * body.RestScale.y - sc.y) * Mathf.Min(1, dt * 8f);
                body.T.localScale = sc;
                Rot(body, z: wilt ? Mathf.Sin(time * 3f) * 0.08f : 0f);
            }
            var lv = P_("leaves"); if (lv != null) Rot(lv, y: lv.Euler.y + dt * (wilt ? 0.3f : 1.5f));
            transform.position = new Vector3(hole.x, Top - depth * 3.2f, hole.z);
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            if (depth < 0.3f && state != "hit") PlaceSolid(sol, hole.x, hole.z, wilt ? 1.4f : 2.3f); else sol.Disabled = true;
        }
        protected override void Zones()
        {
            base.Zones();
            Vector3 c = transform.position;
            if (state == "emerge") hz.Add(BossZone.Ell(new Vector3(c.x, Top + 1.0f, c.z), 1.6f, 1.6f));
            if (state == "attack") hz.Add(BossZone.Ell(new Vector3(c.x, Top + 1.3f, c.z), 1.5f, 1.35f));
            if (state == "wilt") wz.Add(BossZone.Weak("stomp", new Vector3(c.x, Top + 0.9f, c.z), 1.5f, 1.0f));
        }
        protected override void OnHit(Vector3 from) => SetState("hit");
    }

    // ======================================================================
    // 2 · Splitterzahn – zielt, stürmt los, rammt sich an Kristallsäulen fest
    public class BeastBoss : LumiBossBase
    {
        class Pillar { public float X, Z; public GameObject G; public Collider Col; public bool Alive = true; public float Grow = -1f; }
        readonly List<Pillar> pillars = new List<Pillar>();
        float dir; Solid sol; GameObject line;
        protected override void Init()
        {
            sol = MakeSolid(1.6f, 2.4f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2 + 0.25f;
                float x = Center.x - Mathf.Cos(a) * 8, z = Center.z + Mathf.Sin(a) * 8;
                var g = new GameObject("Kristallsäule");
                g.transform.SetParent(transform.parent, false);
                g.transform.position = new Vector3(x, Top, z);
                if (!U.Model($"Levels/{levelKey}_BossPillar", g.transform))
                {
                    var c = U.Shape(PrimitiveType.Cylinder, g.transform, new Vector3(0, 1.7f, 0), new Vector3(1.9f, 3.4f, 1.9f), Hex(0x9ff4ff));
                    U.Tint(c, Hex(0x3fb8ff), 0.8f);
                }
                var col = U.Shape(PrimitiveType.Cylinder, g.transform, new Vector3(0, 1.7f, 0), new Vector3(2f, 3.4f, 2f), Color.white, true);
                col.GetComponent<Renderer>().enabled = false;
                pillars.Add(new Pillar { X = x, Z = z, G = g, Col = col.GetComponent<Collider>() });
            }
            line = LumiFx.Quad(transform.parent, Hex(0xff4070));
            line.SetActive(false);
        }
        protected override void Idle(float dt) { var b = P_("body"); if (b != null) b.T.localPosition = b.RestPos + Vector3.up * Mathf.Sin(time * 2f) * 0.05f; }
        protected override void Begin() => SetState("aim");
        void Regrow() { foreach (var p in pillars) if (!p.Alive) { p.Alive = true; p.Col.enabled = true; p.G.SetActive(true); p.G.transform.localScale = Vector3.one * 0.01f; p.Grow = 0f; } }
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed;
            foreach (var p in pillars) if (p.Grow >= 0f) { p.Grow += dt * 2f; p.G.transform.localScale = Vector3.one * Mathf.Min(1f, p.Grow); if (p.Grow >= 1f) p.Grow = -1f; }
            float aimT = Mathf.Max(0.6f, 1.25f - 0.1f * ph) / sp;
            var head = P_("head");
            Vector3 pos = transform.position;
            switch (state)
            {
                case "aim":
                    {
                        float want = YawTo(pos, pl.Feet) * Mathf.Deg2Rad;
                        if (t < aimT * 0.7f) dir = Mathf.LerpAngle(dir * Mathf.Rad2Deg, want * Mathf.Rad2Deg, Mathf.Min(1, dt * 8f)) * Mathf.Deg2Rad;
                        const float L = 24f;
                        line.SetActive(true);
                        line.transform.position = new Vector3(pos.x + Mathf.Sin(dir) * L / 2, Top + 0.05f, pos.z + Mathf.Cos(dir) * L / 2);
                        line.transform.rotation = Quaternion.Euler(90, dir * Mathf.Rad2Deg, 0);
                        line.transform.localScale = new Vector3(1.6f, L, 1);
                        LumiFx.Glow(line, Hex(0xff4070), 0.6f + Mathf.Abs(Mathf.Sin(t * 14f)) * 1.8f);
                        Rot(head, x: Mathf.Sin(t * 20f) * 0.08f);
                        if (t > aimT) { line.SetActive(false); SetState("charge"); LumiGame.Sfx("bossroar"); }
                        break;
                    }
                case "charge":
                    {
                        float v = (14f + 1.8f * ph) * sp;
                        pos.x += Mathf.Sin(dir) * v * dt; pos.z += Mathf.Cos(dir) * v * dt;
                        if (UnityEngine.Random.value < dt * 30f) LumiFx.Burst(pos + Vector3.up * 0.3f, Hex(0xc8b8a0), 1, add: false);
                        foreach (var p in pillars)
                        {
                            if (!p.Alive || Flat(new Vector3(p.X, 0, p.Z), pos) > 2.5f) continue;
                            p.Alive = false; p.Col.enabled = false; p.G.SetActive(false);
                            LumiGame.Sfx("crumble"); LumiCamera.Shake(0.6f);
                            LumiFx.Burst(new Vector3(p.X, Top + 2, p.Z), Hex(0x9ff4ff), 26);
                            SetState("stuck");
                            if (ph >= 2) Minions("dornling", 1, 3);
                            break;
                        }
                        if (state != "charge") break;
                        if (Flat(pos, Center) > ArenaR - 2.2f || t > 2.6f)
                        {
                            pos = ClampArena(pos, 2.2f);
                            LumiGame.Sfx("pound"); LumiCamera.Shake(0.3f);
                            Wave(pos.x, pos.z, 0.7f, 1f, 7f, Hex(0x9ff4ff));
                            SetState("skid");
                            if (!pillars.Exists(q => q.Alive)) Regrow();
                        }
                        break;
                    }
                case "skid": if (t > 0.7f) SetState("aim"); break;
                case "stuck":
                    Rot(head, x: 0.4f + Mathf.Sin(t * 4f) * 0.05f);
                    if (t > Mathf.Max(1.8f, 3.0f - 0.3f * (ph - 1))) { Rot(head, x: 0f); SetState("aim"); }
                    break;
                case "hit": if (t > 0.7f) { Rot(head, x: 0f); SetState("aim"); } break;
            }
            pos.y = Top;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, dir * Mathf.Rad2Deg, 0);
            float run = state == "charge" ? 18f : 0f;
            for (int i = 0; i < 4; i++) { var leg = P_("leg" + i); if (leg != null) Rot(leg, x: run > 0 ? Mathf.Sin(time * run + i * Mathf.PI / 2) * 0.6f : 0f); }
            if (state == "hit") sol.Disabled = true; else PlaceSolid(sol, pos.x, pos.z, 2.4f);
        }
        protected override void Zones()
        {
            base.Zones();
            Vector3 c = transform.position;
            if (state == "aim" || state == "charge" || state == "skid")
            {
                hz.Add(BossZone.Ell(new Vector3(c.x, Top + 1.6f, c.z), 1.9f, 1.3f));
                hz.Add(BossZone.Ell(new Vector3(c.x + Mathf.Sin(dir) * 2.1f, Top + 1.9f, c.z + Mathf.Cos(dir) * 2.1f), 1.0f));
            }
            if (state == "stuck") wz.Add(BossZone.Weak("stomp", new Vector3(c.x, Top + 1.6f, c.z), 1.8f, 1.25f));
        }
        protected override void OnHit(Vector3 from) => SetState("hit");
        protected override void Cleanup() { if (line) line.SetActive(false); }
    }

    // ======================================================================
    // 3 · Kapitän Dunstbart – kreist im Luftschiff, wirft Zünder-Bomben; Drehattacke schlägt sie zurück
    public class ShipBoss : LumiBossBase
    {
        class Bomb { public GameObject Mesh; public Vector3 Vel, Target; public string St = "fly"; public float T, Grav, FuseT; public Marker Mk; }
        readonly List<Bomb> bombs = new List<Bomb>();
        float ang, next = 1f, wobble, R; int count;
        protected override void Init() { R = ArenaR + 6f; Fly(0f); }
        void Fly(float dt)
        {
            ang += dt * 0.32f * Speed;
            float y = Top + 6f + Mathf.Sin(time * 1.3f) * 0.5f + (state == "hit" ? 1.5f : 0f);
            var np = new Vector3(Center.x + Mathf.Cos(ang) * R, y, Center.z + Mathf.Sin(ang) * R);
            Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang)); // Flugrichtung
            transform.position = np;
            float roll = Mathf.Sin(time * 0.8f) * 0.05f + Mathf.Sin(wobble * 25f) * wobble * 0.3f;
            SetRootRot(transform, Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg, 0f, roll);
            if (wobble > 0f) wobble -= dt;
            var prop = P_("prop"); if (prop != null) Rot(prop, x: prop.Euler.x + dt * 14f);
        }
        protected override void Idle(float dt) => Fly(dt);
        protected override void Begin() { SetState("volley"); count = 0; next = 0.6f; }
        void Fire(Vector3 target)
        {
            var cannon = P_("cannon");
            Vector3 c = cannon != null ? cannon.T.position : transform.position;
            const float T = 1.3f, grav = -18f;
            var vel = new Vector3((target.x - c.x) / T, (target.y + 0.45f - c.y) / T - 0.5f * grav * T, (target.z - c.z) / T);
            var m = U.Shape(PrimitiveType.Sphere, transform.parent, Vector3.zero, Vector3.one, Hex(0x2a2a3a));
            U.Shape(PrimitiveType.Cylinder, m.transform, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.4f, 0.12f), Hex(0xc8a060));
            m.transform.position = c;
            LumiGame.Sfx("boom");
            LumiFx.Burst(c, Color.white, 8);
            bombs.Add(new Bomb { Mesh = m, Vel = vel, Target = target, Grav = grav, FuseT = Mathf.Max(1.8f, 2.8f - 0.2f * Phase) });
        }
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed;
            Fly(dt);
            var cap = P_("captain"); Rot(cap, z: state == "hit" ? Mathf.Sin(t * 20f) * 0.4f : 0f);
            switch (state)
            {
                case "volley":
                    next -= dt;
                    if (next <= 0f)
                    {
                        Vector3 lead = new Vector3(pl.Velocity.x, 0, pl.Velocity.z) * 0.4f;
                        Vector3 tg = ClampArena(pl.Feet + lead, 2.5f);
                        Fire(tg);
                        if (ph >= 3 && count == 0)
                        {
                            Vector3 side = new Vector3(-(tg.z - Center.z), 0, tg.x - Center.x).normalized * 3.5f;
                            Fire(ClampArena(tg + side, 2.5f)); Fire(ClampArena(tg - side, 2.5f));
                        }
                        count++;
                        next = Mathf.Max(0.6f, 1.4f - 0.15f * ph) / sp;
                        if (count >= 2 + ph) SetState("reload");
                    }
                    break;
                case "reload":
                    if (t > 3.2f) { SetState("volley"); count = 0; next = 0.3f; if (ph >= 2) Minions("flatterling", 1, 3); }
                    break;
                case "hit": if (t > 1.2f) SetState("reload"); break;
            }
            Vector3 p = pl.Feet;
            for (int i = bombs.Count - 1; i >= 0; i--)
            {
                var b = bombs[i]; b.T += dt;
                var bp = b.Mesh.transform.position;
                if (b.St == "fly")
                {
                    b.Vel.y += b.Grav * dt; bp += b.Vel * dt;
                    if (bp.y <= b.Target.y + 0.5f)
                    {
                        bp = b.Target + Vector3.up * 0.5f; b.St = "fuse"; b.T = 0f;
                        b.Mk = MakeMarker(b.Target, 2.2f, Hex(0xff4070), b.FuseT + 0.1f);
                        LumiGame.Sfx("land");
                    }
                    b.Mesh.transform.position = bp;
                    if ((p + Vector3.up * 0.65f - bp).sqrMagnitude < 0.81f) pl.Hurt(bp);
                }
                else if (b.St == "fuse")
                {
                    float k = b.T / b.FuseT;
                    U.Tint(b.Mesh, Hex(0x2a2a3a), Mathf.FloorToInt(b.T * (4 + k * 14)) % 2 == 1 ? 3f : 0f);
                    if (Mathf.FloorToInt(b.T * (4 + k * 14)) % 2 == 1) LumiFx.Glow(b.Mesh, Hex(0xff3020), 3f);
                    if (UnityEngine.Random.value < dt * 20f) LumiFx.Burst(bp + Vector3.up * 0.8f, Hex(0xffc23a), 1);
                    if (b.T > b.FuseT)
                    {
                        LumiGame.Sfx("boom"); LumiCamera.Shake(0.3f);
                        LumiFx.Burst(bp, Hex(0xff8a2a), 22, add: false);
                        if (Flat(p, bp) < 2.2f + PLAYER_R && Mathf.Abs(p.y - b.Target.y) < 2f) pl.Hurt(bp);
                        Destroy(b.Mesh); bombs.RemoveAt(i);
                    }
                }
                else if (b.St == "back")
                {
                    Vector3 tgt = transform.position + Vector3.up * 0.8f, d = tgt - bp; float l = d.magnitude;
                    bp += d.normalized * Mathf.Min(l, 24f * dt);
                    b.Mesh.transform.position = bp;
                    b.Mesh.transform.Rotate(dt * 20f * Mathf.Rad2Deg, 0, 0);
                    if (l < 1.5f)
                    {
                        Destroy(b.Mesh); bombs.RemoveAt(i);
                        wobble = 0.8f;
                        LumiFx.Burst(tgt, Hex(0xff8a2a), 26, add: false);
                        TakeHit(tgt, true);
                    }
                }
            }
        }
        protected override void OnWeak(BossZone z, LumiPlayer player)
        {
            var b = z.Tag as Bomb;
            if (b == null || b.St != "fuse") return;
            b.St = "back"; b.T = 0f; b.Mk?.Remove();
            LumiFx.Glow(b.Mesh, Hex(0xffd23f), 3f);
            LumiGame.Sfx("spin");
            LumiFx.Burst(b.Mesh.transform.position, Hex(0xffe066), 12);
        }
        protected override void Zones()
        {
            base.Zones();
            foreach (var b in bombs) if (b.St == "fuse") wz.Add(BossZone.Weak("spin", b.Mesh.transform.position, 0.5f, -1f, b));
        }
        protected override void OnHit(Vector3 from) { SetState("hit"); LumiGame.Sfx("bossroar"); }
        protected override void Cleanup() { foreach (var b in bombs) { Destroy(b.Mesh); b.Mk?.Remove(); } bombs.Clear(); }
    }

    // ======================================================================
    // 4 · Schwelgrimm – Magma-Golem: Fäuste schlagen ein und bleiben stecken → Stampfattacke auf die Faust
    public class GolemBoss : LumiBossBase
    {
        class Fist { public Transform G; public float Side; public string St = "idle"; public float T, RaiseT, Vy; public Vector3 Target; public Solid Sol; public Part Part; }
        readonly List<Fist> fists = new List<Fist>();
        Solid body; float next = 1f; int actions;
        protected override void Init()
        {
            body = MakeSolid(2.0f, 4.8f);
            for (int i = 0; i < 2; i++)
            {
                var part = P_("fist" + i); if (part == null) continue;
                // Fäuste bewegen sich unabhängig vom Körper in Weltkoordinaten
                part.T.SetParent(transform.parent, true);
                fists.Add(new Fist { G = part.T, Side = i == 1 ? 1 : -1, Sol = MakeSolid(1.15f, 2.2f), Part = part });
            }
            foreach (var f in fists) f.G.position = Home(f);
        }
        Vector3 Home(Fist f)
        {
            // Web: Seite ±3,6 m quer, 0,6 m vor dem Körper (in Blickrichtung)
            var rot = Quaternion.Euler(0, yawDeg, 0);
            Vector3 off = rot * new Vector3(-f.Side * 3.6f, 0, 0.6f);
            return new Vector3(transform.position.x + off.x, Top + 3.3f + Mathf.Sin(time * 2f + f.Side) * 0.25f, transform.position.z + off.z);
        }
        protected override void Idle(float dt) { foreach (var f in fists) f.G.position = Home(f); }
        protected override void Begin() { SetState("fight"); PlaceSolid(body, transform.position.x, transform.position.z, 4.8f); }
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed;
            FaceLerp(pl.Feet, dt * 2f);
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            PlaceSolid(body, transform.position.x, transform.position.z, 4.8f);
            if (state == "fight" || state == "hit")
            {
                next -= dt;
                int busy = fists.FindAll(f => f.St != "idle").Count;
                if (next <= 0f && busy < (ph >= 3 ? 2 : 1))
                {
                    actions++;
                    if (actions % 3 == 0)
                    {
                        LumiGame.Sfx("pound"); LumiCamera.Shake(0.5f);
                        Wave(transform.position.x, transform.position.z, Mathf.Max(0.8f, 1.3f - 0.1f * ph) / Mathf.Sqrt(sp), 2.5f, float.NaN, Hex(0xff7a2a));
                        if (ph >= 2) for (int i = 0; i < 3; i++)
                            {
                                Vector3 tp = ClampArena(pl.Feet + new Vector3(Rnd(-4, 4), 0, Rnd(-4, 4)), 2);
                                Orb(tp + Vector3.up * 16f, tp, 1.1f, 0f, Hex(0xff6a1a), 0.6f, 1.4f);
                            }
                        next = 1.4f / sp;
                    }
                    else
                    {
                        var f = fists.Find(q => q.St == "idle");
                        if (f != null)
                        {
                            f.St = "raise"; f.T = 0f;
                            f.Target = pl.Feet;
                            float dc = Flat(f.Target, transform.position);
                            if (dc < 3.8f) { Vector3 d = (f.Target - transform.position); d.y = 0; d = d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward; f.Target = transform.position + d * 3.8f; }
                            f.Target = ClampArena(f.Target, 2);
                            f.RaiseT = Mathf.Max(0.75f, 1.25f - 0.1f * ph) / sp;
                            MakeMarker(f.Target, 1.9f, Hex(0xff6a1a), f.RaiseT + 0.4f);
                            next = (ph >= 3 ? 1.2f : 2.2f) / sp;
                        }
                    }
                }
                if (state == "hit" && t > 0.8f) SetState("fight");
            }
            foreach (var f in fists)
            {
                f.T += dt;
                var g = f.G;
                if (f.St == "idle") g.position = Vector3.Lerp(g.position, Home(f), Mathf.Min(1, dt * 6f));
                else if (f.St == "raise")
                {
                    float k = Mathf.Min(1, f.T / f.RaiseT);
                    g.position = Vector3.Lerp(g.position, new Vector3(f.Target.x, Top + 7f, f.Target.z), Mathf.Min(1, dt * 7f));
                    Rot(f.Part, z: Mathf.Sin(f.T * 30f) * 0.05f * k);
                    if (f.T > f.RaiseT) { f.St = "slam"; f.T = 0f; f.Vy = 0f; }
                }
                else if (f.St == "slam")
                {
                    f.Vy -= 90f * dt; var gp = g.position; gp.y += f.Vy * dt;
                    if (gp.y <= Top + 1.1f)
                    {
                        gp.y = Top + 1.1f;
                        f.St = "stuck"; f.T = 0f;
                        LumiGame.Sfx("pound"); LumiCamera.Shake(0.45f);
                        LumiFx.Burst(gp, Hex(0xff8a2a), 20, add: false);
                        Wave(gp.x, gp.z, 0.45f, 1.5f, 5.5f, Hex(0xff7a2a));
                        if (Flat(pl.Feet, gp) < 1.9f + PLAYER_R && pl.Feet.y < Top + 2.2f) pl.Hurt(gp);
                        PlaceSolid(f.Sol, gp.x, gp.z, 2.2f);
                    }
                    g.position = gp;
                }
                else if (f.St == "stuck")
                {
                    Rot(f.Part, z: Mathf.Sin(f.T * 8f) * 0.04f);
                    if (f.T > Mathf.Max(2.0f, 3.0f - 0.25f * (ph - 1))) { f.St = "return"; f.T = 0f; f.Sol.Disabled = true; }
                }
                else if (f.St == "return")
                {
                    g.position = Vector3.Lerp(g.position, Home(f), Mathf.Min(1, dt * 4f));
                    if (f.T > 0.7f) { f.St = "idle"; Rot(f.Part, z: 0f); }
                }
            }
        }
        protected override void Zones()
        {
            base.Zones();
            if (state == "wait" || state == "intro") return;
            hz.Add(BossZone.Ell(new Vector3(transform.position.x, Top + 3, transform.position.z), 2.1f, 3f));
            foreach (var f in fists)
            {
                Vector3 p = f.G.position;
                if (f.St == "slam" || f.St == "idle" || f.St == "return") hz.Add(BossZone.Ell(p, 1.1f));
                if (f.St == "stuck") wz.Add(BossZone.Weak("pound", p + Vector3.up * 0.6f, 1.2f, 1.0f, f));
            }
        }
        protected override void OnWeak(BossZone z, LumiPlayer player)
        {
            var f = z.Tag as Fist; if (f == null) return;
            if (TakeHit(f.G.position))
            {
                f.St = "return"; f.T = 0f; f.Sol.Disabled = true;
                LumiFx.Burst(f.G.position, Hex(0xffb02e), 18);
            }
        }
        protected override void OnHit(Vector3 from) { SetState("hit"); PlaceSolid(body, transform.position.x, transform.position.z, 4.8f); }
        protected override void Cleanup() { foreach (var f in fists) { f.G.gameObject.SetActive(false); f.Sol.Disabled = true; } body.Disabled = true; }
        protected override void UpdateDying(float dt) { foreach (var f in fists) f.G.localScale = f.Part.RestScale * Mathf.Max(0.01f, 1 - t / 2.5f); base.UpdateDying(dt); }
    }

    // ======================================================================
    // 5 · Frierich der Eisige – macht die Arena glatt, rollende Schneebälle, Eisstacheln, Wirbel → rutscht aus
    public class FrostBoss : LumiBossBase
    {
        class Ball { public GameObject Mesh; public Vector3 Pos, Dir; public float V, R = 0.6f, Vy; }
        class Spike { public GameObject Mesh; public float X, Z, T, Warn; }
        readonly List<Ball> balls = new List<Ball>(); readonly List<Spike> spikes = new List<Spike>();
        float s, next = 1f; int attacks; Solid sol; GameObject ice; bool iceOn;
        protected override void Init()
        {
            sol = MakeSolid(1.45f, 1.3f);
            ice = LumiFx.Ring(transform.parent, new Vector3(Center.x, Top + 0.04f, Center.z), 0f, ArenaR - 0.05f, Hex(0xd8f4ff));
            ice.SetActive(false);
        }
        protected override void Idle(float dt) { var b = P_("body"); if (b != null) Rot(b, y: b.Euler.y + 0.01f); }
        protected override void Begin()
        {
            iceOn = true; ice.SetActive(true);
            SetState("skate"); next = 1f;
            G.Toast(LumiText.T("hints.boss_ice_slip"), 3f);
        }
        void SkatePos(float dt)
        {
            s += dt * Speed * (0.45f + 0.08f * Phase);
            float x = Center.x + Mathf.Sin(s) * 8, z = Center.z + Mathf.Sin(s * 1.37f) * 6;
            Vector3 np = new Vector3(x, Top, z), d = np - transform.position;
            if (Mathf.Abs(d.x) + Mathf.Abs(d.z) > 1e-4f) yawDeg = Mathf.LerpAngle(yawDeg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Min(1, dt * 6f));
            transform.position = np;
        }
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed; var body = P_("body");
            // glatter Boden: Lumi auf der Arena rutscht (wie player.js: Beschleunigung 9 statt 60)
            pl.OnIceBoss = iceOn && pl.Grounded && Flat(pl.Feet, Center) < ArenaR && Mathf.Abs(pl.Feet.y - Top) < 0.6f;
            switch (state)
            {
                case "skate":
                    SkatePos(dt);
                    Rot(body, z: Mathf.Sin(time * 4f) * 0.12f);
                    next -= dt;
                    if (next <= 0f)
                    {
                        attacks++;
                        if (attacks % 2 == 1) Snowball(pl); else SpikesAttack(pl);
                        next = Mathf.Max(0.9f, 1.8f - 0.15f * ph) / sp;
                        if (attacks >= 2 + ph) { attacks = 0; SetState("spin"); }
                    }
                    break;
                case "spin":
                    {
                        Vector3 d = pl.Feet - transform.position; d.y = 0; float l = d.magnitude;
                        if (l > 0.0001f) transform.position += d / l * Mathf.Min(l, 5.5f * sp * dt);
                        transform.position = ClampArena(transform.position, 2);
                        Rot(body, y: (body != null ? body.Euler.y : 0) + dt * 25f);
                        if (UnityEngine.Random.value < dt * 20f) LumiFx.Burst(transform.position + Vector3.up * 0.3f, Color.white, 1);
                        if (t > 2.2f) { SetState("slip"); LumiGame.Sfx("hurt"); }
                        break;
                    }
                case "slip":
                    model.localRotation = Mirror(WebQuat(-Mathf.Min(1, t / 0.35f) * Mathf.PI / 2, 0, 0));
                    if (t > 0.35f) { SetState("fallen"); LumiCamera.Shake(0.3f); }
                    break;
                case "fallen":
                    Rot(body, y: (body != null ? body.Euler.y : 0) + dt * 2f);
                    if (UnityEngine.Random.value < dt * 6f) LumiFx.Burst(transform.position + Vector3.up * 2.2f, Hex(0xffe066), 1);
                    if (t > Mathf.Max(1.8f, 3.0f - 0.3f * (ph - 1))) SetState("getup");
                    break;
                case "getup":
                case "hit":
                    model.localRotation = Mirror(WebQuat(-Mathf.Max(0, 1 - t / 0.5f) * Mathf.PI / 2, 0, 0));
                    if (t > 0.6f) { model.localRotation = Quaternion.identity; SetState("skate"); }
                    break;
            }
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            if (state == "fallen") PlaceSolid(sol, transform.position.x, transform.position.z, 1.3f); else sol.Disabled = true;
            Vector3 p = pl.Feet;
            for (int i = balls.Count - 1; i >= 0; i--)
            {
                var b = balls[i];
                b.R = Mathf.Min(1.05f, b.R + dt * 0.35f);
                b.Mesh.transform.localScale = Vector3.one * b.R * 2f;
                b.Pos += b.Dir * b.V * dt;
                bool outside = Flat(b.Pos, Center) > ArenaR + 0.5f;
                if (outside) { b.Vy -= 30f * dt; b.Pos.y += b.Vy * dt; } else b.Pos.y = Top + b.R;
                b.Mesh.transform.position = b.Pos;
                b.Mesh.transform.Rotate(b.V * dt / b.R * Mathf.Rad2Deg, 0, 0, Space.Self);
                foreach (var h in SAMPLE_H)
                    if ((p + Vector3.up * h - b.Pos).sqrMagnitude < Mathf.Pow(b.R * HURT_FORGIVE + PLAYER_R, 2)) { pl.Hurt(b.Pos); break; }
                if (b.Pos.y < Top - 20f) { Destroy(b.Mesh); balls.RemoveAt(i); }
            }
            for (int i = spikes.Count - 1; i >= 0; i--)
            {
                var sp2 = spikes[i]; sp2.T += dt;
                if (sp2.T > sp2.Warn) { sp2.Mesh.SetActive(true); var sc = sp2.Mesh.transform.localScale; sc.y = Mathf.Min(1, (sp2.T - sp2.Warn) / 0.12f); sp2.Mesh.transform.localScale = sc; }
                if (sp2.T > sp2.Warn + 0.8f) { Destroy(sp2.Mesh); spikes.RemoveAt(i); }
            }
        }
        void Snowball(LumiPlayer pl)
        {
            Vector3 pos = transform.position; pos.y = Top + 0.6f;
            Vector3 dir = pl.Feet - pos; dir.y = 0; dir.Normalize();
            var m = U.Shape(PrimitiveType.Sphere, transform.parent, Vector3.zero, Vector3.one * 1.2f, Color.white);
            m.transform.position = pos;
            balls.Add(new Ball { Mesh = m, Pos = pos, Dir = dir, V = (6.5f + 0.6f * Phase) * Speed });
            LumiGame.Sfx("spin");
        }
        void SpikesAttack(LumiPlayer pl)
        {
            int n = 3 + Phase;
            for (int i = 0; i < n; i++)
            {
                Vector3 pt = i == 0 ? pl.Feet : pl.Feet + new Vector3(Rnd(-3.5f, 3.5f), 0, Rnd(-3.5f, 3.5f));
                pt = ClampArena(pt, 1.5f);
                float warn = Mathf.Max(0.65f, 1.0f - 0.06f * Phase) / Speed;
                MakeMarker(pt, 1.2f, Hex(0x7fd8ff), warn + 0.1f);
                var g = new GameObject("Eisstacheln"); g.transform.SetParent(transform.parent, false); g.transform.position = pt;
                for (int k = 0; k < 4; k++)
                {
                    var c = LumiFx.Cone(g.transform, new Vector3(Mathf.Cos(k * 1.6f) * 0.4f, 0, Mathf.Sin(k * 1.6f) * 0.4f), 0.35f, 2.1f, Hex(0xe8f8ff));
                    c.transform.localRotation = Quaternion.Euler(0, 0, (k - 1.5f) * 0.12f * Mathf.Rad2Deg);
                    LumiFx.Glow(c, Hex(0x7fd8ff), 0.8f);
                }
                g.transform.localScale = new Vector3(1, 0.01f, 1);
                g.SetActive(false);
                spikes.Add(new Spike { Mesh = g, X = pt.x, Z = pt.z, Warn = warn });
            }
        }
        protected override void Zones()
        {
            base.Zones();
            Vector3 c = transform.position;
            if (state == "skate" || state == "spin") hz.Add(BossZone.Ell(new Vector3(c.x, Top + 1.75f, c.z), 1.6f, 1.7f));
            if (state == "fallen") wz.Add(BossZone.Weak("stomp", new Vector3(c.x, Top + 0.9f, c.z), 1.6f, 1.0f));
            foreach (var s2 in spikes) if (s2.T > s2.Warn) hz.Add(BossZone.Ell(new Vector3(s2.X, Top + 1.0f, s2.Z), 0.9f, 1.1f));
        }
        protected override void OnHit(Vector3 from) => SetState("hit");
        protected override void Cleanup()
        {
            iceOn = false; if (P) P.OnIceBoss = false;
            if (ice) ice.SetActive(false);
            foreach (var b in balls) Destroy(b.Mesh); foreach (var s2 in spikes) Destroy(s2.Mesh);
            balls.Clear(); spikes.Clear();
        }
        void OnDisable() { if (P) P.OnIceBoss = false; }
    }

    // ======================================================================
    // 6 · Der Sandflüsterer – Sandwurm jagt dich unter dem Sand, bricht hervor; der leuchtende Schwanz ist verwundbar
    public class WormBoss : LumiBossBase
    {
        Vector3 T_, headPos, tailPos, D, A; bool hasD, burstDone;
        readonly List<Vector3> hist = new List<Vector3>();
        Solid tailSol; GameObject mound; float spit = 1.5f;
        readonly List<Part> segs = new List<Part>();
        protected override void Init()
        {
            transform.position = Vector3.zero; // Kopf, Segmente und Schwanz liegen in Weltkoordinaten
            T_ = Center;
            headPos = new Vector3(Center.x, Top + 2.5f, Center.z);
            tailPos = new Vector3(Center.x, Top - 3f, Center.z);
            tailSol = MakeSolid(0.65f, 1.9f);
            mound = LumiFx.Ring(transform.parent, Vector3.zero, 0f, 1.6f, Hex(0x5a4020));
            mound.SetActive(false);
            for (int i = 0; ; i++) { var s = P_("seg" + i); if (s == null) break; segs.Add(s); }
            Layout();
        }
        void Layout()
        {
            var head = P_("head"); var tail = P_("tail");
            if (head != null) { head.T.localPosition = headPos; head.T.gameObject.SetActive(headPos.y > Top - 2f); }
            hist.Insert(0, headPos);
            if (hist.Count > 90) hist.RemoveAt(hist.Count - 1);
            for (int i = 0; i < segs.Count; i++)
            {
                Vector3 h = hist[Mathf.Min(hist.Count - 1, (i + 1) * 4)];
                segs[i].T.localPosition = h;
                segs[i].T.gameObject.SetActive(h.y > Top - 2f);
            }
            if (tail != null) { tail.T.localPosition = tailPos; tail.T.gameObject.SetActive(tailPos.y > Top - 2f); }
        }
        protected override void Idle(float dt)
        {
            headPos = new Vector3(Center.x + Mathf.Cos(time) * 2, Top + 2.5f + Mathf.Sin(time * 2f), Center.z + Mathf.Sin(time) * 2);
            Layout();
        }
        protected override void Begin() => SetState("dive0");
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed; var head = P_("head"); var tail = P_("tail"); var gem = P_("gem");
            switch (state)
            {
                case "dive0":
                    headPos.y -= dt * 12f;
                    if (headPos.y < Top - 5f) { T_ = new Vector3(headPos.x, Top, headPos.z); SetState("hunt"); }
                    break;
                case "hunt":
                    {
                        headPos.y = Top - 5f;
                        Vector3 d = pl.Feet - T_; d.y = 0; float l = d.magnitude;
                        if (l > 0.1f) T_ += d / l * Mathf.Min(l, (4.5f + 0.5f * ph) * sp * dt);
                        T_ = ClampArena(T_, 2.2f);
                        headPos.x = T_.x; headPos.z = T_.z;
                        mound.SetActive(true);
                        mound.transform.position = T_ + Vector3.up * 0.05f;
                        mound.transform.localScale = Vector3.one * (1 + Mathf.Sin(time * 12f) * 0.08f);
                        if (UnityEngine.Random.value < dt * 30f) LumiFx.Burst(T_ + Vector3.up * 0.2f, Hex(0xd8b070), 1, add: false);
                        if (ph >= 2)
                        {
                            spit -= dt;
                            if (spit <= 0f) { spit = Mathf.Max(0.9f, 1.6f - 0.15f * ph); Orb(T_ + Vector3.up * 0.5f, pl.Feet, 1.0f, -18f, Hex(0xd8a040), 0.4f, 1.0f, Hex(0xd08040)); }
                        }
                        if (t > Mathf.Max(2.2f, 3.4f - 0.2f * ph)) { SetState("warn"); MakeMarker(T_, 2.2f, Hex(0xd08040), 1.2f); }
                        break;
                    }
                case "warn":
                    LumiCamera.Shake(0.05f);
                    if (t > Mathf.Max(0.6f, 0.85f - 0.06f * ph) / sp) { SetState("erupt"); mound.SetActive(false); LumiGame.Sfx("bossroar"); }
                    break;
                case "erupt":
                    {
                        float k = Mathf.Min(1, t / 0.45f);
                        headPos = new Vector3(T_.x, Top - 4 + k * 11, T_.z);
                        Rot(head, x: -Mathf.PI / 4 * (1 - k));
                        if (t > 0.45f && !burstDone) { burstDone = true; LumiFx.Burst(T_ + Vector3.up * 0.5f, Hex(0xd8b070), 30, add: false); }
                        if (t > 1.05f)
                        {
                            burstDone = false;
                            float a = UnityEngine.Random.value * Mathf.PI * 2;
                            D = ClampArena(T_ + new Vector3(Mathf.Cos(a) * 9, 0, Mathf.Sin(a) * 9), 2.5f); hasD = true;
                            A = headPos;
                            SetState("arc");
                        }
                        break;
                    }
                case "arc":
                    {
                        float T = 1.1f / sp, k = Mathf.Min(1, t / T);
                        headPos = new Vector3(A.x + (D.x - A.x) * k, Top + 7 + Mathf.Sin(k * Mathf.PI) * 3 - k * 12, A.z + (D.z - A.z) * k);
                        Rot(head, x: k * 1.5f);
                        if (k >= 1f)
                        {
                            LumiFx.Burst(D + Vector3.up * 0.5f, Hex(0xd8b070), 20, add: false);
                            Vector3? tp = null;
                            for (int i = 0; i < 10 && tp == null; i++) { var c = ArenaPoint(2, ArenaR - 3.5f); if (Vector3.Distance(c, pl.Feet) > 4f) tp = c; }
                            tailPos = tp ?? ArenaPoint(2, ArenaR - 3.5f); tailPos.y = Top - 2.5f;
                            MakeMarker(tailPos, 1.3f, Hex(0xffd23f), 0.5f);
                            SetState("tail"); Rot(head, x: 0f);
                        }
                        break;
                    }
                case "tail":
                    headPos.y = Top - 8f;
                    tailPos.y = Mathf.Min(Top, tailPos.y + dt * 10f);
                    Rot(tail, z: Mathf.Sin(time * 6f) * 0.12f);
                    if (gem != null) Rot(gem, y: gem.Euler.y + dt * 4f);
                    if (tailPos.y >= Top) PlaceSolid(tailSol, tailPos.x, tailPos.z, 1.9f);
                    if (t > Mathf.Max(2.2f, 3.6f - 0.25f * (ph - 1))) { tailSol.Disabled = true; SetState("tailDown"); }
                    break;
                case "tailDown":
                case "hit":
                    tailSol.Disabled = true;
                    tailPos.y -= dt * 8f;
                    if (t > 0.5f) { T_ = hasD ? new Vector3(D.x, Top, D.z) : Center; SetState("hunt"); }
                    break;
            }
            Layout();
        }
        protected override void Zones()
        {
            base.Zones();
            if (state == "erupt" || state == "arc")
            {
                if (headPos.y > Top - 1) hz.Add(BossZone.Ell(headPos, 1.5f, 1.6f));
                for (int i = 0; i < segs.Count; i += 2) { var p = segs[i].T.position; if (p.y > Top - 1) hz.Add(BossZone.Ell(p, segs[i].R > 0 ? segs[i].R : 1.2f)); }
                if (state == "erupt" && headPos.y > Top) hz.Add(BossZone.Capsule(new Vector3(headPos.x, Top, headPos.z), headPos, 1.4f));
            }
            if (state == "tail" && tailPos.y > Top - 0.5f)
            {
                wz.Add(BossZone.Weak("spin", tailPos + Vector3.up * 1.2f, 0.7f));
                wz.Add(BossZone.Weak("pound", tailPos + Vector3.up * 1.1f, 0.8f, 1.0f));
                wz.Add(BossZone.Weak("stomp", tailPos + Vector3.up * 1.1f, 0.75f, 1.0f));
            }
        }
        protected override void OnWeak(BossZone z, LumiPlayer player)
        {
            if (TakeHit(new Vector3(tailPos.x, Top + 1.5f, tailPos.z))) LumiFx.Burst(new Vector3(tailPos.x, Top + 1.9f, tailPos.z), Hex(0xffd23f), 20);
        }
        protected override void OnHit(Vector3 from) => SetState("hit");
        protected override void Cleanup() { mound.SetActive(false); foreach (var s in segs) s.T.gameObject.SetActive(false); }
        protected override void UpdateDying(float dt)
        {
            headPos.y -= dt * 3f; Layout();
            float k = Mathf.Max(0.01f, 1 - t / 2.5f);
            var head = P_("head"); var tail = P_("tail");
            if (head != null) head.T.localScale = head.RestScale * k;
            if (tail != null) tail.T.localScale = tail.RestScale * k;
            if (UnityEngine.Random.value < dt * 20f) LumiFx.Burst(headPos, Hex(0xd8b070), 3, add: false);
            if (t > 2.5f && state != "dead") Finish();
        }
    }

    // ======================================================================
    // 7 · Tiefenschlund – Riesenkrake schwebt hoch oben; nach den Tentakel-Schlägen tragen Blasenströme zu ihm hinauf
    public class SquidBoss : LumiBossBase
    {
        class Strike { public GameObject Mesh; public Transform Piv; public float T, Warn; public Vector3 A, B; public bool Boomed; }
        readonly List<Strike> strikes = new List<Strike>();
        readonly List<LumiUpdraft> ups = new List<LumiUpdraft>();
        float h = 8.5f, orbit, next = 1f; int shots, strikesLeft; bool first;
        readonly List<Part> tents = new List<Part>();
        protected override void Init()
        {
            for (int i = 0; ; i++) { var p = P_("tent" + i); if (p == null) break; tents.Add(p); }
            transform.position = new Vector3(Center.x, Top + h, Center.z);
        }
        void Hover(float dt)
        {
            orbit += dt * 0.35f * Speed;
            bool tired = state == "tired";
            h += ((tired ? 6.5f : 8.5f) - h) * Mathf.Min(1, dt * 1.5f);
            float rr = tired ? 0 : 2.5f;
            transform.position = new Vector3(Center.x + Mathf.Cos(orbit) * rr, Top + h + Mathf.Sin(time * 1.4f) * 0.3f, Center.z + Mathf.Sin(orbit) * rr);
            for (int i = 0; i < tents.Count; i++) Rot(tents[i], x: Mathf.Sin(time * 2 + i) * 0.25f, z: Mathf.Cos(time * 1.7f + i) * 0.25f);
        }
        protected override void Idle(float dt) => Hover(dt);
        protected override void Begin() { SetState("ink"); shots = 0; next = 0.5f; }
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase; float sp = Speed;
            Hover(dt);
            FaceLerp(pl.Feet, dt * 3f);
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            switch (state)
            {
                case "ink":
                    next -= dt;
                    if (next <= 0f)
                    {
                        Orb(transform.position + Vector3.down * 1.5f, pl.Feet + new Vector3(pl.Velocity.x, 0, pl.Velocity.z) * 0.4f, 1.3f, -12f, Hex(0x3a2a6a), 0.55f, 1.3f);
                        shots++;
                        next = Mathf.Max(0.5f, 1.1f - 0.1f * ph) / sp;
                        if (shots >= 2 + ph) { SetState("slam"); strikesLeft = 2 + Mathf.Min(ph, 3); next = 0.2f; first = true; }
                    }
                    break;
                case "slam":
                    next -= dt;
                    if (next <= 0f && strikesLeft > 0)
                    {
                        strikesLeft--;
                        float b = Mathf.Atan2(pl.Feet.x - Center.x, pl.Feet.z - Center.z);
                        StrikeAt(first ? b : b + Rnd(-0.7f, 0.7f));
                        first = false;
                        next = 0.55f / sp;
                    }
                    if (strikesLeft <= 0 && strikes.Count == 0) Tired(pl);
                    break;
                case "tired":
                    Rot(P_("body"), z: Mathf.Sin(time * 2f) * 0.1f);
                    if (UnityEngine.Random.value < dt * 5f) LumiFx.Burst(transform.position + Vector3.up * 2.6f, Hex(0xffe066), 1);
                    if (t > Mathf.Max(5.0f, 7.0f - 0.4f * (ph - 1))) EndTired();
                    break;
                case "hit": if (t > 0.8f) EndTired(); break;
            }
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                var s = strikes[i]; s.T += dt;
                if (s.T < s.Warn) continue;
                float k = Mathf.Min(1, (s.T - s.Warn) / 0.15f);
                s.Mesh.SetActive(true);
                s.Piv.localRotation = Quaternion.Euler((1 - k) * -90f, 0, 0);
                if (k >= 1 && !s.Boomed) { s.Boomed = true; LumiGame.Sfx("pound"); LumiCamera.Shake(0.35f); }
                if (s.T > s.Warn + 1.2f) { Destroy(s.Mesh); strikes.RemoveAt(i); }
            }
        }
        void StrikeAt(float ang)
        {
            float warn = Mathf.Max(0.6f, 1.0f - 0.08f * Phase) / Speed;
            const float r0 = 1.5f, len = 12f;
            Vector3 dirv = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang));
            Vector3 mid = Center + dirv * (r0 + len / 2); mid.y = Top + 0.05f;
            var plane = LumiFx.Quad(transform.parent, Hex(0xff4070));
            plane.transform.position = mid; plane.transform.rotation = Quaternion.Euler(90, ang * Mathf.Rad2Deg, 0); plane.transform.localScale = new Vector3(1.9f, len, 1);
            float pt = 0f;
            AddEffect(dt => { pt += dt; LumiFx.Glow(plane, Hex(0xff4070), 0.6f + Mathf.Abs(Mathf.Sin(pt * 12f)) * 1.8f); if (pt > warn) { Destroy(plane); return true; } return false; });
            var g = new GameObject("Tentakel"); g.transform.SetParent(transform.parent, false);
            g.transform.position = new Vector3(Center.x, Top + 0.7f, Center.z) + dirv * r0;
            g.transform.rotation = Quaternion.LookRotation(dirv);
            var piv = new GameObject("Gelenk").transform; piv.SetParent(g.transform, false);
            var tube = LumiFx.Cone(piv, Vector3.zero, 0.75f, len, Hex(0x6a4c99), 0.4f);
            tube.transform.localRotation = Quaternion.Euler(90, 0, 0);
            g.SetActive(false);
            Vector3 a = g.transform.position, b2 = a + dirv * len;
            strikes.Add(new Strike { Mesh = g, Piv = piv, Warn = warn, A = a, B = b2 });
        }
        void Tired(LumiPlayer pl)
        {
            SetState("tired");
            LumiGame.Sfx("heart");
            float b = Mathf.Atan2(pl.Feet.x - Center.x, pl.Feet.z - Center.z);
            foreach (var off in new[] { -0.6f, 0.6f })
            {
                Vector3 at = new Vector3(Center.x + Mathf.Sin(b + off) * 4.4f, Top - 1f, Center.z + Mathf.Cos(b + off) * 4.4f);
                var u = Spawn<LumiUpdraft>("Blasenstrom", transform.parent, at);
                u.R = 1.6f; u.Y0 = Top - 1f; u.Y1 = Top + 12f; u.Strength = 58f;
                ups.Add(u);
            }
            G.Toast(LumiText.T("hints.boss_coral_up"), 2.5f);
        }
        void EndTired()
        {
            foreach (var u in ups) if (u) Destroy(u.gameObject);
            ups.Clear();
            Rot(P_("body"), z: 0f);
            SetState("ink"); shots = 0; next = 0.8f;
        }
        protected override void Zones()
        {
            base.Zones();
            Vector3 c = transform.position;
            if (state == "tired") wz.Add(BossZone.Weak("stomp", c, 2.2f, 2.4f));
            else if (state != "hit" && state != "wait")
            {
                hz.Add(BossZone.Ell(c, 2.2f, 2.4f));
                hz.Add(BossZone.Capsule(c + Vector3.down * 2f, c + Vector3.down * 5f, 1.5f));
            }
            foreach (var s in strikes) if (s.T >= s.Warn + 0.1f) hz.Add(BossZone.Capsule(s.A, s.B, 0.65f));
        }
        protected override void OnHit(Vector3 from) => SetState("hit");
        protected override void OnDefeat() { foreach (var u in ups) if (u) Destroy(u.gameObject); ups.Clear(); }
        protected override void Cleanup() { OnDefeat(); foreach (var s in strikes) Destroy(s.Mesh); strikes.Clear(); }
    }

    // ======================================================================
    // 8 · Graf Nebelmaul – Finale in drei Phasen: klassisch → Doppelgänger → Sturm
    public class FinalBoss : LumiBossBase
    {
        class Clone { public GameObject Mesh; public float Off; }
        readonly List<Clone> clones = new List<Clone>(); readonly List<GameObject> shadows = new List<GameObject>();
        float angle, throwT, vy; int throws; Solid sol;
        int Stage => Hp > MaxHp - 2 ? 1 : Hp > 2 ? 2 : 3;
        protected override void Init()
        {
            transform.position = new Vector3(Center.x, Top + 8f, Center.z);
            sol = MakeSolid(2.0f, 2.2f);
        }
        void Anim(float dt)
        {
            var puffs = P_("puffs"); if (puffs != null) Rot(puffs, y: puffs.Euler.y + dt * 0.6f);
            var gem = P_("gem"); if (gem != null) Rot(gem, y: gem.Euler.y + dt * 1.5f);
            for (int i = 0; i < 2; i++) { var hnd = P_("hand" + i); if (hnd != null) { var lp = hnd.T.localPosition; lp.y = 1.6f + Mathf.Sin(time * 2 + i * 2) * 0.3f; hnd.T.localPosition = lp; } }
        }
        protected override void Idle(float dt) { var p = transform.position; p.y = Top + 8 + Mathf.Sin(time) * 0.5f; transform.position = p; Anim(dt); }
        protected override void Begin() => StartHover();
        void StartHover()
        {
            SetState("hover"); throws = 0; throwT = 0.8f;
            if (Stage == 2 && clones.Count == 0) MakeClones();
        }
        void MakeClones()
        {
            for (int i = 0; i < 2; i++)
            {
                var g = Instantiate(model.gameObject, transform.parent);
                g.name = "Doppelgänger";
                g.transform.position = transform.position; g.transform.rotation = transform.rotation;
                // Doppelgänger: Edelstein grau (ohne Leuchten)
                var gemT = g.transform.Find("Teil_body/Teil_gem") ?? FindDeep(g.transform, "Teil_gem");
                if (gemT) U.Tint(gemT.gameObject, Hex(0x5a5a6a));
                clones.Add(new Clone { Mesh = g, Off = (i == 1 ? 1 : -1) * Mathf.PI * 2 / 3 });
            }
            LumiGame.Sfx("bossroar");
            LumiFx.Burst(transform.position + Vector3.up * 2, Hex(0x8f78c0), 30, add: false);
            G.Toast(LumiText.T("hints.boss_fog_clones"), 3.5f);
        }
        static Transform FindDeep(Transform t, string n) { foreach (Transform c in t) { if (c.name == n) return c; var r = FindDeep(c, n); if (r) return r; } return null; }
        GameObject Shadow(float x, float z) => LumiFx.Ring(transform.parent, new Vector3(x, Top + 0.05f, z), 0f, 2.6f, new Color(0.05f, 0.03f, 0.08f));
        protected override void Tick(float dt, LumiPlayer pl)
        {
            int ph = Phase, st = Stage; float sp = Speed; Vector3 c = Center;
            Anim(dt);
            FaceLerp(pl.Feet, dt * 3f);
            float rollZ = 0f;
            Vector3 pos = transform.position;
            switch (state)
            {
                case "hover":
                    {
                        angle += dt * (0.4f + ph * 0.12f) * sp;
                        const float R = 6.5f;
                        float tx = c.x + Mathf.Cos(angle) * R, tz = c.z + Mathf.Sin(angle) * R;
                        pos.x += (tx - pos.x) * Mathf.Min(1, dt * 2); pos.z += (tz - pos.z) * Mathf.Min(1, dt * 2);
                        pos.y += (Top + 7.5f + Mathf.Sin(time * 2) * 0.6f - pos.y) * Mathf.Min(1, dt * 3);
                        foreach (var cl in clones)
                        {
                            float a = angle + cl.Off;
                            cl.Mesh.transform.position = Vector3.Lerp(cl.Mesh.transform.position, new Vector3(c.x + Mathf.Cos(a) * R, pos.y, c.z + Mathf.Sin(a) * R), Mathf.Min(1, dt * 2));
                            cl.Mesh.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
                        }
                        throwT -= dt;
                        if (throwT <= 0f)
                        {
                            Vector3 lead = new Vector3(pl.Velocity.x, 0, pl.Velocity.z) * 0.35f;
                            Orb(pos + Vector3.up * 2, pl.Feet + lead, 1.25f);
                            if (throws % 2 == 0) foreach (var cl in clones) Orb(cl.Mesh.transform.position + Vector3.up * 2, ClampArena(pl.Feet + new Vector3(Rnd(-3, 3), 0, Rnd(-3, 3))), 1.35f);
                            if (st == 3 && throws % 2 == 1)
                                for (int i = 0; i < 4; i++)
                                {
                                    Vector3 tp = ClampArena(pl.Feet + new Vector3(Rnd(-6, 6), 0, Rnd(-6, 6)));
                                    Orb(tp + Vector3.up * 15, tp, 1.2f, 0f, null, 0.5f, 1.2f);
                                }
                            throws++;
                            throwT = Mathf.Max(0.55f, 1.6f - 0.25f * ph) / sp;
                            if (throws >= 2 + Mathf.Min(ph, 4)) SetState("warn");
                        }
                        break;
                    }
                case "warn":
                    {
                        float k = Mathf.Min(1, dt * 4);
                        Vector3 tgt = ClampArena(pl.Feet, 3);
                        pos.x += (tgt.x - pos.x) * k; pos.z += (tgt.z - pos.z) * k; pos.y += (Top + 9 - pos.y) * k;
                        if (shadows.Count == 0) { shadows.Add(Shadow(pos.x, pos.z)); foreach (var cl in clones) shadows.Add(Shadow(cl.Mesh.transform.position.x, cl.Mesh.transform.position.z)); }
                        shadows[0].transform.position = new Vector3(pos.x, Top + 0.05f, pos.z);
                        for (int i = 0; i < clones.Count; i++)
                        {
                            var cl = clones[i];
                            Vector3 side = new Vector3(-(tgt.z - c.z), 0, tgt.x - c.x).normalized * (i == 1 ? 5 : -5);
                            Vector3 ct = ClampArena(tgt + side, 3);
                            var cp = cl.Mesh.transform.position;
                            cp.x += (ct.x - cp.x) * k; cp.z += (ct.z - cp.z) * k; cp.y += (Top + 9 - cp.y) * k;
                            cl.Mesh.transform.position = cp;
                            if (i + 1 < shadows.Count) shadows[i + 1].transform.position = new Vector3(cp.x, Top + 0.05f, cp.z);
                        }
                        foreach (var s in shadows) s.transform.localScale = Vector3.one * (0.85f + Mathf.Min(0.3f, t * 0.25f) + Mathf.Sin(t * 20f) * 0.03f);
                        if (t > Mathf.Max(0.65f, 1.3f - 0.12f * ph)) { SetState("slam"); vy = 0f; }
                        break;
                    }
                case "slam":
                    vy -= 80f * dt;
                    pos.y += vy * dt;
                    foreach (var cl in clones) { var cp = cl.Mesh.transform.position; cp.y = pos.y; cl.Mesh.transform.position = cp; }
                    if (pos.y <= Top)
                    {
                        pos.y = Top;
                        foreach (var s in shadows) Destroy(s);
                        shadows.Clear();
                        LumiGame.Sfx("pound"); LumiCamera.Shake(0.6f);
                        float life = Mathf.Max(0.75f, 1.3f - 0.12f * ph) / Mathf.Sqrt(sp);
                        Wave(pos.x, pos.z, life);
                        if (st == 3) { float w = 0f; float x = pos.x, z = pos.z; AddEffect(d => { w += d; if (w > 0.45f) { if (Active) Wave(x, z, life); return true; } return false; }); }
                        foreach (var cl in clones)
                        {
                            var cp = cl.Mesh.transform.position; cp.y = Top;
                            Wave(cp.x, cp.z, life * 0.8f, 2.5f, 9f, Hex(0x8f78c0));
                            LumiFx.Burst(cp + Vector3.up * 2, Hex(0x8f78c0), 26, add: false);
                            Destroy(cl.Mesh);
                        }
                        clones.Clear();
                        PlaceSolid(sol, pos.x, pos.z, 2.2f);
                        SetState("dazed");
                        if (ph >= 2) Minions("nebling", Mathf.Min(3, ph - 1));
                    }
                    break;
                case "dazed":
                    rollZ = Mathf.Sin(t * 6f) * 0.08f;
                    if (t > Mathf.Max(2.0f, 3.6f - Phase * 0.3f)) { sol.Disabled = true; SetState("rise"); }
                    break;
                case "rise":
                    pos.y += (Top + 7.5f - pos.y) * Mathf.Min(1, dt * 2.5f);
                    if (t > 1.2f) StartHover();
                    break;
                case "hit":
                    pos.y += (Top + 8 - pos.y) * Mathf.Min(1, dt * 3);
                    rollZ = Mathf.Sin(t * 20f) * 0.15f * Mathf.Max(0, 1 - t);
                    if (t > 1.4f) { LumiGame.Sfx("bossroar"); StartHover(); }
                    break;
            }
            transform.position = pos;
            SetRootRot(transform, yawDeg, 0f, rollZ);
        }
        protected override void Zones()
        {
            base.Zones();
            Vector3 p = transform.position; float cy = p.y + 2.2f;
            if (state == "dazed") { wz.Add(BossZone.Weak("stomp", new Vector3(p.x, cy, p.z), 2.3f, 2.12f)); return; }
            if (state == "hover" || state == "warn" || state == "slam" || state == "rise")
            {
                hz.Add(BossZone.Ell(new Vector3(p.x, cy, p.z), 2.3f, 2.12f));
                for (int i = 0; i < 2; i++) { var hnd = P_("hand" + i); if (hnd != null) hz.Add(BossZone.Ell(hnd.T.position, 0.7f)); }
                foreach (var cl in clones) { var cp = cl.Mesh.transform.position; hz.Add(BossZone.Ell(new Vector3(cp.x, cp.y + 2.2f, cp.z), 2.3f, 2.12f)); }
            }
        }
        protected override void OnHit(Vector3 from) { SetState("hit"); sol.Disabled = true; }
        protected override void Cleanup() { foreach (var cl in clones) Destroy(cl.Mesh); clones.Clear(); foreach (var s in shadows) Destroy(s); shadows.Clear(); }
    }
}
