// Quests in der offenen Welt – 1:1 nach src/quests.js: 6 Glimmlinge pro Reich, 8 Arten
// (Sammeln, Post, Wettlauf, Fangen, Nebel vertreiben, Laternen, Verirrte Kleine, Aussichtspunkt).
// Belohnung: Mondsplitter „q<i>“ + 25 Funken. Immer eine Quest aktiv, goldene Lichtsäule zeigt das Ziel.
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public class LumiQuests
    {
        public static readonly string[] Names = { "Pip", "Mora", "Fenn", "Lio", "Tuva", "Bramm", "Kiri", "Odo", "Nell", "Rumo", "Sisi", "Taro", "Ulla", "Vix", "Wim", "Yara",
            "Zeno", "Ilka", "Juno", "Kalle", "Mika", "Ronja", "Ole", "Fips", "Lotti", "Bo", "Edda", "Quinn", "Hanno", "Pia", "Tilo", "Greta",
            "Jasper", "Maja", "Nino", "Rike", "Sven", "Ylvi", "Anouk", "Benno", "Cleo", "Dag", "Elin", "Fritz", "Hedda", "Ivo", "Klara", "Lenz" };
        public const int PerKingdom = 6;
        public static string QuestName(int w, int i) => Names[(w * PerKingdom + i) % Names.Length];

        public class Item { public GameObject Obj; public Vector3 Pos; public bool Taken, Lit, Follow, Home; public float Base; }
        public class Quest
        {
            public int I; public string Type, Name; public Dictionary<string, object> O;
            public string State = "open"; public bool Ready, Running;
            public int N, M; public float T, Limit;
            public List<Item> Items = new List<Item>();
            public GameObject Parcel, Receiver, Mark; public Item Critter; public Vector3 CVel; public float Hop, Cool;
            public List<LumiEnemy> Enemies;
            public Vector3 Giver;
        }

        readonly LumiGame g; readonly int w; readonly Transform level;
        public readonly List<Quest> List = new List<Quest>();
        public Quest Active;
        GameObject beam; float time;

        public LumiQuests(LumiGame game, int world, Transform levelRoot, List<object> data)
        {
            g = game; w = world; level = levelRoot;
            beam = U.Shape(PrimitiveType.Cylinder, level, Vector3.zero, new Vector3(0.35f, 70f, 0.35f), new Color(1f, 0.83f, 0.42f));
            U.Tint(beam, new Color(1f, 0.83f, 0.42f), 2f);
            beam.SetActive(false);
            foreach (var v in data)
            {
                var o = U.Obj(v);
                var q = new Quest { I = (int)U.Num(o, "i"), Type = U.Str(o, "type"), O = U.Obj(o, "o") };
                q.Name = U.Str(o, "name", QuestName(w, q.I));
                q.Giver = Pos(U.Obj(q.O, "giver"));
                q.State = IsDone(q.I) ? "done" : "open";
                // Ausrufezeichen über offenen Quests
                q.Mark = U.Shape(PrimitiveType.Capsule, level, q.Giver + Vector3.up * 2.1f, new Vector3(0.18f, 0.5f, 0.18f), new Color(1f, 0.82f, 0.25f));
                U.Tint(q.Mark, new Color(1f, 0.63f, 0f), 2f);
                List.Add(q);
                // erledigt, aber Splitter noch nicht eingesammelt: wartet beim Auftraggeber
                if (q.State == "done") g.SpawnMoon(q.Giver + new Vector3(1.2f, 1.6f, 0), "q" + q.I);
            }
        }

        static Vector3 Pos(Dictionary<string, object> o) => o == null ? Vector3.zero : U.ToU(U.Num(o, "x"), U.Num(o, "y"), U.Num(o, "z"));
        bool IsDone(int i) => g.Save.quests.Contains($"{w}-{i}");
        static string T(string k, params object[] kv) => LumiText.T(k, kv);

        GameObject Model(string name, Vector3 at, Color fallback, float size = 0.5f)
        {
            var m = U.Model("Models/" + name, level);
            if (!m) m = U.Shape(PrimitiveType.Sphere, level, Vector3.zero, Vector3.one * size, fallback);
            m.transform.position = at;
            return m;
        }

        /// Gespräch mit einem Auftraggeber → Text für den Dialog
        public string Talk(int i)
        {
            var q = List.Find(x => x.I == i);
            if (q == null) return "";
            if (q.State == "done") return T("quest.thanks");
            if (q.State == "active")
            {
                if (q.Ready) { Complete(q); return T($"quest.{q.Type}.done"); }
                return T("quest.remind", "n", q.N, "m", q.M);
            }
            if (Active != null && Active != q) Cancel(Active, true);
            Start(q);
            return T($"quest.{q.Type}.offer", "n", q.M, "s", q.Limit > 0 ? Mathf.RoundToInt(q.Limit) : 0, "name", QuestName(w, q.I + 3));
        }

        void Start(Quest q)
        {
            var o = q.O;
            q.State = "active"; q.N = 0; q.Ready = false; q.T = 0; q.Items = new List<Item>();
            Active = q;
            switch (q.Type)
            {
                case "collect":
                    foreach (var v in U.Arr(o, "spots")) { var p = Pos(U.Obj(v)) + Vector3.up * 1.1f; q.Items.Add(new Item { Obj = Model("QBerry", p, new Color(1f, 0.35f, 0.54f), 0.52f), Pos = p, Base = p.y }); }
                    q.M = q.Items.Count; break;
                case "deliver":
                    {
                        q.M = 1;
                        q.Parcel = Model("QParcel", g.Player.Feet, new Color(0.78f, 0.58f, 0.35f));
                        var to = Pos(U.Obj(o, "target"));
                        q.Receiver = U.Model("Models/Glimmling0", level) ?? U.Shape(PrimitiveType.Capsule, level, Vector3.zero, new Vector3(0.7f, 1.4f, 0.7f), new Color(1f, 0.95f, 0.84f));
                        q.Receiver.transform.position = to;
                        break;
                    }
                case "race":
                    { q.M = 1; q.Limit = (float)U.Num(o, "limit", 30); var p = Pos(U.Obj(o, "target")); q.Items.Add(new Item { Obj = Model("QFlag", p, new Color(1f, 0.82f, 0.25f)), Pos = p }); break; }
                case "catch":
                    {
                        q.M = 3; var a = Pos(U.Obj(o, "area"));
                        q.Critter = new Item { Obj = Model("QWusel", a, new Color(1f, 0.88f, 0.4f)), Pos = a }; q.CVel = Vector3.zero; q.Hop = 0; q.Cool = 0;
                        break;
                    }
                case "defeat":
                    {
                        var ao = U.Obj(o, "area"); var a = Pos(ao); float r = (float)U.Num(ao, "r", 6);
                        string[] types = { "nebling", "nebling", "flatterling", "dornling", "nebling" };
                        q.Enemies = new List<LumiEnemy>();
                        for (int k = 0; k < types.Length; k++)
                        {
                            float ang = k / (float)types.Length * Mathf.PI * 2;
                            q.Enemies.Add(g.SpawnEnemy(types[k], a + new Vector3(Mathf.Cos(ang) * r * 0.45f, 0, Mathf.Sin(ang) * r * 0.45f), r * 0.3f));
                        }
                        q.M = q.Enemies.Count;
                        var ring = LumiFx.Ring(level, a + Vector3.up * 0.15f, r * 0.8f - 0.25f, r * 0.8f + 0.25f, new Color(0.42f, 0.3f, 0.6f));
                        LumiFx.Glow(ring, new Color(0.42f, 0.3f, 0.6f), 1.5f);
                        q.Items.Add(new Item { Obj = ring, Pos = a });
                        break;
                    }
                case "lanterns":
                    q.Limit = (float)U.Num(o, "limit", 60); q.Running = false;
                    foreach (var v in U.Arr(o, "spots")) { var p = Pos(U.Obj(v)); q.Items.Add(new Item { Obj = Model("QLantern", p, new Color(0.4f, 0.3f, 0.25f)), Pos = p }); }
                    q.M = q.Items.Count; break;
                case "lost":
                    foreach (var v in U.Arr(o, "spots"))
                    {
                        var p = Pos(U.Obj(v));
                        var c = Model("Glimmling" + ((q.I + q.Items.Count + 2) % 6), p, new Color(0.7f, 0.9f, 1f));
                        c.transform.localScale = Vector3.one * 0.55f;
                        q.Items.Add(new Item { Obj = c, Pos = p });
                    }
                    q.M = q.Items.Count; break;
                case "view":
                    { q.M = 1; var p = Pos(U.Obj(o, "target")); q.Items.Add(new Item { Obj = Model("QTelescope", p, new Color(0.9f, 0.75f, 0.45f)), Pos = p }); break; }
            }
            LumiGame.Sfx("confirm");
        }

        public void Cancel(Quest q, bool silent = false)
        {
            foreach (var it in q.Items) if (it.Obj) Object.Destroy(it.Obj);
            if (q.Parcel) Object.Destroy(q.Parcel);
            if (q.Critter != null && q.Critter.Obj) Object.Destroy(q.Critter.Obj);
            if (q.Receiver) Object.Destroy(q.Receiver);
            if (q.Enemies != null) { foreach (var e in q.Enemies) if (e && e.Alive) Object.Destroy(e.gameObject); q.Enemies = null; }
            q.Items.Clear(); q.State = "open"; q.Ready = false; q.Critter = null;
            if (Active == q) Active = null;
            if (!silent) g.Toast(T("quest.failed"), 2.5f);
        }

        void ObjectiveMet(Quest q)
        {
            bool back = q.Type == "collect" || q.Type == "catch" || q.Type == "lost";
            if (back) { q.Ready = true; g.Toast(T("quest.returnTo", "name", q.Name), 3f); LumiGame.Sfx("oneup"); return; }
            Complete(q);
        }

        void Complete(Quest q)
        {
            q.State = "done"; q.Ready = false;
            if (!g.Save.quests.Contains($"{w}-{q.I}")) g.Save.quests.Add($"{w}-{q.I}");
            foreach (var it in q.Items) if (it.Obj && q.Type != "lanterns" && q.Type != "lost") Object.Destroy(it.Obj);
            if (q.Parcel) Object.Destroy(q.Parcel);
            if (q.Critter != null && q.Critter.Obj) Object.Destroy(q.Critter.Obj);
            Active = null;
            Vector3 where = q.Type == "race" || q.Type == "view" ? Pos(U.Obj(q.O, "target"))
                          : q.Type == "defeat" ? Pos(U.Obj(q.O, "area"))
                          : q.Type == "deliver" ? Pos(U.Obj(q.O, "target")) : q.Giver;
            g.SpawnMoon(where + new Vector3(1.2f, 1.8f, 0), "q" + q.I);
            g.AddSparks(25);
            g.Banner(T("quest.complete"), T($"quest.{q.Type}.title"));
            LumiGame.Sfx("clear");
            g.Save.Store();
        }

        // ---------- Anzeige ----------
        public (string title, string goal) Tracker(Quest q)
        {
            string title = $"{q.Name}: {T($"quest.{q.Type}.title")}";
            string goal = q.Ready ? T("quest.returnTo", "name", q.Name)
                        : q.Type == "deliver" ? T("quest.deliver.goal", "name", QuestName(w, q.I + 3))
                        : T($"quest.{q.Type}.goal", "n", q.N, "m", q.M);
            return (title, goal);
        }
        public float? RaceLeft => Active != null && (Active.Type == "race" || (Active.Type == "lanterns" && Active.Running)) ? Mathf.Max(0, Active.Limit - Active.T) : (float?)null;

        Vector3? TargetOf(Quest q)
        {
            if (q == null) return null;
            if (q.Ready) return q.Giver;
            switch (q.Type)
            {
                case "collect": { var it = q.Items.Find(x => !x.Taken); return it != null ? it.Pos : (Vector3?)null; }
                case "deliver": case "race": case "view": return Pos(U.Obj(q.O, "target"));
                case "catch": return q.Critter?.Pos;
                case "defeat": return Pos(U.Obj(q.O, "area"));
                case "lanterns": { var it = q.Items.Find(x => !x.Lit); return it != null ? it.Pos : (Vector3?)null; }
                case "lost": { var it = q.Items.Find(x => !x.Follow && !x.Home); return it != null ? it.Pos : q.Giver; }
            }
            return null;
        }

        public void OnRespawn()
        {
            var q = Active;
            if (q != null && (q.Type == "race" || q.Type == "deliver")) Cancel(q);
        }

        // ---------- Ablauf ----------
        public void Update(float dt, LumiPlayer player)
        {
            time += dt;
            float t = time; Vector3 p = player.Feet;
            foreach (var q in List)
            {
                if (!q.Mark) continue;
                q.Mark.SetActive(q.State != "done" && !(q.State == "active" && !q.Ready));
                q.Mark.transform.position = q.Giver + Vector3.up * (2.1f + Mathf.Sin(t * 3 + q.I) * 0.12f);
            }
            var a = Active;
            var tgt = TargetOf(a);
            beam.SetActive(tgt.HasValue);
            if (tgt.HasValue) beam.transform.position = tgt.Value + Vector3.up * 35f;
            if (a == null) return;
            bool Near(Vector3 pos, float r) => (p.x - pos.x) * (p.x - pos.x) + (p.z - pos.z) * (p.z - pos.z) < r * r && Mathf.Abs(p.y + 0.6f - pos.y) < 2.2f;
            switch (a.Type)
            {
                case "collect":
                    foreach (var it in a.Items)
                    {
                        if (it.Taken) continue;
                        it.Obj.transform.position = new Vector3(it.Pos.x, it.Base + Mathf.Sin(t * 2.5f + it.Pos.x) * 0.15f, it.Pos.z);
                        it.Obj.transform.rotation = Quaternion.Euler(0, t * 2 * Mathf.Rad2Deg, 0);
                        if (Near(it.Pos, 1.0f)) { it.Taken = true; it.Obj.SetActive(false); a.N++; LumiGame.Sfx("heart"); LumiFx.Burst(it.Pos, new Color(1f, 0.48f, 0.66f), 10); }
                    }
                    if (a.N >= a.M && !a.Ready) ObjectiveMet(a);
                    break;
                case "deliver":
                    {
                        a.Parcel.transform.position = p + Vector3.up * (1.75f + Mathf.Sin(t * 4) * 0.05f);
                        a.Parcel.transform.rotation = player.transform.rotation;
                        var to = Pos(U.Obj(a.O, "target"));
                        if (Near(to + Vector3.up * 0.6f, 2.0f)) { a.N = 1; Complete(a); }
                        break;
                    }
                case "race":
                    {
                        a.T += dt;
                        var to = Pos(U.Obj(a.O, "target"));
                        if (Near(to + Vector3.up * 0.6f, 1.8f)) { a.N = 1; Complete(a); }
                        else if (a.Limit - a.T <= 0) Cancel(a);
                        break;
                    }
                case "catch":
                    {
                        var c = a.Critter; var ao = U.Obj(a.O, "area"); var ar = Pos(ao); float rr = (float)U.Num(ao, "r", 6);
                        a.Cool -= dt; a.Hop += dt * 9;
                        float dx = c.Pos.x - p.x, dz = c.Pos.z - p.z, d = Mathf.Max(0.0001f, Mathf.Sqrt(dx * dx + dz * dz));
                        if (d < 4.5f && Mathf.Abs(p.y - ar.y) < 2) { a.CVel.x += dx / d * 30 * dt; a.CVel.z += dz / d * 30 * dt; }
                        a.CVel.x += (Random.value - 0.5f) * 6 * dt; a.CVel.z += (Random.value - 0.5f) * 6 * dt;
                        float sp = new Vector2(a.CVel.x, a.CVel.z).magnitude, max = 6.2f;
                        if (sp > max) { a.CVel.x *= max / sp; a.CVel.z *= max / sp; }
                        a.CVel *= 1 - dt * 1.5f;
                        c.Pos.x += a.CVel.x * dt; c.Pos.z += a.CVel.z * dt;
                        float ex = c.Pos.x - ar.x, ez = c.Pos.z - ar.z, el = Mathf.Sqrt(ex * ex + ez * ez), lim = rr - 1.2f;
                        if (el > lim) { c.Pos.x = ar.x + ex / el * lim; c.Pos.z = ar.z + ez / el * lim; float vn = (a.CVel.x * ex + a.CVel.z * ez) / el; if (vn > 0) { a.CVel.x -= vn * ex / el * 1.6f; a.CVel.z -= vn * ez / el * 1.6f; } }
                        c.Pos.y = ar.y + Mathf.Abs(Mathf.Sin(a.Hop)) * 0.35f;
                        c.Obj.transform.position = c.Pos;
                        if (new Vector2(a.CVel.x, a.CVel.z).sqrMagnitude > 0.01f) c.Obj.transform.rotation = Quaternion.LookRotation(new Vector3(a.CVel.x, 0, a.CVel.z));
                        if (a.Cool <= 0 && d < 1.1f && Mathf.Abs(p.y - ar.y) < 1.6f)
                        {
                            a.N++; a.Cool = 1.2f; LumiGame.Sfx("stomp");
                            LumiFx.Burst(c.Pos + Vector3.up * 0.4f, new Color(1f, 0.88f, 0.4f), 16);
                            if (a.N >= a.M) { c.Obj.SetActive(false); ObjectiveMet(a); }
                            else
                            {
                                float ang = Random.value * Mathf.PI * 2, r2 = rr * 0.6f;
                                c.Pos = new Vector3(ar.x + Mathf.Cos(ang) * r2, ar.y, ar.z + Mathf.Sin(ang) * r2); a.CVel = Vector3.zero;
                                g.Toast(T("quest.catch.again", "n", a.M - a.N), 1.6f);
                            }
                        }
                        break;
                    }
                case "defeat":
                    {
                        int n = 0; foreach (var e in a.Enemies) if (!e || !e.Alive) n++;
                        a.N = n;
                        if (a.Items.Count > 0 && a.Items[0].Obj) a.Items[0].Obj.transform.rotation = Quaternion.Euler(0, t * 0.4f * Mathf.Rad2Deg, 0);
                        if (a.N >= a.M) Complete(a);
                        break;
                    }
                case "lanterns":
                    if (a.Running)
                    {
                        a.T += dt;
                        if (a.Limit - a.T <= 0)
                        {
                            foreach (var it in a.Items) { it.Lit = false; U.Tint(it.Obj, new Color(0.54f, 0.54f, 0.6f)); LumiFx.Glow(it.Obj, Color.black, 0); }
                            a.N = 0; a.Running = false; a.T = 0;
                            g.Toast(T("quest.lanterns.out"), 2.5f); LumiGame.Sfx("hurt");
                        }
                    }
                    foreach (var it in a.Items)
                    {
                        if (it.Lit || !Near(it.Pos + Vector3.up * 0.6f, 1.3f)) continue;
                        it.Lit = true; a.N++; a.Running = true;
                        LumiFx.Glow(it.Obj, new Color(1f, 0.63f, 0.25f), 2.5f);
                        LumiGame.Sfx("checkpoint");
                        LumiFx.Burst(it.Pos + Vector3.up * 1.8f, new Color(1f, 0.83f, 0.42f), 14);
                    }
                    if (a.N >= a.M) Complete(a);
                    break;
                case "lost":
                    {
                        int k = 0;
                        Vector3 fwd = player.transform.forward; fwd.y = 0; fwd.Normalize();
                        foreach (var it in a.Items)
                        {
                            if (it.Home) continue;
                            if (!it.Follow && Near(it.Pos, 1.2f)) { it.Follow = true; LumiGame.Sfx("heart"); g.Toast(T("quest.lost.found"), 1.6f); }
                            if (it.Follow)
                            {
                                k++;
                                float dist = 1.0f + k * 0.7f;
                                Vector3 tp = p - fwd * dist;
                                it.Pos.x += (tp.x - it.Pos.x) * Mathf.Min(1, dt * 4); it.Pos.z += (tp.z - it.Pos.z) * Mathf.Min(1, dt * 4);
                                it.Pos.y += (p.y + 0.2f + Mathf.Abs(Mathf.Sin(t * 6 + k)) * 0.15f - it.Pos.y) * Mathf.Min(1, dt * 6);
                                it.Obj.transform.rotation = player.transform.rotation;
                                var gv = a.Giver;
                                if ((it.Pos.x - gv.x) * (it.Pos.x - gv.x) + (it.Pos.z - gv.z) * (it.Pos.z - gv.z) < 16 && Mathf.Abs(it.Pos.y - gv.y) < 2.5f)
                                {
                                    it.Home = true; it.Follow = false; a.N++;
                                    float an = a.N * 1.3f;
                                    it.Pos = new Vector3(gv.x + Mathf.Cos(an) * 1.4f, gv.y, gv.z + Mathf.Sin(an) * 1.4f);
                                    LumiGame.Sfx("oneup");
                                }
                            }
                            it.Obj.transform.position = it.Pos;
                        }
                        if (a.N >= a.M && !a.Ready) { a.Ready = true; g.Toast(T("quest.returnTo", "name", a.Name), 3f); }
                        break;
                    }
                case "view":
                    if (Near(Pos(U.Obj(a.O, "target")) + Vector3.up * 0.6f, 1.5f)) { a.N = 1; Complete(a); }
                    break;
            }
        }
    }
}
