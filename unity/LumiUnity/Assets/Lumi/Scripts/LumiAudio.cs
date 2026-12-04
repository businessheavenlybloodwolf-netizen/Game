// Ton: Effekte und Musik aus dem Web-Spiel (gerendert mit tools/export-unreal.cjs --only-audio, gleiche Synthese wie src/audio.js).
//   Resources/Audio/<effekt>.wav, Resources/Music/<stück>.wav (nahtlose Schleifen).
// Effekte spielen 2D (wie im Web), Musik blendet beim Wechsel weich über.
using System.Collections.Generic;
using UnityEngine;

namespace Lumi
{
    public class LumiAudio : MonoBehaviour
    {
        public static LumiAudio Instance;
        AudioSource sfx, musicA, musicB;
        string current;
        float fade = 1f;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        // Unity-Ereignisnamen → Klang des Web-Spiels (main.js/world.js)
        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        {
            { "moon", "shard" }, { "key", "oneup" }, { "goal", "clear" }, { "fall", "hurt" },
            { "talk", "select" }, { "crate", "boom" },
        };

        void Awake()
        {
            Instance = this;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f;
            musicA = NewMusic(); musicB = NewMusic();
        }

        AudioSource NewMusic()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.ignoreListenerPause = true;
            return s;
        }

        AudioClip Clip(string path)
        {
            if (!clips.TryGetValue(path, out var c)) { c = Resources.Load<AudioClip>(path); clips[path] = c; }
            return c;
        }

        public static void Play(string name, float volume = 1f)
        {
            if (!Instance) return;
            if (Alias.TryGetValue(name, out var web)) name = web;
            var c = Instance.Clip("Audio/" + name);
            if (c) Instance.sfx.PlayOneShot(c, volume * LumiSettings.Current.sfx);
        }

        /// Musikstück wechseln (Name wie in src/audio.js TRACKS); gleiches Stück läuft weiter
        public static void Music(string name)
        {
            if (!Instance || name == Instance.current) return;
            var c = string.IsNullOrEmpty(name) ? null : Instance.Clip("Music/" + name);
            Instance.current = name;
            var a = Instance.musicA; Instance.musicA = Instance.musicB; Instance.musicB = a; // B blendet aus, A ein
            Instance.musicA.clip = c; Instance.musicA.volume = 0f;
            if (c) Instance.musicA.Play();
            Instance.fade = 0f;
        }

        /// Diagnose: läuft die Musik, sind die Effekte da?
        public string Describe()
        {
            int ok = 0; string[] names = { "jump", "spark", "shard", "pound", "hurt", "select", "confirm", "clear" };
            foreach (var n in names) if (Clip("Audio/" + n)) ok++;
            return $"Musik={current} läuft={musicA.isPlaying} clip={(musicA.clip ? musicA.clip.name + " " + musicA.clip.length.ToString("0.0") + "s" : "FEHLT")} " +
                   $"Lautstärke={musicA.volume:0.00} Effekte={ok}/{names.Length}";
        }

        void Update()
        {
            float target = LumiSettings.Current.music;
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / 0.8f);
            musicA.volume = target * fade;
            musicB.volume = target * (1f - fade);
            if (fade >= 1f && musicB.isPlaying) musicB.Stop();
        }
    }
}
