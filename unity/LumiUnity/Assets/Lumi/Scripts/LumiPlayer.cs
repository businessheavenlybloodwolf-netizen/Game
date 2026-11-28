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
        public Vector3 Feet => transform.position;
        public Vector3 Center => transform.position + Vector3.up * H * 0.5f;

        CharacterController cc;
        Transform body;
        bool hasModel;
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
            var model = U.Model("Models/Lumi", bodyRoot);
            p.hasModel = model != null;
            if (!p.hasModel) U.Shape(PrimitiveType.Sphere, bodyRoot, new Vector3(0, 0.55f, 0), new Vector3(0.8f, 1.1f, 0.8f), new Color(1f, 0.75f, 0.85f));
            return p;
        }

        void Awake() { if (!cc) cc = GetComponent<CharacterController>(); }

        // ---------- Bewegung ----------
        void Update()
        {
            var game = LumiGame.Instance;
            if (game != null && (game.Paused || game.Busy)) return;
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
            hv = Vector3.MoveTowards(hv, want, (Grounded ? ACC_G : ACC_A) * dt);
            Velocity.x = hv.x; Velocity.z = hv.z;
            if (want.sqrMagnitude > 0.01f)
            {
                float target = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0, target, 0), 900f * dt);
            }

            // Springen (Puffer + Coyote-Zeit + Doppelsprung)
            if (jumpBuffer > 0f && poundWind <= 0f && !pounding)
            {
                if (Grounded || coyote > 0f) DoJump(JUMP);
                else if (jumpsLeft > 0) { jumpsLeft--; DoJump(JUMP2); }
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
            jumpsLeft = 1; airSpinUsed = false; fromBounce = false; squash = 0.25f;
            bool wasPounding = pounding;
            pounding = false; poundWind = 0f;
            var bouncer = Ground ? Ground.GetComponentInParent<LumiBouncer>() : null;
            if (bouncer) { bouncer.Boing(); Bounce(bouncer.Strength * (wasPounding ? 1.25f : 1f)); return; }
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
            if (LumiGame.Instance) LumiGame.Instance.OnSpin(this);
        }

        void TryPound()
        {
            if (Grounded || pounding) return;
            pounding = true; poundWind = 0.18f; Velocity = Vector3.zero;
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
            squash = Mathf.Lerp(squash, 0f, 1f - Mathf.Exp(-8f * dt));
            float s = Mathf.Max(0.3f, 1f + squash), w = 1f / Mathf.Sqrt(s);
            body.localScale = new Vector3(w, s, w);
            if (spinTime > 0f) body.Rotate(0, 1440f * dt, 0, Space.Self);
            else body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, 1f - Mathf.Exp(-12f * dt));
            bool show = invuln <= 0f || Mathf.Repeat(invuln, 0.16f) > 0.08f;
            foreach (var r in body.GetComponentsInChildren<Renderer>()) r.enabled = show;
        }
    }
}
