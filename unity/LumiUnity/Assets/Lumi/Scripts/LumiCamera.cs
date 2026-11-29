// Verfolger-Kamera: kreist um Lumi (Maus/rechter Stick), weicht Wänden aus, folgt weich.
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
        Vector3 focus;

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
            if (game == null || !game.Paused)
            {
                Vector2 look = LumiInput.Look;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -25f, 70f);
            }
            Vector3 want = Target.position + Vector3.up * Height;
            focus = Vector3.Lerp(focus, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 dir = rot * Vector3.back;
            float d = Distance;
            if (Physics.SphereCast(focus, 0.3f, dir, out var hit, Distance, ~(1 << 2), QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.2f, hit.distance - 0.1f);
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
