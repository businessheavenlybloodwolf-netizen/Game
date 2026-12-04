// Dialogfenster wie in der HTML-Version (#dialog in src/style.css, dialog() in src/ui.js):
// Zeilen mit Sprecher-Rolle (l Lumi, e Elva, b Boss, n Erzählung, q Glimmling …), Schreibmaschine 45 Zeichen/s,
// weiter mit E / Enter / Leertaste / A / Klick, Esc überspringt alles.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public class LumiDialog : MonoBehaviour
    {
        public struct Line { public string Role, Who, Text; }
        public static LumiDialog Instance;
        public static bool Open => Instance != null && Instance.cur != null;
        public static int ClosedFrame = -1; // Frame, in dem der letzte Dialog schloss (gleicher Tastendruck startet kein neues Gespräch)

        readonly Queue<Line> lines = new Queue<Line>();
        Line? curLine; object cur; float tt; int shown, idx;
        Action onDone; Action<int> onLine;
        float openedAt;

        void Awake() { Instance = this; }

        public static void Show(List<Line> l, Action done = null, Action<int> perLine = null)
        {
            if (!Instance || l == null || l.Count == 0) { done?.Invoke(); return; }
            Instance.lines.Clear(); foreach (var x in l) Instance.lines.Enqueue(x);
            Instance.onDone = done; Instance.onLine = perLine; Instance.idx = -1;
            Instance.openedAt = Time.unscaledTime;
            Instance.Next();
        }

        /// Dialogzeilen aus den Web-Texten: [[rolle, text], …] (z. B. story.intro) – Namen aus story.who
        public static List<Line> FromStory(List<object> raw)
        {
            var res = new List<Line>();
            foreach (var o in raw)
                if (o is List<object> pair && pair.Count >= 2)
                {
                    string role = pair[0] as string;
                    string who = LumiText.T("story.who." + role);
                    if (who == "story.who." + role) who = role == "b" ? "" : role;
                    res.Add(new Line { Role = role, Who = who, Text = pair[1] as string });
                }
            return res;
        }

        public static void Say(string who, string text, string role = "q", Action done = null) => Show(new List<Line> { new Line { Role = role, Who = who, Text = text } }, done);

        void Next()
        {
            if (lines.Count == 0) { cur = null; curLine = null; ClosedFrame = Time.frameCount; var cb = onDone; onDone = null; cb?.Invoke(); return; }
            curLine = lines.Dequeue(); cur = curLine; tt = 0; shown = 0; idx++;
            onLine?.Invoke(idx);
        }

        bool Done => curLine.HasValue && shown >= curLine.Value.Text.Length;

        void Advance()
        {
            if (!curLine.HasValue) return;
            if (!Done) { tt = 1e9f; return; }
            LumiAudio.Play("select");
            Next();
        }

        void Update()
        {
            if (!curLine.HasValue || LumiMenu.Open) return;
            tt += Time.unscaledDeltaTime * 45f;
            int n = Mathf.Min(curLine.Value.Text.Length, Mathf.FloorToInt(tt));
            if (n != shown) { shown = n; if (n % 3 == 0) LumiAudio.Play("text"); }
            if (Time.unscaledTime - openedAt < 0.15f) return; // derselbe Tastendruck, der den Dialog öffnete
            if (LumiInput.InteractDown || LumiInput.ConfirmDown || Input.GetKeyDown(KeyCode.K) || Input.GetMouseButtonDown(0)) Advance();
            if (Input.GetKeyDown(KeyCode.Escape)) { lines.Clear(); shown = curLine.Value.Text.Length; Advance(); }
        }

        void OnGUI()
        {
            if (!curLine.HasValue || LumiMenu.Open) return;
            GUI.depth = -5;
            float k = Screen.height / 1080f;
            var l = curLine.Value;
            float w = Mathf.Min(1100 * k, Screen.width * 0.94f), h = 190 * k;
            var r = new Rect((Screen.width - w) / 2f, Screen.height - h - Screen.height * 0.04f, w, h);
            LumiUi.Panel(r, new Color(1f, 0.945f, 0.839f, 0.97f), LumiUi.Brown, 26 * k, 5 * k, 10 * k);
            string text = l.Text.Substring(0, Mathf.Min(shown, l.Text.Length));
            LumiUi.Text(new Rect(r.x + 34 * k, r.y + 36 * k, r.width - 68 * k, r.height - 56 * k), text, Mathf.RoundToInt(30 * k), LumiUi.Ink, TextAnchor.UpperLeft, true, true);
            if (!string.IsNullOrEmpty(l.Who))
            {
                int fs = Mathf.RoundToInt(26 * k);
                var sz = LumiUi.Measure(l.Who, fs);
                var tag = new Rect(r.x + 28 * k, r.y - 26 * k, sz.x + 40 * k, 50 * k);
                Color c = l.Role == "e" ? LumiUi.Hex(0xe98a3c) : l.Role == "b" ? LumiUi.Hex(0x6a4c99) : l.Role == "n" ? LumiUi.Hex(0x8a6a5a) : LumiUi.Hex(0x2fb5a8);
                LumiUi.Panel(tag, c, LumiUi.Brown, 16 * k, 4 * k);
                LumiUi.Text(tag, l.Who, fs, Color.white, TextAnchor.MiddleCenter);
            }
            if (Done && Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f)
                LumiUi.Text(new Rect(r.xMax - 80 * k, r.yMax - 44 * k, 60 * k, 36 * k), "▼", Mathf.RoundToInt(22 * k), new Color(LumiUi.Ink.r, LumiUi.Ink.g, LumiUi.Ink.b, 0.6f), TextAnchor.MiddleCenter);
        }
    }
}
