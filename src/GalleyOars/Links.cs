using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>Ship size (from the unit's ini: Length, Beam) and display name.</summary>
    internal static class Ships
    {
        static readonly Dictionary<ObjectBase, Vector2> Cache = new Dictionary<ObjectBase, Vector2>();
        public static void Reset() => Cache.Clear();

        /// <summary>x = length, y = beam, in metres.</summary>
        public static Vector2 SizeM(ObjectBase o)
        {
            if (o != null && Cache.TryGetValue(o, out var c)) return c;
            float L = 50f, B = 8f;
            try
            {
                L = o._obp._length > 1f ? o._obp._length : L;
                string folder = string.IsNullOrEmpty(o._obp._objectIniFolder) ? "vessels" : o._obp._objectIniFolder;
                var ini = Utils.openIniFile("/" + folder, "/" + o._obp._objectIniName + ".ini", false);
                if (ini != null) B = ini.readValue("General", "Beam", L * 0.12f, performLogging: false);
            }
            catch { }
            var r = new Vector2(L, Mathf.Max(1f, B)); if (o != null) Cache[o] = r; return r;
        }

        public static string Name(ObjectBase o) { try { var n = o.Name.Value; return string.IsNullOrEmpty(n) ? o.getUIDAndName() : n; } catch { return "?"; } }
    }

    /// <summary>
    /// Between enemy galleys the game's collision avoidance (which sees everything at once) is switched off:
    /// the kybernetes judges instead (Defence).
    /// </summary>
    internal static class Avoidance
    {
        public static void Install(Harmony h)
        {
            try { h.Patch(AccessTools.PropertySetter(typeof(ObjectCollisionAvoidance), nameof(ObjectCollisionAvoidance.UnitToAvoid)), prefix: new HarmonyMethod(typeof(Avoidance), nameof(AvoidPre))); }
            catch (Exception e) { Plugin.L.LogError("Avoidance patch: " + e.Message); }
        }

        static void AvoidPre(ObjectCollisionAvoidance __instance, ref ObjectBase value)
        {
            try { if (value != null && Defence.IsEnemyGalley(__instance.ParentObjectBase, value)) value = null; } catch { }
        }
    }

    /// <summary>Optional link to Ramming & Collisions.</summary>
    internal static class RamLink
    {
        static bool _looked; static MethodInfo _ram, _is, _cancel, _tgt;
        static void Look()
        {
            if (_looked) return; _looked = true;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType("RammingCollisions.RamApi"); if (t != null) { _ram = t.GetMethod("Ram"); _is = t.GetMethod("IsRamming"); _cancel = t.GetMethod("Cancel"); _tgt = t.GetMethod("TargetOf"); break; } }
        }
        public static bool Ram(ObjectBase a, ObjectBase b) { Look(); try { return _ram != null && (bool)_ram.Invoke(null, new object[] { a, b }); } catch { return false; } }
        public static ObjectBase TargetOf(ObjectBase a) { Look(); try { return _tgt?.Invoke(null, new object[] { a }) as ObjectBase; } catch { return null; } }
        public static void Cancel(ObjectBase a) { Look(); try { _cancel?.Invoke(null, new object[] { a }); } catch { } }
        public static bool IsRamming(ObjectBase a) { Look(); try { return _is != null && (bool)_is.Invoke(null, new object[] { a }); } catch { return false; } }
        static MethodInfo _hold;
        public static bool Hold(ObjectBase a, float s)
        {
            Look();
            try { if (_hold == null) foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) { var t = asm.GetType("RammingCollisions.RamApi"); if (t != null) { _hold = t.GetMethod("HoldCourse"); break; } } } catch { }
            try { return _hold != null && (bool)_hold.Invoke(null, new object[] { a, s }); } catch { return false; }
        }
        /// <summary>Hooks Ramming & Collisions' collision event (a, b, energy MJ).</summary>
        static bool _hooked;
        public static void HookCollisions(Action<ObjectBase, ObjectBase, float> h)
        {
            if (_hooked) return; _hooked = true;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType("RammingCollisions.RamApi"); if (t == null) continue;
                try { var ev = t.GetEvent("Collision"); ev?.AddEventHandler(null, h); Plugin.L.LogWarning("Galleys: collision events linked"); } catch (Exception e) { Plugin.L.LogError("collision hook: " + e.Message); }
                break;
            }
        }
    }
}

namespace GalleyOars
{
    /// <summary>Optional link to Boarding Parties: how many marines are aboard (-1 if the mod is not there).</summary>
    internal static class BoardingLink
    {
        static bool _looked; static System.Reflection.MethodInfo _of; static System.Reflection.FieldInfo _men;
        static bool _lookedApi; static System.Reflection.MethodInfo _tgt;
        /// <summary>The ship she is boarding (any phase: approach, hauling, fighting), or null.</summary>
        public static SeaPower.ObjectBase Target(SeaPower.ObjectBase o)
        {
            if (!_lookedApi)
            {
                _lookedApi = true;
                foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType("BoardingParties.BoardApi"); if (t != null) { _tgt = t.GetMethod("TargetOf"); break; } }
            }
            try { return _tgt?.Invoke(null, new object[] { o }) as SeaPower.ObjectBase; } catch { return null; }
        }

        public static int Men(SeaPower.ObjectBase o)
        {
            if (!_looked)
            {
                _looked = true;
                foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = a.GetType("BoardingParties.Parties"); if (t == null) continue;
                    _of = t.GetMethod("Of", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    var pt = a.GetType("BoardingParties.Party"); _men = pt?.GetField("Men"); break;
                }
            }
            try { if (_of == null || _men == null) return -1; var p = _of.Invoke(null, new object[] { o }); return p == null ? -1 : (int)_men.GetValue(p); } catch { return -1; }
        }
    }
}
