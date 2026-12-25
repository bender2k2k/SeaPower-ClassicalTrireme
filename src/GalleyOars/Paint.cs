using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// The game loads the pictures of a mod without the smaller copies a graphics card needs for things far away (they glitter), and has no
    /// way to load a relief map as what it is. Both are put right here, once for each picture: smaller copies, compression, and the
    /// relief of planks, ropes and cloth from ships/grc_trireme/*_relief.png (red: slope across, green: slope up).
    /// </summary>
    internal static class Paint
    {
        static readonly Dictionary<Texture, Texture2D> Done = new Dictionary<Texture, Texture2D>();
        static readonly Dictionary<string, Texture2D> Reliefs = new Dictionary<string, Texture2D>();
        static readonly HashSet<Material> Seen = new HashSet<Material>();

        public static void Ship(ObjectBase u)
        {
            if (!Plugin.FineTextures.Value) return;
            try
            {
                float t0 = Time.realtimeSinceStartup; int n = 0;
                foreach (var r in ((Component)u).GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || Seen.Contains(m) || !m.HasProperty("_MainTex")) continue;
                        var main = m.GetTexture("_MainTex") as Texture2D; if (main == null || main.name.IndexOf("grc_trireme", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        Seen.Add(m); n++;
                        bool city = main.name.IndexOf("grc_trireme_tx", StringComparison.OrdinalIgnoreCase) < 0;
                        m.SetTexture("_MainTex", Fine(main));
                        if (m.HasProperty("_SpecTex") && m.GetTexture("_SpecTex") is Texture2D sp) m.SetTexture("_SpecTex", Fine(sp));
                        var rel = Relief(city ? "grc_trireme_athens_relief.png" : "grc_trireme_relief.png"); if (rel != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", rel);
                    }
                if (n > 0) Plugin.L.LogWarning($"Galleys: {n} materials of {u.name} refined in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
            }
            catch (Exception e) { Plugin.L.LogWarning("Paint: " + e.Message); }
        }

        static Texture2D Fine(Texture2D s)
        {
            if (Done.TryGetValue(s, out var d) && d != null) return d;
            d = s;
            if (s.mipmapCount <= 1 && s.isReadable)
            {
                d = new Texture2D(s.width, s.height, TextureFormat.RGBA32, true, false) { name = s.name, anisoLevel = 9, filterMode = FilterMode.Trilinear, wrapMode = s.wrapMode };
                d.SetPixels32(s.GetPixels32()); d.Apply(true, false);
                if (d.width % 4 == 0 && d.height % 4 == 0) d.Compress(false);
                d.Apply(false, true);
            }
            Done[s] = d; Done[d] = d; return d;
        }

        static Texture2D Relief(string file)
        {
            if (Reliefs.TryGetValue(file, out var t)) return t;
            Reliefs[file] = null;
            string path = Path.Combine(Path.GetDirectoryName(typeof(Paint).Assembly.Location) ?? "", "ships", "grc_trireme", file);
            if (!File.Exists(path)) { Plugin.L.LogWarning("Paint: no " + file); return null; }
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule").GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) }).Invoke(null, new object[] { src, File.ReadAllBytes(path) });
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++) { byte x = px[i].r, y = px[i].g; px[i] = new Color32(255, y, y, x); }      // the layout both kinds of unpacking in the game's shaders read
            t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, true) { name = file, anisoLevel = 9, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px); t.Apply(true, false); t.Compress(false); t.Apply(false, true);
            UnityEngine.Object.Destroy(src);
            return Reliefs[file] = t;
        }
    }
}
