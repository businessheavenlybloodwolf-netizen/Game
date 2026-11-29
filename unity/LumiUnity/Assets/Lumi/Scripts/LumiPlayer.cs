// Lumi – Spielfigur. Werte 1:1 aus src/player.js (Meter, Sekunden):
// Laufen 8,6 · Beschleunigung Boden 60 / Luft 26 · Schwerkraft 38 · Sprung 14 · Doppelsprung 12,5 · max. Fall 32 · Stampfen 34.
// Gerechnet wird wie im Web-Spiel in festen 1/120-s-Schritten.
using UnityEngine;

namespace Lumi
{
    [DefaultExecutionOrder(0)]
    public class LumiPlayer : MonoBehaviour
    {
        public const float R = 0.4f, H = 1.25f;
        const float RUN = 8.6f, ACC_G = 60f, ACC_A = 26f, GRAV = 38f, JUMP = 14f, JUMP2 = 12.5f, MAXFALL = 32f, POUND = 34f;
        const float STEP = 1f / 120f, COYOTE = 0.12f, BUFFER = 0.12f;

        public int Health = 3, MaxHealth = 3;
        public float GravityMul = 1f;
        public Vector3 Velocity;
        public bool Grounded { get; private set; }
        public Collider Ground { get; private set; }
        public bool Spinning => spinTime > 0f;
        public bool Pounding => pounding;
        public float PoundLand;      // kurz nach einer Stampf-Landung (Boss-Schwachstellen „pound“)
        public bool OnIce;           // glatter Boden (Eisflächen der Level): Beschleunigung 9 statt 60 wie player.js
        public bool OnIceBoss;       // Frost-Boss macht die Arena glatt
        public void PushXZ(Vector3 d) { d.y = 0; if (cc && cc.enabled && d.sqrMagnitude > 1e-8f) cc.Move(d); }
        public Vector3 Feet => transform.position;
        public Vector3 Center => transform.position + Vector3.up * H * 0.5f;

        CharacterController cc;
        Transform body, flame, tail;
        readonly Transform[] hands = new Transform[2], feet = new Transform[2];
        bool hasModel, parts;
        float walkT, flip, vyBefore;
        Renderer[] renderers;
        float acc, coyote, jumpBuffer, spinTime, spinCd, poundWind, invuln, squash;
        int jumpsLeft = 1;
        bool pounding, airSpinUsed, fromBounce, jumpHeld, wasGrounded;
        Vector3 groundLastPos; Quaternion groundLastRot; Transform groundT;
        Collider hitGround;

        public static LumiPlayer Create()
        {
            var g = new GameObject("Lumi");
            g.layer = 2; // Ignore Raycast – Kamera-Kollision trifft Lumi nicht
            var cc = g.AddComponent<CharacterController>();
            cc.radius = R; cc.height = H; cc.center = new Vector3(0, H / 2f, 0);
            cc.stepOffset = 0.42f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            var p = g.AddComponent<LumiPlayer>();
            p.cc = cc;
            var bodyRoot = new GameObject("Body").transform;
            bodyRoot.SetParent(g.transform, false);
            p.body = bodyRoot;
            // Lumi aus Einzelteilen (Export: LumiBody/Flame/Tail/Hand/Foot) – Aufbau wie createLumi in src/models.js, X gespiegelt
            if (Resources.Load<GameObject>("Models/LumiBody") != null)
            {
                p.parts = true;
                U.Model("Models/LumiBody", bodyRoot);
                p.flame = p.Part("Flamme", bodyRoot, new Vector3(0, 1.12f, 0), "Models/LumiFlame");
                p.tail = p.Part("Schal", bodyRoot, new Vector3(-0.12f, 0.9f, -0.34f), "Models/LumiTail");
                for (int i = 0; i < 2; i++)
                {
                    float sx = i == 0 ? 1f : -1f;
                    p.hands[i] = p.Part("Hand", bodyRoot, new Vector3(sx * 0.52f, 0.55f, 0.05f), "Models/LumiHand");
                    p.feet[i] = p.Part("Fuss", g.transform, new Vector3(sx * 0.19f, 0.08f, 0.04f), "Models/LumiFoot");
                }
                p.hasModel = true;
            }
            else
            {
                var model = U.Model("Models/Lumi", bodyRoot);
                p.hasModel = model != null;
                if (!p.hasModel) U.Shape(PrimitiveType.Sphere, bodyRoot, new Vector3(0, 0.55f, 0), new Vector3(0.8f, 1.1f, 0.8f), new Color(1f, 0.75f, 0.85f));
            }
            p.renderers = g.GetComponentsInChildren<Renderer>();
            return p;
        }

