using System;
using System.Collections;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

namespace GalleyOars
{
    /// <summary>
    /// The sounds of a galley, in time with the stroke: the oars biting the water at the catch and dripping at the
    /// recovery (one sound per side, scaled by speed and by the oars left), the hull wash, the aulos setting the stroke,
    /// the paean sung as she goes in to ram, and oars snapping. Clips are read from the mods' audio/galleys/ folder.
    /// </summary>
    internal static class Sound
    {
        static readonly string[] Names = { "oar_catch_1", "oar_catch_2", "oar_catch_3", "oar_catch_4", "oar_release_1", "oar_release_2",
            "hull_wash_loop", "aulos_1", "aulos_2", "aulos_3", "aulos_4", "oar_break_1", "oar_break_2", "oar_break_3", "paean" };
        static readonly Dictionary<string, List<AudioClip>> Clips = new Dictionary<string, List<AudioClip>>();
        static bool _started; public static bool Ready;
        static AudioMixerGroup _sfx;
        static int _pick;

        public static void Load(MonoBehaviour host)
        {
            if (_started || !Plugin.SoundOn.Value) return; _started = true;
            host.StartCoroutine(LoadAll());
        }

        static IEnumerator LoadAll()
        {
            while (Singleton<FileManager>.Instance == null) yield return null;
            int n = 0;
            foreach (var name in Names)
            {
                string path = null;
                try { path = Singleton<FileManager>.Instance.GetFile("audio/galleys/" + name + ".wav"); } catch { }
                if (string.IsNullOrEmpty(path)) continue;
                using (var req = UnityWebRequestMultimedia.GetAudioClip("file://" + path, AudioType.WAV))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) { Plugin.L.LogWarning("Galleys sound " + name + ": " + req.error); continue; }
                    var clip = DownloadHandlerAudioClip.GetContent(req); clip.name = name;
                    string group = name; int us = name.LastIndexOf('_');
                    if (us > 0 && int.TryParse(name.Substring(us + 1), out _)) group = name.Substring(0, us);
                    if (!Clips.TryGetValue(group, out var l)) { l = new List<AudioClip>(); Clips[group] = l; }
                    l.Add(clip); n++;
                }
            }
            Ready = n > 0;
            Plugin.L.LogWarning($"Galleys: {n} sounds loaded");
        }

        static AudioClip Pick(string group)
        {
            if (!Clips.TryGetValue(group, out var l) || l.Count == 0) return null;
            _pick++; return l[(_pick * 7 + UnityEngine.Random.Range(0, l.Count)) % l.Count];
        }

        static AudioMixerGroup Sfx()
        {
            if (_sfx == null) { try { _sfx = Singleton<EnvironmentAudioManager>.Instance.getMixer().FindMatchingGroups("Sfx")[0]; } catch { } }
            return _sfx;
        }

        static float M(float metres) => metres * Constants.METER_TO_UNITY;

        static AudioSource Make(Transform parent, string name, Vector3 local, float minM, float maxM, bool loop)
        {
            var go = new GameObject("galley_snd_" + name);
            go.transform.SetParent(parent, false); go.transform.localPosition = local;
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = loop; a.spatialBlend = 1f; a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = M(minM); a.maxDistance = M(maxM);
            var g = Sfx(); if (g != null) a.outputAudioMixerGroup = g;
            return a;
        }

        /// <summary>Per-galley voices.</summary>
        internal sealed class Voice
        {
            public AudioSource Wash, OarL, OarR, Aulos, Fx, Paean;
            public bool WasRamming; public float PaeanAt = -999f;
        }

        public static Voice Ensure(Galley g)
        {
            if (!Ready || !Plugin.SoundOn.Value || g.Root == null) return null;
            if (g.Voice != null) return g.Voice;
            var t = ((Component)g.Unit).transform; float half = Ships.SizeM(g.Unit).y * 0.5f;
            var v = new Voice
            {
                Wash = Make(t, "wash", new Vector3(0f, 0f, M(4f)), 25f, 900f, true),
                OarL = Make(t, "oarL", new Vector3(-M(half + 2f), 0f, 0f), 30f, 1500f, false),
                OarR = Make(t, "oarR", new Vector3(M(half + 2f), 0f, 0f), 30f, 1500f, false),
                Aulos = Make(t, "aulos", new Vector3(0f, M(2.8f), -M(13f)), 20f, 900f, false),
                Fx = Make(t, "fx", Vector3.zero, 40f, 2500f, false),
                Paean = Make(t, "paean", new Vector3(0f, M(2.5f), 0f), 40f, 2500f, false),
            };
            var w = Pick("hull_wash_loop"); if (w != null) { v.Wash.clip = w; v.Wash.volume = 0f; v.Wash.time = UnityEngine.Random.Range(0f, w.length * 0.9f); v.Wash.Play(); }
            g.Voice = v;
            return v;
        }

        /// <summary>Time compression: one-shots would turn into a machine gun.</summary>
        static bool Fast()
        {
            float u = Time.unscaledDeltaTime; if (u <= 0f) return false;
            return GameTime.deltaTime / u > 2.5f;
        }

        static float Master => Mathf.Clamp(Plugin.SoundVolume.Value, 0f, 2f);

        public static void Update(Galley g, float kn, float sprintKn)
        {
            var v = Ensure(g); if (v == null) return;
            float f = Mathf.Clamp01(kn / Mathf.Max(1f, sprintKn));
            if (v.Wash != null) { v.Wash.volume = Mathf.MoveTowards(v.Wash.volume, Master * 0.55f * Mathf.Sqrt(f), 0.5f * Time.unscaledDeltaTime); v.Wash.pitch = 0.85f + 0.35f * f; }
            // the paean as she goes in to ram
            bool ram = RamLink.IsRamming(g.Unit);
            if (ram && !v.WasRamming && Plugin.PaeanOn.Value && v.Paean != null && Time.unscaledTime - v.PaeanAt > 60f)
            {
                var c = Pick("paean"); if (c != null) { v.Paean.clip = c; v.Paean.volume = Master * 0.9f; v.Paean.Play(); v.PaeanAt = Time.unscaledTime; }
            }
            v.WasRamming = ram;
        }

        /// <summary>The blades bite: one sound per side with oars out, in time with the stroke.</summary>
        public static void Catch(Galley g, float kn, float sprintKn)
        {
            var v = Ensure(g); if (v == null || Fast()) return;
            float f = Mathf.Clamp01(kn / Mathf.Max(1f, sprintKn));
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f; if (!g.OarsOut(side)) continue;
                int on = g.OarsOn(side); if (on == 0) continue;
                float share = g.IntactOn(side) / (float)on; if (share <= 0.01f) continue;
                var src = s == 0 ? v.OarL : v.OarR; var c = Pick("oar_catch"); if (src == null || c == null) continue;
                src.pitch = UnityEngine.Random.Range(0.93f, 1.06f) * (0.95f + 0.1f * f);
                src.PlayOneShot(c, Master * (0.35f + 0.65f * f) * Mathf.Sqrt(share));
            }
            if (Plugin.AulosOn.Value && v.Aulos != null && !g.UnderSail)
            {
                var a = Pick("aulos"); if (a != null) { v.Aulos.pitch = 1f; v.Aulos.PlayOneShot(a, Master * Plugin.AulosVolume.Value); }
            }
        }

        public static void Release(Galley g, float kn, float sprintKn)
        {
            var v = Ensure(g); if (v == null || Fast()) return;
            float f = Mathf.Clamp01(kn / Mathf.Max(1f, sprintKn));
            var c = Pick("oar_release"); if (c == null) return;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f; if (!g.OarsOut(side) || g.IntactOn(side) == 0) continue;
                var src = s == 0 ? v.OarL : v.OarR; if (src == null) continue;
                src.PlayOneShot(c, Master * 0.35f * (0.4f + 0.6f * f));
            }
        }

        public static void Break(Galley g, int n)
        {
            var v = Ensure(g); if (v == null || v.Fx == null || n <= 0) return;
            for (int i = 0; i < Mathf.Min(3, 1 + n / 4); i++)
            {
                var c = Pick("oar_break"); if (c == null) return;
                v.Fx.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
                v.Fx.PlayOneShot(c, Master * 0.9f);
            }
        }

        public static void Silence(Galley g)
        {
            var v = g.Voice; if (v == null) return;
            try { if (v.Wash != null) v.Wash.Stop(); if (v.Aulos != null) v.Aulos.Stop(); } catch { }
        }
    }
}
