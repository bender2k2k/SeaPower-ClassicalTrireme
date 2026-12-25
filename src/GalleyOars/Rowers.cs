using System.Collections.Generic;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// The men at the oars: whole benches of them, one mesh for each instant of the stroke (grc_row_&lt;bank>_&lt;k>, k = 0..n-1; the last one
    /// is the crew at rest), so that sixty men cost four meshes. Seen from close by, the shape between two instants is reckoned for every
    /// frame; from afar the meshes simply follow each other; from very far nobody sees them.
    /// </summary>
    internal sealed class Rowers
    {
        sealed class Phase { public Vector3[] V, N; public Mesh M; }
        sealed class Bank
        {
            public string Name; public readonly List<Transform>[] T = new List<Transform>[32]; public int Count; public Phase[] P; public Mesh Live; public Vector3[] V;
            public readonly List<MeshFilter> Near = new List<MeshFilter>(); public int Shown = -1, NormalsOf = -1;
        }
        const float DriveInMeshes = 0.45f;                    // the share of the stroke with the blade in the water, as the meshes were made
        readonly Dictionary<string, Bank> _banks = new Dictionary<string, Bank>();
        float _look; int _detail = 2;                         // 0 not seen, 1 step by step, 2 smooth
        static int _smooth; static int _smoothFrame = -1;
        public bool Any => _banks.Count > 0;

        public bool Take(Transform t, string name)
        {
            const string pre = "grc_row_"; if (!name.StartsWith(pre)) return false;
            var a = name.Substring(pre.Length).Split('_'); if (a.Length < 2) return true;
            int k = 0; foreach (char c in a[1]) { if (c < '0' || c > '9') break; k = k * 10 + (c - '0'); }
            if (k > 31) return true;
            if (!_banks.TryGetValue(a[0], out var b)) _banks[a[0]] = b = new Bank { Name = a[0] };
            (b.T[k] ??= new List<Transform>()).Add(t); b.Count = Mathf.Max(b.Count, k + 1);
            t.gameObject.SetActive(false);
            return true;
        }

        void Hide(Bank b)
        {
            for (int k = 0; k < b.Count; k++) if (b.T[k] != null) foreach (var t in b.T[k]) if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            b.Shown = -1;
        }

        /// <summary>visible: false when the damaged model is shown or she is sinking. phase: 0..1 of the stroke. rowing: the men pull.</summary>
        public void Tick(ObjectBase u, bool visible, bool rowing, float phase, float drive)
        {
            if (_banks.Count == 0) return;
            _look -= Time.unscaledDeltaTime;
            if (_look <= 0f) { _look = 0.4f; _detail = Detail(u); }
            int detail = visible ? _detail : 0;
            if (detail == 2 && rowing)
            {
                if (_smoothFrame != Time.frameCount) { _smoothFrame = Time.frameCount; _smooth = 0; }
                if (++_smooth > Mathf.Max(0, Plugin.SmoothRowers.Value)) detail = 1;      // the smooth stroke is for the ships under the eye
            }
            float canon = phase < drive ? phase / drive * DriveInMeshes : DriveInMeshes + (phase - drive) / (1f - drive) * (1f - DriveInMeshes);
            foreach (var b in _banks.Values)
            {
                if (detail == 0) { if (b.Shown != -1) Hide(b); continue; }
                int n = b.Count - 1; if (n < 1) continue;
                float f = canon * n; int k = Mathf.Min(n - 1, (int)f);
                if (!rowing) { Show(b, n); continue; }
                if (detail == 2 && Prepare(b)) { Blend(b, k, (k + 1) % n, f - k); Show(b, 0, true); }
                else Show(b, k);
            }
        }

        void Show(Bank b, int k, bool blend = false)
        {
            int key = blend ? 100 : k; if (b.Shown == key) return;
            for (int i = 0; i < b.Count; i++)
                if (b.T[i] != null) foreach (var t in b.T[i]) { bool on = i == k; if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
            if (b.P != null && b.P[0] != null) foreach (var m in b.Near) if (m != null) m.sharedMesh = blend ? b.Live : b.P[0].M;
            b.Shown = key;
        }

        /// <summary>The vertices of every instant, once: they are the same men in the same order.</summary>
        static bool Prepare(Bank b)
        {
            if (b.P != null) return b.Live != null;
            int n = b.Count - 1; b.P = new Phase[n];
            try
            {
                for (int k = 0; k < n; k++)
                {
                    var mf = b.T[k]?[0]?.GetComponentInChildren<MeshFilter>(true); var m = mf != null ? mf.sharedMesh : null;
                    if (m == null || !m.isReadable || k > 0 && m.vertexCount != b.P[0].V.Length) return false;
                    b.P[k] = new Phase { V = m.vertices, N = m.normals, M = m };
                }
                foreach (var t in b.T[0]) { var mf = t.GetComponentInChildren<MeshFilter>(true); if (mf != null) b.Near.Add(mf); }
                b.V = new Vector3[b.P[0].V.Length];
                b.Live = Object.Instantiate(b.P[0].M); b.Live.name = "grc_row_live"; b.Live.MarkDynamic();
                return true;
            }
            catch (System.Exception e) { Plugin.L.LogWarning("Rowers: " + e.Message); b.Live = null; return false; }
        }

        static void Blend(Bank b, int i, int j, float f)
        {
            Vector3[] a = b.P[i].V, c = b.P[j].V, v = b.V; float g = 1f - f;
            int near = f < 0.5f ? i : j; bool normals = b.NormalsOf != near && b.P[near].N.Length == v.Length;      // the light on them may follow in steps: half the work
            for (int k = 0; k < v.Length; k++)
            {
                v[k].x = a[k].x * g + c[k].x * f; v[k].y = a[k].y * g + c[k].y * f; v[k].z = a[k].z * g + c[k].z * f;
            }
            b.Live.vertices = v; if (normals) { b.Live.normals = b.P[near].N; b.NormalsOf = near; }
        }

        /// <summary>How long she is on the screen decides how much of her men is worth drawing.</summary>
        static int Detail(ObjectBase u)
        {
            var cam = Camera.main; if (cam == null) return 1;
            float d = Vector3.Distance(cam.transform.position, ((Component)u).transform.position), len = Ships.SizeM(u).x * Constants.METER_TO_UNITY;
            float px = d > 0.001f ? len / d / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Screen.height : 99999f;
            return px < 160f ? 0 : px < 900f ? 1 : 2;
        }
        public bool Seen => _detail > 0;

        public void Free() { foreach (var b in _banks.Values) if (b.Live != null) Object.Destroy(b.Live); _banks.Clear(); }
    }
}