        Transform Part(string name, Transform parent, Vector3 pos, string model)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = pos;
            U.Model(model, t);
            return t;
        }

        void Awake() { if (!cc) cc = GetComponent<CharacterController>(); }

        // ---------- Bewegung ----------
        void Update()
        {
            var game = LumiGame.Instance;
            if (game != null && (game.Paused || game.Busy || LumiDialog.Open)) return;
            if (LumiInput.JumpDown) { jumpBuffer = BUFFER; }
            if (LumiInput.SpinDown) TrySpin();
            if (LumiInput.PoundDown) TryPound();
            jumpHeld = LumiInput.JumpHeld;

            acc += Mathf.Min(Time.deltaTime, 0.1f);
            while (acc >= STEP) { acc -= STEP; Step(STEP); }
            Animate(Time.deltaTime);
        }

        void Step(float dt)
        {
            if (invuln > 0f) invuln -= dt;
            if (PoundLand > 0f) PoundLand -= dt;
            if (spinCd > 0f) spinCd -= dt;
            if (spinTime > 0f) spinTime -= dt;
            if (jumpBuffer > 0f) jumpBuffer -= dt;
            if (coyote > 0f) coyote -= dt;

            // mitfahren auf bewegten Plattformen
            if (groundT != null && Grounded)
            {
                Vector3 delta = groundT.position - groundLastPos;
                Quaternion dRot = groundT.rotation * Quaternion.Inverse(groundLastRot);
                Vector3 rel = transform.position - groundT.position;
                delta += dRot * rel - rel;
                if (delta.sqrMagnitude > 0f && delta.sqrMagnitude < 4f) cc.Move(delta);
                float dYaw = dRot.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(0, dYaw)) > 0.001f) transform.Rotate(0, dYaw, 0);
            }

            // Laufen relativ zur Kamera
            Vector2 mv = LumiInput.Move;
            Vector3 want = Vector3.zero;
            var cam = LumiCamera.Main;
            if (poundWind <= 0f && !pounding)
            {
                Vector3 fwd = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                want = (fwd * mv.y + right * mv.x) * RUN;
            }
            Vector3 hv = new Vector3(Velocity.x, 0, Velocity.z);
            hv = Vector3.MoveTowards(hv, want, (Grounded ? (OnIce || OnIceBoss ? 9f : ACC_G) : ACC_A) * dt);
            Velocity.x = hv.x; Velocity.z = hv.z;
            if (want.sqrMagnitude > 0.01f)
            {
                float target = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0, target, 0), 900f * dt);
            }

            // Springen (Puffer + Coyote-Zeit + Doppelsprung)
            if (jumpBuffer > 0f && poundWind <= 0f && !pounding)
            {
                if (Grounded || coyote > 0f) { DoJump(JUMP); LumiFx.Burst(Feet, Color.white, 5, speed: 2f, size: 0.5f, add: false, flat: true, life: 0.4f); }
                else if (jumpsLeft > 0) { jumpsLeft--; DoJump(JUMP2); flip = 1f; LumiFx.Burst(Feet, LumiUi.Hex(0xffd58a), 8, speed: 3f, size: 0.4f, life: 0.5f, mixWhite: false); } // Salto
            }

            // Schwerkraft
            float g = GRAV * GravityMul;
            if (poundWind > 0f)
            {
                poundWind -= dt;
                Velocity = Vector3.zero;
                if (poundWind <= 0f) Velocity.y = -POUND;
            }
            else if (pounding) { Velocity = new Vector3(0, -POUND, 0); }
            else if (!Grounded)
            {
                float k = 1f;
                if (Velocity.y > 0f && !jumpHeld && !fromBounce) k = 2.3f;
                if (spinTime > 0f && Velocity.y < 0f) k = 0.35f;
                Velocity.y -= g * k * dt;
                if (Velocity.y < -MAXFALL) Velocity.y = -MAXFALL;
            }
            else if (Velocity.y < 0f) Velocity.y = -2f; // am Boden kleben (Treppen, Hänge)

            hitGround = null;
            vyBefore = Velocity.y;
            var flags = cc.Move(Velocity * dt);
            wasGrounded = Grounded;
            Grounded = (flags & CollisionFlags.Below) != 0 && Velocity.y <= 0.01f;
            if ((flags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;

            Ground = Grounded ? hitGround : null;
            groundT = Ground ? Ground.transform : null;
            if (groundT) { groundLastPos = groundT.position; groundLastRot = groundT.rotation; }

            if (Grounded)
            {
                coyote = COYOTE;
                if (!wasGrounded) OnLanded();
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.5f) hitGround = hit.collider;
        }

        void OnLanded()
        {
            jumpsLeft = 1; airSpinUsed = false; fromBounce = false; flip = 0f;
            squash = Mathf.Min(0.4f, Mathf.Max(0f, -vyBefore) / 50f);
            bool wasPounding = pounding;
            pounding = false; poundWind = 0f;
            var bouncer = Ground ? Ground.GetComponentInParent<LumiBouncer>() : null;
            if (bouncer) { bouncer.Boing(); Bounce(bouncer.Strength * (wasPounding ? 1.25f : 1f)); return; }
            if (wasPounding)
            {
                PoundLand = 0.2f; LumiCamera.Shake(0.35f);
                LumiFx.ShockRing(Feet, LumiUi.Cream, 3f);
                LumiFx.Burst(Feet, Color.white, 14, speed: 6f, size: 0.7f, add: false, flat: true, life: 0.5f);
            }
            else if (vyBefore < -6f) LumiFx.Burst(Feet, Color.white, 4, speed: 1.5f, size: 0.4f, add: false, flat: true, life: 0.3f);
            if (wasPounding && LumiGame.Instance) LumiGame.Instance.OnPound(this, Feet);
        }

        void DoJump(float speed)
        {
            Velocity.y = speed;
            Grounded = false; coyote = 0f; jumpBuffer = 0f; fromBounce = false; squash = -0.3f;
            LumiGame.Sfx("jump");
        }

        void TrySpin()
        {
            if (spinCd > 0f || pounding) return;
            if (!Grounded && airSpinUsed) return;
            spinTime = 0.45f; spinCd = 0.55f;
            if (!Grounded) { airSpinUsed = true; if (Velocity.y < 4f) Velocity.y = 4f; }
            LumiGame.Sfx("spin");
            LumiFx.Burst(Feet + Vector3.up * 0.6f, LumiUi.Hex(0x9ff0e8), 10, speed: 6f, size: 0.4f, flat: true, life: 0.35f, mixWhite: false);
            if (LumiGame.Instance) LumiGame.Instance.OnSpin(this);
        }

        void TryPound()
        {
            if (Grounded || pounding) return;
            pounding = true; poundWind = 0.18f; Velocity = Vector3.zero; flip = 0f;
            LumiGame.Sfx("pound");
        }

        // ---------- von außen ----------
        public void Bounce(float strength)
        {
            Velocity.y = strength;
            Grounded = false; jumpsLeft = 1; airSpinUsed = false; pounding = false; poundWind = 0f; fromBounce = true; squash = -0.45f;
            LumiGame.Sfx("bounce");
        }

        public void AddUpdraft(float strength, float dt)
        {
            if (pounding) return;
            Velocity.y = Mathf.Min(Velocity.y + strength * dt, 10f);
            Grounded = false; jumpsLeft = 1; airSpinUsed = false; fromBounce = true;
        }

        public void Hurt(Vector3 from)
        {
            if (invuln > 0f) return;
            Health--; invuln = 1.4f;
            Vector3 away = transform.position - from; away.y = 0;
            away = away.sqrMagnitude > 0.001f ? away.normalized * 7f : -transform.forward * 7f;
            Velocity = new Vector3(away.x, 9f, away.z);
            Grounded = false; pounding = false; poundWind = 0f;
            LumiGame.Sfx("hurt");
            if (Health <= 0 && LumiGame.Instance) LumiGame.Instance.PlayerDied();
        }

        /// aus der Röhre herausspringen (main.js enterKingdom: vel = Richtung·3,2 + 13 nach oben)
        public void Launch(Vector3 v) { Velocity = v; Grounded = false; fromBounce = true; jumpsLeft = 1; LumiGame.Sfx("bounce"); }

        /// Optik-Wurzel (für Röhren-Animation: schrumpfen)
        public Transform VisualRoot => transform;

        public void Heal(int n = 1) { Health = Mathf.Min(MaxHealth, Health + n); }

        public void ResetAt(Vector3 feet, float yaw)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(feet + Vector3.up * 0.05f, Quaternion.Euler(0, yaw, 0));
            cc.enabled = true;
            Velocity = Vector3.zero; Grounded = false; groundT = null;
            pounding = false; poundWind = 0f; spinTime = 0f; jumpsLeft = 1; invuln = 1f; acc = 0f;
            if (LumiCamera.Main) LumiCamera.Main.SnapBehind(yaw);
        }

        // ---------- Darstellung ----------
        void Animate(float dt)
        {
            // wie updateVisual in src/player.js
            float speed = new Vector2(Velocity.x, Velocity.z).magnitude, t = Time.time;
            bool walking = Grounded && speed > 0.5f;

            // Stauchen & Strecken: squash > 0 = gestaucht (Landung), < 0 = gestreckt (Absprung)
            squash += (0f - squash) * Mathf.Min(1f, dt * 10f);
            float sy = 1f - squash, sxz = 1f + squash * 0.5f;
            if (!Grounded && Velocity.y > 2f) { sy *= 1.08f; sxz *= 0.95f; }
            if (pounding && poundWind <= 0f) { sxz = 0.9f; sy = 1.15f; }
            body.localScale = new Vector3(sxz, sy, sxz);

            // Neigung, Salto, Drehattacke
            float pitch = walking ? 6.9f : Grounded ? 0f : -5.7f;
            if (flip > 0f) { flip -= dt * 2.6f; pitch = (1f - Mathf.Max(0f, flip)) * 360f; }
            if (poundWind > 0f) pitch = (1f - poundWind / 0.18f) * 360f;
            else if (pounding) pitch = 0f;
            float yaw = spinTime > 0f ? (1f - spinTime / 0.45f) * 720f : 0f;
            body.localRotation = Quaternion.Euler(pitch, 0f, 0f) * Quaternion.Euler(0f, yaw, 0f);

            // Laufen: Füße im Schritt, Körper wippt
            if (walking) walkT += dt * speed * 1.6f;
            float by = walking ? Mathf.Abs(Mathf.Sin(walkT)) * 0.08f : Grounded ? Mathf.Sin(t * 3f) * 0.02f : 0f;
            body.localPosition = new Vector3(0f, by, 0f);
            if (parts)
            {
                for (int i = 0; i < 2; i++)
                {
                    float sx = i == 0 ? 1f : -1f, side = i == 0 ? 1f : -1f;
                    var fp = feet[i].localPosition;
                    if (walking)
                    {
                        fp.z = 0.04f + side * Mathf.Sin(walkT) * 0.22f;
                        fp.y = 0.08f + Mathf.Max(0f, side * Mathf.Cos(walkT)) * 0.1f;
                    }
                    else
                    {
                        fp.z += (0.04f - fp.z) * 0.2f;
                        fp.y = Grounded ? 0.08f : 0f;
                    }
                    fp.x = sx * 0.19f;
                    feet[i].localPosition = fp;
                    hands[i].localPosition = new Vector3(sx * 0.52f, 0.55f + (Grounded ? Mathf.Sin(walkT) * 0.04f : 0.2f), 0.05f);
                }
                // Flamme flackert und weht nach hinten, Schal flattert
                float fl = 1f + Mathf.Sin(t * 23f) * 0.08f + Mathf.Sin(t * 37f) * 0.05f;
                flame.localScale = new Vector3(1f / fl, fl * (1f + Mathf.Min(0.5f, speed * 0.03f)), 1f / fl);
                flame.localRotation = Quaternion.Euler(-Mathf.Min(0.5f, speed * 0.05f) * Mathf.Rad2Deg, 0f, 0f);
                float tx = Mathf.Sin(t * 10f) * 0.2f + (Grounded ? 0f : -0.4f) - speed * 0.03f, ty = Mathf.Sin(t * 7f) * 0.2f;
                tail.localRotation = Quaternion.Euler(tx * Mathf.Rad2Deg, -ty * Mathf.Rad2Deg, 0f); // Y gespiegelt (X-Spiegelung)
            }

            // Blinken bei Unverwundbarkeit
            bool show = invuln <= 0f || Mathf.Repeat(invuln, 0.16f) > 0.08f;
            if (renderers != null) foreach (var r in renderers) if (r) r.enabled = show;
        }
    }
}
