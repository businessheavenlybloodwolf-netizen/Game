// Zwischensequenz-Regie – nach src/cutscene.js: zu jeder Dialogzeile eine Kameraeinstellung (Rundflug, Nahaufnahme,
// Zwei-Personen-Einstellung …), weiche Übergänge, am Ende weich zurück in die Spielkamera. Kinobalken, HUD aus.
// Szenen: intro, arrive, after, ending, talk. Die Kameramathematik rechnet wie im Web in Web-Koordinaten (W() spiegelt X).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    [DefaultExecutionOrder(200)] // nach LumiCamera (100): überschreibt die Spielkamera
    public class LumiDirector : MonoBehaviour
    {
        public static LumiDirector Instance;
        public static bool Active => Instance != null && Instance.active;

        delegate void CamFn(float t, out Vector3 pos, out Vector3 look); // Web-Koordinaten
        class Shot { public Action Enter, Exit; public Action<float, float> Tick; public CamFn Cam; public bool Cut; public float Blend = 1.2f; }

        bool active; List<Shot> shots = new List<Shot>(); Shot shot;
        float t, blendT, blendDur = 1.2f, outT, bars;
        Vector3 camPos, camLook, fromPos, fromLook, outPos, outLook; // Unity-Koordinaten
        Transform props; readonly List<Func<float, bool>> tickers = new List<Func<float, bool>>(); readonly List<Action> cleanups = new List<Action>();
        GameObject elvaObj; float sat = 1f; Coroutine satCo;

        static readonly int[] WorldColor = { 0x7fd06a, 0x8ff3ff, 0xffd28a, 0xff7a2a, 0xbfe8ff, 0xf2c96a, 0x6fe8d8, 0xc59bff };

        void Awake() { Instance = this; }

        LumiGame G => LumiGame.Instance;
        LumiPlayer P => G.Player;
        Camera Cam => G.Cam;

        // ---------- Web ↔ Unity ----------
        static Vector3 W(Vector3 v) => new Vector3(-v.x, v.y, v.z);
        static Vector3 W(float x, float y, float z) => new Vector3(-x, y, z);
        Vector3 PW => W(P.Feet);                                             // Lumis Position in Web-Koordinaten
        float Facing { get => -P.transform.eulerAngles.y * Mathf.Deg2Rad; set => P.transform.rotation = Quaternion.Euler(0, -value * Mathf.Rad2Deg, 0); }
        void Face(Vector3 webTarget) { var p = PW; Facing = Mathf.Atan2(webTarget.x - p.x, webTarget.z - p.z); }
        static float Ease(float k) => k * k * (3 - 2 * k);
        static float C01(float x) => Mathf.Clamp01(x);

        // ---------- Steuerung ----------
        public void StartScene(string scene, List<object> lines, int w, Vector3? opt = null)
        {
            Stop(true);
            active = true;
            props = new GameObject("Zwischensequenz").transform;
            props.SetParent(G.LevelRoot, false);
            tickers.Clear(); cleanups.Clear();
            camPos = Cam.transform.position; camLook = camPos + Cam.transform.forward * 10f;
            shots = Build(scene, lines ?? new List<object>(), w, opt);
            shot = null;
        }

        public void Next(int i)
        {
            if (!active || shots.Count == 0) return;
            var s = shots[Mathf.Min(i, shots.Count - 1)];
            shot?.Exit?.Invoke();
            shot = s; t = 0;
            fromPos = camPos; fromLook = camLook;
            blendT = s.Cut ? 99f : 0f;
            blendDur = s.Blend;
            s.Enter?.Invoke();
        }

        public void Stop(bool silent = false)
        {
            if (!active) return;
            shot?.Exit?.Invoke();
            foreach (var f in cleanups) f(); cleanups.Clear();
            if (props) Destroy(props.gameObject);
            tickers.Clear();
            elvaObj = null;
            LumiGraphics.FogFar(0f);
            SatTo(1f, 1.2f);
            P.transform.localScale = Vector3.one;
            active = false; shot = null; shots.Clear();
            if (!silent) { outT = 0.9f; outPos = camPos; outLook = camLook; }
        }

        void Update()
        {
            bars = Mathf.MoveTowards(bars, active ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            if (!active) return;
            float dt = Time.deltaTime;
            t += dt; blendT += dt;
            for (int i = tickers.Count - 1; i >= 0; i--) if (tickers[i](dt)) tickers.RemoveAt(i);
            shot?.Tick?.Invoke(dt, t);
        }

        void LateUpdate()
        {
            var cam = Cam; if (!cam) return;
            if (active)
            {
                Vector3 tp = W(camPos), tl = W(camLook); // Standard: dort bleiben
                if (shot?.Cam != null) { shot.Cam(t, out var p, out var l); tp = p; tl = l; }
                Vector3 tgtPos = W(tp), tgtLook = W(tl);
                if (shot?.Cam == null) { tgtPos = camPos; tgtLook = camLook; }
                float k = Ease(C01(blendT / blendDur));
                camPos = Vector3.Lerp(fromPos, tgtPos, k);
                camLook = Vector3.Lerp(fromLook, tgtLook, k);
                cam.transform.position = camPos;
                if ((camLook - camPos).sqrMagnitude > 1e-6f) cam.transform.rotation = Quaternion.LookRotation(camLook - camPos);
            }
            else if (outT > 0f)
            {
                // nach dem Ende: von der letzten Einstellung weich zurück in die Spielkamera
                outT -= Time.deltaTime;
                float k = Ease(C01(outT / 0.9f));
                Vector3 look = cam.transform.position + cam.transform.forward * 10f;
                cam.transform.position = Vector3.Lerp(cam.transform.position, outPos, k);
                look = Vector3.Lerp(look, outLook, k);
                cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position);
            }
        }

        // Kinobalken oben/unten
        void OnGUI()
        {
            if (bars <= 0.001f) return;
            GUI.depth = -3;
            float h = Screen.height * 0.1f * Ease(bars);
            var o = GUI.color; GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            GUI.color = o;
        }

        // ---------- Bausteine ----------
        CamFn Orbit(Vector3 center, float r, float h, float a0, float speed, float lookY = 0, float r1 = float.NaN, float h1 = float.NaN, float dur = 8)
        {
            if (float.IsNaN(r1)) r1 = r; if (float.IsNaN(h1)) h1 = h;
            return (float tt, out Vector3 pos, out Vector3 look) =>
            {
                float k = C01(tt / dur), rr = r + (r1 - r) * Ease(k), hh = h + (h1 - h) * Ease(k), a = a0 + tt * speed;
                pos = new Vector3(center.x + Mathf.Sin(a) * rr, center.y + hh, center.z + Mathf.Cos(a) * rr);
                look = new Vector3(center.x, center.y + lookY, center.z);
            };
        }
        CamFn CloseUp(float dist = 3.6f, float h = 1.3f, float side = 0.35f, float sway = 0.08f) =>
            (float tt, out Vector3 pos, out Vector3 look) =>
            {
                var p = PW; float f = Facing + side + Mathf.Sin(tt * 0.5f) * sway;
                pos = new Vector3(p.x + Mathf.Sin(f) * dist, p.y + h, p.z + Mathf.Cos(f) * dist);
                look = new Vector3(p.x, p.y + 0.9f, p.z);
            };
        CamFn TwoShot(Func<Vector3> other, float dist = 5.5f, float h = 1.9f) =>
            (float tt, out Vector3 pos, out Vector3 look) =>
            {
                var p = PW; var o = other();
                float mx = (p.x + o.x) / 2, mz = (p.z + o.z) / 2, dx = o.x - p.x, dz = o.z - p.z, l = Mathf.Max(0.0001f, Mathf.Sqrt(dx * dx + dz * dz));
                dx /= l; dz /= l;
                float nx = -dz, nz = dx, d = dist + Mathf.Sin(tt * 0.4f) * 0.2f;
                pos = new Vector3(mx + nx * d - dx * 1.2f, p.y + h, mz + nz * d - dz * 1.2f);
                look = new Vector3(mx, p.y + 1.0f, mz);
            };

        // Elva: ein warmes Licht, das im Wind um Lumi tanzt
        GameObject Elva()
        {
            if (elvaObj) return elvaObj;
            var g = U.Shape(PrimitiveType.Sphere, props, Vector3.zero, Vector3.one * 0.45f, LumiUi.Hex(0xfff1d6));
            LumiFx.Glow(g, LumiUi.Hex(0xffb050), 4f);
            var lt = new GameObject("Elva-Licht").AddComponent<Light>(); lt.transform.SetParent(g.transform, false);
            lt.type = LightType.Point; lt.range = 6f; lt.intensity = 2500f; lt.color = LumiUi.Hex(0xffb050); lt.shadows = LightShadows.None;
            var p0 = PW;
            g.transform.position = W(p0.x + 1.5f, p0.y + 1.6f, p0.z + 0.5f);
            float tt = 0f;
            tickers.Add(dt =>
            {
                if (!g) return true;
                tt += dt;
                var p = PW; float f = Facing;
                var gw = W(g.transform.position);
                float tx = p.x + Mathf.Sin(f + 0.9f) * 1.6f + Mathf.Sin(tt * 1.3f) * 0.4f, tz = p.z + Mathf.Cos(f + 0.9f) * 1.6f + Mathf.Cos(tt * 1.1f) * 0.4f;
                gw.x += (tx - gw.x) * Mathf.Min(1, dt * 2); gw.z += (tz - gw.z) * Mathf.Min(1, dt * 2);
                gw.y = p.y + 1.7f + Mathf.Sin(tt * 2) * 0.25f;
                g.transform.position = W(gw);
                return !active;
            });
            elvaObj = g;
            return g;
        }
        Vector3 ElvaW() => elvaObj ? W(elvaObj.transform.position) : PW + new Vector3(1.5f, 1.6f, 0.5f);

        class Grow { public float Target; public bool Alive = true; }
        GameObject Nebelmaul(Vector3 webPos, float scale, out Grow st)
        {
            var b = U.Model("Models/Nebelmaul", props) ?? U.Shape(PrimitiveType.Sphere, props, Vector3.zero, Vector3.one * 4f, LumiUi.Hex(0x8f78c0));
            b.transform.position = W(webPos); b.transform.localScale = Vector3.one * 0.01f;
            var s = new Grow { Target = scale }; st = s;
            float tt = 0f;
            tickers.Add(dt =>
            {
                if (!b) return true;
                tt += dt;
                float sc = b.transform.localScale.x + (s.Target - b.transform.localScale.x) * Mathf.Min(1, dt * 3);
                b.transform.localScale = Vector3.one * Mathf.Max(0.01f, sc);
                var pos = b.transform.position; pos.y = webPos.y + Mathf.Sin(tt * 1.4f) * 0.4f; b.transform.position = pos;
                Vector3 c = Cam.transform.position; c.y = pos.y;
                if ((c - pos).sqrMagnitude > 0.01f) b.transform.rotation = Quaternion.LookRotation(c - pos);
                return !active || !s.Alive;
            });
            return b;
        }

        void FogTo(float far, float dur = 2.5f)
        {
            float f0 = LumiGraphics.FogFarValue, tt = 0f;
            tickers.Add(dt => { tt += dt; float k = Ease(C01(tt / dur)); LumiGraphics.FogFar(f0 + (far - f0) * k); return k >= 1 || !active; });
        }
        void SatTo(float v, float dur = 2.5f)
        {
            float s0 = sat, tt = 0f;
            if (satCo != null) StopCoroutine(satCo);
            satCo = StartCoroutine(SatRoutine(s0, v, dur));
        }
        System.Collections.IEnumerator SatRoutine(float s0, float v, float dur)
        {
            float tt = 0f;
            while (tt < dur) { tt += Time.unscaledDeltaTime; sat = s0 + (v - s0) * Ease(C01(tt / dur)); LumiGraphics.Saturation(sat); yield return null; }
            sat = v; LumiGraphics.Saturation(v);
        }

        GameObject ShardProp(float scale)
        {
            var s = U.Model("Models/Shard", props) ?? U.Shape(PrimitiveType.Sphere, props, Vector3.zero, Vector3.one * 0.6f, LumiUi.Hex(0x9ff4ff));
            s.transform.localScale = Vector3.one * scale;
            LumiFx.Glow(s, LumiUi.Hex(0x7fefff), 1.5f);
            return s;
        }

        // ---------- Szenen ----------
        List<Shot> Build(string scene, List<object> lines, int w, Vector3? opt)
        {
            List<Shot> res;
            switch (scene)
            {
                case "intro": res = SceneIntro(); break;
                case "arrive": res = SceneArrive(lines, w); break;
                case "after": res = SceneAfter(lines, w); break;
                case "ending": res = SceneEnding(); break;
                case "talk": res = SceneTalk(lines, opt); break;
                default: res = new List<Shot>(); break;
            }
            while (res.Count < lines.Count) res.Add(new Shot { Cam = CloseUp() });
            return res;
        }

        static string RoleOf(object line) => line is List<object> l && l.Count > 0 ? l[0] as string : "";

        Vector3 GroundW(float wx, float wz, float fallback)
        {
            var u = W(wx, 200f, wz);
            if (Physics.Raycast(u, Vector3.down, out var hit, 400f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return new Vector3(wx, hit.point.y, wz);
            return new Vector3(wx, fallback, wz);
        }

        // Spielbeginn: Lumeria → Nebelmaul zerschlägt das Morgenlicht → grauer Nebel → Funke im Leuchtturm → Lumi erwacht
        List<Shot> SceneIntro()
        {
            Vector3 home = PW;
            bool lumiShown = false;
            Action hideLumi = () => P.transform.localScale = Vector3.one * 0.001f;
            Action showLumi = () =>
            {
                if (lumiShown) return; lumiShown = true;
                float tt = 0f;
                tickers.Add(dt => { tt += dt; float k = C01(tt / 0.6f); P.transform.localScale = Vector3.one * Mathf.Max(0.001f, Ease(k) * (1 + Mathf.Sin(k * Mathf.PI) * 0.25f)); return k >= 1; });
                LumiFx.Burst(W(home) + Vector3.up * 0.8f, LumiUi.Hex(0xffd36b), 40);
                LumiGame.Sfx("shard");
            };
            Vector3 lhPos = GroundW(0, -46, 6); lhPos.y += 0.6f;
            var lh = U.Model("Models/Lighthouse", props); if (lh) { lh.transform.position = W(lhPos); lh.transform.localScale = Vector3.one * 1.1f; }
            Vector3 lampPos = lhPos + new Vector3(0, 11.9f * 1.1f, 0);
            var crystal = ShardProp(2.6f); crystal.transform.position = W(0, 9, -4);
            tickers.Add(dt => { if (crystal) crystal.transform.Rotate(0, dt * 0.8f * Mathf.Rad2Deg, 0); return !active; });
            GameObject spark = null;
            return new List<Shot>
            {
                new Shot { Enter = () => { hideLumi(); Facing = 0; }, Cam = Orbit(Vector3.zero, 62, 30, 0.7f, 0.045f, 2, 44, 18, 10) },
                new Shot
                {
                    Enter = () =>
                    {
                        hideLumi();
                        Nebelmaul(new Vector3(0, 10.5f, -10), 1.1f, out _);
                        LumiGame.Sfx("bossroar");
                        float tt = 0f; bool burst = false;
                        tickers.Add(dt =>
                        {
                            tt += dt;
                            if (!burst && tt > 1.6f)
                            {
                                burst = true; crystal.SetActive(false);
                                LumiGame.Sfx("boom"); LumiCamera.Shake(0.6f);
                                LumiFx.Burst(crystal.transform.position, LumiUi.Hex(0x9ff4ff), 60);
                                for (int i = 0; i < 7; i++)
                                {
                                    var s = ShardProp(0.7f); s.transform.position = crystal.transform.position;
                                    float a = i / 7f * Mathf.PI * 2; Vector3 v = new Vector3(-Mathf.Cos(a) * 9, 4 + UnityEngine.Random.value * 3, Mathf.Sin(a) * 9);
                                    tickers.Add(d2 => { if (!s) return true; v.y -= 4 * d2; s.transform.position += v * d2; s.transform.Rotate(0, d2 * 6 * Mathf.Rad2Deg, 0); return !active || s.transform.position.y < -60; });
                                }
                            }
                            return burst || !active;
                        });
                    },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) => { pos = new Vector3(Mathf.Sin(tt * 0.08f) * 3, 8 + tt * 0.1f, 17 - tt * 0.25f); look = new Vector3(0, 8.8f, -5); },
                },
                new Shot
                {
                    Enter = () => { hideLumi(); crystal.SetActive(false); FogTo(55, 3); SatTo(0.2f, 3); },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) => { float k = C01(tt / 9); pos = new Vector3(-9 + k * 18, 5.2f, 12 - k * 2); look = new Vector3(-3 + k * 6, 1.2f, -6); },
                },
                new Shot
                {
                    Enter = () =>
                    {
                        hideLumi(); FogTo(120, 2);
                        spark = U.Shape(PrimitiveType.Sphere, props, Vector3.zero, Vector3.one * 0.5f, LumiUi.Hex(0xfff1d6));
                        LumiFx.Glow(spark, LumiUi.Hex(0xffc060), 5f);
                        spark.transform.position = W(lampPos);
                        float tt = 0f; Vector3 a = lampPos, b = home + new Vector3(0, 0.8f, 0);
                        tickers.Add(dt =>
                        {
                            if (!spark) return true;
                            tt += dt;
                            float k = C01((tt - 1.2f) / 2.4f), e = Ease(k);
                            Vector3 sp = Vector3.Lerp(a, b, e); sp.y += Mathf.Sin(e * Mathf.PI) * 10;
                            spark.transform.position = W(sp);
                            spark.transform.localScale = Vector3.one * 0.5f * (1 + Mathf.Sin(tt * 18) * 0.15f);
                            if (k >= 1) { spark.SetActive(false); showLumi(); return true; }
                            return !active;
                        });
                    },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) =>
                    {
                        float k = Ease(C01((tt - 1.0f) / 2.8f));
                        Vector3 sp = spark ? W(spark.transform.position) : lampPos;
                        pos = new Vector3(4 - k * 4, 4 + (1 - k) * 4 - k * 1.8f, -4 + k * 17.5f);
                        look = Vector3.Lerp(lampPos + new Vector3(0, -2, 0), k < 0.95f ? sp : home + new Vector3(0, 0.9f, 0), k);
                    },
                },
                new Shot
                {
                    Enter = () => { showLumi(); Facing = 0; SatTo(0.45f, 2); },
                    Tick = (dt, tt) => { Facing = Mathf.Sin(tt * 0.9f) * 0.7f; },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; pos = new Vector3(p.x + Mathf.Sin(tt * 0.15f) * 0.6f + 0.8f, p.y + 1.2f, p.z + 3.4f); look = new Vector3(p.x, p.y + 0.85f, p.z); },
                },
            };
        }

        // Ankunft in einem neuen Reich: Rundflug, dann Elva, Lumi, Nebeltor, Luftschiff
        List<Shot> SceneArrive(List<object> lines, int w)
        {
            Vector3? bossPortal = G.BossPortalPos.HasValue ? W(G.BossPortalPos.Value) : (Vector3?)null;
            Vector3? ship = G.ShipPos.HasValue ? W(G.ShipPos.Value) : (Vector3?)null;
            int before = LumiText.Arr($"story.before.{w}").Count;
            bool portalShown = false;
            var res = new List<Shot>();
            for (int i = 0; i < lines.Count; i++)
            {
                string role = RoleOf(lines[i]);
                if (i == 0) { var r0 = role; res.Add(new Shot { Enter = () => { if (r0 == "e") Elva(); }, Cam = Orbit(Vector3.zero, 70, 34, 2.4f + w, 0.06f, 1, 26, 9, 9) }); continue; }
                if (i >= before && ship.HasValue)
                {
                    var sp = ship.Value;
                    if (i == before) res.Add(new Shot { Enter = () => { Elva(); Face(sp); }, Cam = (float tt, out Vector3 pos, out Vector3 look) => { float a = 0.8f + tt * 0.06f; pos = new Vector3(sp.x + Mathf.Sin(a) * 18, sp.y + 3 + tt * 0.15f, sp.z + Mathf.Cos(a) * 18); look = new Vector3(sp.x, sp.y + 2.5f, sp.z); } });
                    else res.Add(new Shot { Enter = () => { Elva(); Face(new Vector3(0, 0, 30)); }, Cam = Orbit(PW, 5, 3, Mathf.PI + 0.3f, 0.1f, 1.0f, 11, 9, 8) });
                    continue;
                }
                if (role == "b")
                {
                    res.Add(new Shot
                    {
                        Enter = () => { Nebelmaul(new Vector3(0, 11, -14), 1.3f, out _); LumiGame.Sfx("bossroar"); Face(new Vector3(0, 0, -14)); },
                        Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; pos = new Vector3(p.x + 1.6f, p.y + 1.1f, p.z + 4.2f + tt * 0.1f); look = new Vector3(0, 9.5f, -14); },
                    });
                    continue;
                }
                if (role == "l") { res.Add(new Shot { Enter = () => Face(W(Cam.transform.position)), Cam = CloseUp(3.4f, 1.2f, 0.3f) }); continue; }
                if (!portalShown && bossPortal.HasValue)
                {
                    portalShown = true; var pp = bossPortal.Value;
                    res.Add(new Shot { Enter = () => { Elva(); Face(pp); }, Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; pos = new Vector3(p.x + 2.4f, p.y + 2.2f, p.z + 3.6f - tt * 0.12f); look = new Vector3(pp.x, pp.y + 2, pp.z); } });
                    continue;
                }
                res.Add(new Shot { Enter = () => Elva(), Cam = TwoShot(ElvaW, 5, 1.8f) });
            }
            return res;
        }

        // nach einem Bosskampf: Lumi mit dem Splitter, dann heilt die Welt
        List<Shot> SceneAfter(List<object> lines, int w)
        {
            GameObject shard = null;
            Color col = LumiUi.Hex(WorldColor[Mathf.Clamp(w, 0, 7)]);
            Action holdShard = () =>
            {
                if (shard) return;
                shard = ShardProp(0.8f);
                tickers.Add(dt => { if (!shard) return true; var p = P.Feet; shard.transform.position = new Vector3(p.x, p.y + 2.1f + Mathf.Sin(t * 2) * 0.12f, p.z); shard.transform.Rotate(0, dt * 2 * Mathf.Rad2Deg, 0); return !active; });
            };
            var res = new List<Shot>();
            for (int i = 0; i < lines.Count; i++)
            {
                string role = RoleOf(lines[i]);
                if (i == 0)
                {
                    res.Add(new Shot
                    {
                        Enter = () => { holdShard(); Face(W(Cam.transform.position)); LumiFx.Burst(P.Feet + Vector3.up * 2.1f, LumiUi.Hex(0x9ff4ff), 30); },
                        Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; float a = Facing + 0.3f + tt * 0.1f; pos = new Vector3(p.x + Mathf.Sin(a) * 4, p.y + 1.6f, p.z + Mathf.Cos(a) * 4); look = new Vector3(p.x, p.y + 1.4f, p.z); },
                    });
                    continue;
                }
                if (role == "e" && i == lines.Count - 1)
                {
                    res.Add(new Shot
                    {
                        Enter = () => { holdShard(); Elva(); SatTo(1.35f, 2.5f); LumiGame.Sfx("oneup"); },
                        Tick = (dt, tt) => { if (UnityEngine.Random.value < dt * 14) { float a = UnityEngine.Random.value * Mathf.PI * 2, r = 2 + UnityEngine.Random.value * 13; LumiFx.Burst(P.Feet + new Vector3(Mathf.Cos(a) * r, 0.3f, Mathf.Sin(a) * r), col, 4); } },
                        Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; float k = Ease(C01(tt / 7)), a = Facing + 0.3f + tt * 0.05f; pos = new Vector3(p.x + Mathf.Sin(a) * (4 + k * 14), p.y + 1.6f + k * 11, p.z + Mathf.Cos(a) * (4 + k * 14)); look = new Vector3(p.x, p.y + 1.2f + k * 2, p.z); },
                    });
                    continue;
                }
                res.Add(role == "l" ? new Shot { Cam = CloseUp() } : new Shot { Enter = () => Elva(), Cam = TwoShot(ElvaW, 5, 1.8f) });
            }
            return res;
        }

        // Ende: der Kern fliegt in den Leuchtturm, das Morgenlicht flammt auf, Nebelmaul verweht
        List<Shot> SceneEnding()
        {
            Vector3 lp = GroundW(0, -46, 6); lp.y += 0.6f;
            const float sc = 1.1f;
            var lh = U.Model("Models/Lighthouse", props); if (lh) { lh.transform.position = W(lp); lh.transform.localScale = Vector3.one * sc; }
            Vector3 lamp = lp + new Vector3(0, 11.9f * sc, 0), stand = lp + new Vector3(6, 0, 6);
            stand = GroundW(stand.x, stand.z, lp.y);
            P.ResetAt(W(stand), 0); Face(lp);
            var core = ShardProp(1.1f);
            string coreMode = "hold";
            tickers.Add(dt => { if (!core) return true; if (coreMode == "hold") core.transform.position = P.Feet + Vector3.up * (2.2f + Mathf.Sin(t * 2) * 0.12f); core.transform.Rotate(0, dt * 2 * Mathf.Rad2Deg, 0); return !active; });
            GameObject mist = null;
            return new List<Shot>
            {
                new Shot { Enter = () => Face(W(Cam.transform.position)), Cam = (float tt, out Vector3 pos, out Vector3 look) => { var p = PW; pos = new Vector3(p.x + 2.4f, p.y + 1.7f, p.z + 3.2f); look = new Vector3(p.x, p.y + 1.5f, p.z); } },
                new Shot
                {
                    Enter = () =>
                    {
                        coreMode = "fly";
                        Vector3 a = W(core.transform.position); float tt = 0f; bool lit = false;
                        tickers.Add(dt =>
                        {
                            tt += dt;
                            float k = Ease(C01(tt / 2.2f));
                            Vector3 cp = Vector3.Lerp(a, lamp, k); cp.y += Mathf.Sin(k * Mathf.PI) * 4;
                            core.transform.position = W(cp);
                            if (k >= 1 && !lit)
                            {
                                lit = true; core.SetActive(false);
                                LumiGame.Sfx("shard"); LumiCamera.Shake(0.4f);
                                LumiFx.Burst(W(lamp), LumiUi.Hex(0xfff3a0), 80);
                                // Leuchtfeuer: Lichtkegel drehen sich
                                var beam = new GameObject("Leuchtfeuer"); beam.transform.SetParent(G.LevelRoot, false); beam.transform.position = W(lamp);
                                foreach (var s in new[] { 1, -1 })
                                {
                                    var c = LumiFx.Cone(beam.transform, new Vector3(s * 20, 0, 0), 0f, 40f, LumiUi.Hex(0xfff3a0), 3.5f);
                                    c.transform.localRotation = Quaternion.Euler(0, 0, s * 90);
                                    c.transform.localPosition = Vector3.zero;
                                    LumiFx.Glow(c, LumiUi.Hex(0xfff3a0), 1.2f);
                                }
                                var lt = new GameObject("Licht").AddComponent<Light>(); lt.transform.SetParent(beam.transform, false); lt.type = LightType.Point; lt.range = 40; lt.intensity = 80000; lt.color = LumiUi.Hex(0xfff3a0);
                                beam.AddComponent<Spin>();
                                SatTo(1.3f, 2);
                            }
                            return lit || !active;
                        });
                    },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) => { float a = 0.9f + tt * 0.06f; pos = new Vector3(lp.x + Mathf.Sin(a) * 26, lp.y + 4 + tt * 0.4f, lp.z + Mathf.Cos(a) * 26); look = new Vector3(lp.x, lp.y + 9 * sc, lp.z); },
                },
                new Shot
                {
                    Enter = () =>
                    {
                        Vector3 start = lp + new Vector3(-14, 9, 10);
                        mist = Nebelmaul(start, 0.9f, out var st);
                        float tt = 0f;
                        tickers.Add(dt =>
                        {
                            if (!mist) return true;
                            tt += dt;
                            st.Target = Mathf.Max(0.15f, 0.9f - tt * 0.25f);
                            var mw = W(mist.transform.position); mw.x -= dt * 2.2f; mw.z += dt * 0.6f; mist.transform.position = W(mw);
                            return !active;
                        });
                    },
                    Cam = (float tt, out Vector3 pos, out Vector3 look) => { Vector3 b = mist ? W(mist.transform.position) : lp; pos = new Vector3(b.x + 4.2f, b.y + 1.2f, b.z + 4.8f); look = new Vector3(b.x, b.y + 1.2f, b.z); },
                },
                new Shot { Cam = Orbit(lp, 34, 9, 0.2f, 0.08f, 9 * sc, 40, 14, 10) },
            };
        }

        // Gespräch mit einem Glimmling
        List<Shot> SceneTalk(List<object> lines, Vector3? other)
        {
            Vector3 o = other.HasValue ? W(other.Value) : PW;
            var res = new List<Shot>();
            foreach (var _ in lines) res.Add(new Shot { Enter = () => Face(o), Cam = TwoShot(() => o, 4.6f, 1.6f), Blend = 0.8f });
            return res;
        }

        class Spin : MonoBehaviour { void Update() { transform.Rotate(0, Time.deltaTime * 40f, 0); } }
    }
}
