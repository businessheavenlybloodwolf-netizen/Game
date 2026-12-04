// Verfolger-Kamera wie updateCamera in src/main.js: kreist um Lumi (Maus/rechter Stick), weicht Wänden aus, folgt weich
// (vertikal träger, in der Luft noch träger), dreht beim Seitwärtslaufen leicht mit, Boss-Kamera (höher, weiter weg,
// flacher) und Kino-Einstellung beim Boss-Auftritt über Lumis Schulter.
using UnityEngine;

namespace Lumi
{
    [DefaultExecutionOrder(100)]
    public class LumiCamera : MonoBehaviour
    {
        public static LumiCamera Main;
        public Transform Target;
        public float Distance = 8f, Height = 1.6f;
        float yaw, pitch = 18f, curDist = 8f;
        static float shakeT;
        /// Kamerawackeln wie im Web-Spiel: Stärke a (Sekunden), Ausschlag nimmt ab
        public static void Shake(float a) { shakeT = Mathf.Max(shakeT, a); }
        Vector3 focus, cineLook;
        float manualT;
        bool cineWas;

        public static LumiCamera Create()
        {
            var g = new GameObject("Kamera");
            g.tag = "MainCamera";
            var cam = g.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 3000f;
            g.AddComponent<AudioListener>();
            var c = g.AddComponent<LumiCamera>();
            Main = c;
            return c;
        }

        public void SnapBehind(float targetYaw)
        {
            yaw = targetYaw; pitch = 18f;
            if (Target) focus = Target.position + Vector3.up * Height;
        }

        void LateUpdate()
        {
            if (!Target) return;
            var game = LumiGame.Instance;
            float dt = Time.deltaTime;
            var boss = game ? game.Boss : null;
            var pl = game ? game.Player : null;
            // Boss-Auftritt: kurze Kino-Einstellung über Lumis Schulter auf den Boss
            if (boss && boss.InIntro && !game.Paused && pl)
            {
                Vector3 p = Target.position, bp = boss.ModelPos;
                bool worm = boss.Type == "worm";
                float by = worm ? boss.Top + 4f : Mathf.Max(boss.Top + 2.5f, bp.y + 2f);
                Vector3 away = p - boss.Center; away.y = 0; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
                Vector3 side = Vector3.Cross(Vector3.up, away);
                float k = Mathf.Min(1f, boss.StateTime / 0.6f);
                Vector3 to = p + away * 5f + side * 2f + Vector3.up * 2.4f;
                Vector3 cpos = Vector3.Lerp(transform.position, to, (0.06f + k * 0.1f) * dt * 60f);
                if (!cineWas) cineLook = focus;
                cineLook = Vector3.Lerp(cineLook, new Vector3(worm ? boss.Center.x : bp.x, by, worm ? boss.Center.z : bp.z), 0.12f * dt * 60f);
                transform.SetPositionAndRotation(cpos, Quaternion.LookRotation(cineLook - cpos));
                cineWas = true;
                return;
            }
            if (cineWas)
            {
                // danach weich zurück: Blickwinkel aus der aktuellen Lage übernehmen
                cineWas = false;
                Vector3 back = transform.position - focus; back.y = 0;
                if (back.sqrMagnitude > 0.01f) yaw = Quaternion.LookRotation(-back).eulerAngles.y;
            }
            bool bossCam = boss && boss.Active;
            if (game == null || !game.Paused)
            {
                Vector2 look = LumiInput.Look;
                if (look.sqrMagnitude > 0.0001f) manualT = 1.2f; else if (manualT > 0f) manualT -= dt;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -25f, 70f);
                // Nachdrehen: beim Seitwärtslaufen dreht die Kamera leicht mit (nur ohne manuelle Steuerung)
                Vector2 mv = LumiInput.Move;
                if (manualT <= 0f && pl && pl.Grounded && Mathf.Abs(mv.x) > 0.3f && !(game && game.Busy)) yaw += mv.x * dt * 0.7f * Mathf.Rad2Deg;
                if (bossCam && manualT <= 0f) pitch += (12.6f - pitch) * Mathf.Min(1f, dt * 1.5f);
            }
            float h = bossCam ? Height + 1.5f : Height;
            Vector3 want = Target.position + Vector3.up * h;
            float kh = 1f - Mathf.Exp(-dt * 10f), kv = 1f - Mathf.Exp(-dt * (pl == null || pl.Grounded ? 6f : 3f));
            focus.x += (want.x - focus.x) * kh; focus.z += (want.z - focus.z) * kh; focus.y += (want.y - focus.y) * kv;
            if (want.y < focus.y - 3f) focus.y = want.y + 3f;
            if ((want - focus).sqrMagnitude > 400f) focus = want; // Teleport (Rücksetzen, Levelwechsel)
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 dir = rot * Vector3.back;
            float dist = bossCam ? 13f : Distance;
            float d = dist;
            if (Physics.SphereCast(focus, 0.3f, dir, out var hit, dist, ~(1 << 2), QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.2f, hit.distance - 0.1f);
            curDist = d < curDist ? d : Mathf.Lerp(curDist, d, 1f - Mathf.Exp(-4f * Time.deltaTime));
            Vector3 camPos = focus + dir * curDist;
            if (shakeT > 0f)
            {
                shakeT -= Time.deltaTime;
                float s = shakeT * 0.6f;
                camPos += new Vector3(Random.value - 0.5f, Random.value - 0.5f, Random.value - 0.5f) * s;
            }
            transform.SetPositionAndRotation(camPos, rot);
        }
    }
}
