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
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
                var mouse = new Vector2(Axis("LumiMouseX"), Axis("LumiMouseY")) * 2.2f;
                var pad = new Vector2(Axis("LumiPadLookX"), Axis("LumiPadLookY"));
                if (pad.sqrMagnitude < 0.04f) pad = Vector2.zero;
                return mouse + pad * 180f * Time.unscaledDeltaTime;
            }
        }

        public static bool JumpDown => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0);
        public static bool JumpHeld => Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0);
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
