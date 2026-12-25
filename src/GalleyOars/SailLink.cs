using System;
using System.Collections;
using System.Reflection;
using SeaPower;

namespace GalleyOars
{
    /// <summary>
    /// Optional link to Sailing 0.5.12: her sails, the wind and what it does to her are Sailing's; the oars, the men at them and the
    /// masts going up and down are ours. Without it (or with an older version) the simple sail of this plugin is used.
    /// </summary>
    internal sealed class SailLink
    {
        const BindingFlags B = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static IDictionary _ships; static float _next; static FieldInfo _oarKn, _rigDown, _engine, _furled, _twa, _tws; static MethodInfo _toggleEngine, _toggleSails, _share, _rigUp, _lost;
        static PropertyInfo _galley;
        readonly object _s;
        SailLink(object s) { _s = s; }

        public static SailLink Of(ObjectBase o)
        {
            if (_ships == null)
            {
                if (UnityEngine.Time.unscaledTime < _next) return null; _next = UnityEngine.Time.unscaledTime + 5f;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var r = a.GetType("Sail.Runner"); if (r == null) continue; var t = a.GetType("Sail.SailShip"); if (t == null) continue;
                    _galley = t.GetProperty("IsGalley", B); _oarKn = t.GetField("OarKn", B); _rigDown = t.GetField("RigDown", B); _engine = t.GetField("EngineOn", B); _furled = t.GetField("SailsFurled", B);
                    _twa = t.GetField("Twa", B); _tws = t.GetField("TwsKn", B); _toggleEngine = t.GetMethod("ToggleEngine", B); _toggleSails = t.GetMethod("ToggleSails", B); _share = t.GetMethod("SetShare", B); _rigUp = t.GetMethod("RigUp", B); _lost = t.GetMethod("MastLost", B);
                    if (_galley == null || _oarKn == null || _rigDown == null || _engine == null || _furled == null || _toggleEngine == null || _toggleSails == null || _share == null || _rigUp == null || _lost == null) { Plugin.L.LogWarning("Galleys: Sailing found, but it is older than 0.5.12: her sails stay simple"); _next = float.MaxValue; return null; }
                    _ships = r.GetField("Ships", B)?.GetValue(null) as IDictionary; break;
                }
            }
            try { if (_ships == null || !_ships.Contains(o)) return null; var s = _ships[o]; return (bool)_galley.GetValue(s) ? new SailLink(s) : null; } catch { return null; }
        }
        public float OarKn { set { _oarKn.SetValue(_s, value); } }
        public bool RigDown { get => (bool)_rigDown.GetValue(_s); set { _rigDown.SetValue(_s, value); } }
        /// <summary>masts, yards and sails are up and square, as the model has them: Sailing takes the rig over</summary>
        public void RigUp() => _rigUp.Invoke(_s, null);
        public bool Lost(string mast) => (bool)_lost.Invoke(_s, new object[] { mast });
        /// <summary>the oars are out</summary>
        public bool Oars { get => (bool)_engine.GetValue(_s); set { if (Oars != value) _toggleEngine.Invoke(_s, null); } }
        public bool Furled { get => (bool)_furled.GetValue(_s); set { if (Furled != value) _toggleSails.Invoke(_s, null); } }
        /// <summary>share of her canvas set, 0..1</summary>
        public float Set => (float)_share.Invoke(_s, null);
        /// <summary>true wind: angle from the bow (deg), speed (kn)</summary>
        public float Twa => _twa != null ? (float)_twa.GetValue(_s) : 0f;
        public float WindKn => _tws != null ? (float)_tws.GetValue(_s) : 0f;
    }
}
