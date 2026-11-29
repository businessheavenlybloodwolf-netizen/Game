// Eingabe: Tastatur/Maus und Controller (XInput) über den klassischen Input Manager.
// Achsen sind in ProjectSettings/InputManager.asset definiert.
using UnityEngine;

namespace Lumi
{
    public static class LumiInput
    {
        static float Axis(string name) { try { return Input.GetAxisRaw(name); } catch { return 0f; } }

        public static Vector2 Move
        {
            get
            {
                var v = new Vector2(Axis("LumiMoveX"), Axis("LumiMoveY"));
                var pad = new Vector2(Axis("LumiPadX"), Axis("LumiPadY"));
                if (pad.sqrMagnitude > 0.04f) v += pad;
                return Vector2.ClampMagnitude(v + DiagMove, 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
                var s = LumiSettings.Current;
                var mouse = new Vector2(Axis("LumiMouseX"), Axis("LumiMouseY")) * 2.2f * s.mouseSens;
                var pad = new Vector2(Axis("LumiPadLookX"), Axis("LumiPadLookY"));
                if (pad.sqrMagnitude < 0.04f) pad = Vector2.zero;
                var v = mouse + pad * 180f * s.padSens * Time.unscaledDeltaTime;
                if (s.invertY) v.y = -v.y;
                return v;
            }
        }

        // ---------- Menü-Navigation (Tastatur, Steuerkreuz, linker Stick – mit Wiederholung beim Halten) ----------
        public static bool ConfirmDown => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0);
        public static bool BackDown => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.JoystickButton1);
        public static bool StartDown => Input.GetKeyDown(KeyCode.JoystickButton7);

        static Vector2Int navHeld; static float navNext; static int navFrame = -1; static Vector2Int navResult;
        /// Einmal pro Tastendruck, beim Halten nach 0,4 s alle 0,08 s erneut. x: links/rechts, y: oben(+1)/unten(-1)
        public static Vector2Int Nav
        {
            get
            {
                if (navFrame == Time.frameCount) return navResult;
                navFrame = Time.frameCount;
                var r = Vector2Int.zero;
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) r.y = 1;
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) r.y = -1;
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) r.x = -1;
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) r.x = 1;
                // Halten (Tastatur, Stick, Steuerkreuz)
                float ax = Axis("LumiPadX") + Axis("LumiPadDpadX"), ay = Axis("LumiPadY") + Axis("LumiPadDpadY"); // LumiPadY ist im Input Manager schon umgedreht (oben = +1)
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) ax = -1; else if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) ax = 1;
                if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) ay = 1; else if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) ay = -1;
                var held = new Vector2Int(Mathf.Abs(ax) > 0.5f ? (int)Mathf.Sign(ax) : 0, Mathf.Abs(ay) > 0.5f ? (int)Mathf.Sign(ay) : 0);
                float now = Time.unscaledTime;
                if (held != navHeld) { navHeld = held; navNext = now + 0.4f; if (r == Vector2Int.zero) r = held; }
                else if (held != Vector2Int.zero && now >= navNext) { navNext = now + 0.08f; r = held; }
                navResult = r;
                return r;
            }
        }

        // Diagnose (Lumi.exe -lumi-diag): Laufen/Springen ohne Eingabegerät
        public static Vector2 DiagMove;
        public static int DiagJumpFrame = -1;
        public static bool DiagJumpHeld;
        public static bool JumpDown => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0) || DiagJumpFrame == Time.frameCount;
        public static bool JumpHeld => Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0) || DiagJumpHeld;
        public static bool SpinDown => Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.JoystickButton2);
        public static bool PoundDown => Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton1) || TriggerDown();
        public static bool InteractDown => Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton3);
        public static bool MenuDown => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7);
        public static bool GraphicsDown => Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.JoystickButton6);
        public static bool RayTracingDown => Input.GetKeyDown(KeyCode.F4);
        public static bool InfoDown => Input.GetKeyDown(KeyCode.F3);
        public static bool QuitDown => Input.GetKeyDown(KeyCode.F10);

        static bool trigWas;
        static int trigFrame = -1;
        static bool trigResult;
        static bool TriggerDown()
        {
            if (trigFrame == Time.frameCount) return trigResult;
            trigFrame = Time.frameCount;
            bool now = Axis("LumiPadTrigger") > 0.5f;
            trigResult = now && !trigWas;
            trigWas = now;
            return trigResult;
        }
    }
}
