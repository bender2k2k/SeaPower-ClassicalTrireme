using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// Oars and hulls. A galley's oars break wherever another hull passes over them (a bow sliding down her side, a ship
    /// alongside); a galley that is ramming boats all her oars as she closes and runs in on her way, so her own survive.
    /// </summary>
    internal static class Sweep
    {
        static float _clock;
        static readonly Dictionary<ObjectBase, int> AutoShipped = new Dictionary<ObjectBase, int>();   // side we drew in (+1 / -1)
        static readonly Dictionary<(ObjectBase, ObjectBase), float> LastSay = new Dictionary<(ObjectBase, ObjectBase), float>();
        static readonly Dictionary<ObjectBase, (ObjectBase tgt, float until)> Last = new Dictionary<ObjectBase, (ObjectBase, float)>();
        public static void Reset() { AutoShipped.Clear(); LastSay.Clear(); Last.Clear(); _clock = 0f; }
        public static void Tick(float dt)
        {
            _clock += dt; if (_clock < 0.1f) return; _clock = 0f;
            var all = Singleton<ObjectsManager>.Instance?._listOfAllUnits; if (all == null) return;
            float M2U = Constants.METER_TO_UNITY;
            foreach (var kv in Runner.Galleys)
            {
                var me = kv.Key; var g = kv.Value;
                if (me == null || me.IsDestroyed || g.OarCount == 0) continue;
                var mt = ((Component)me).transform; Vector3 p = mt.position;
                Vector2 ms = Ships.SizeM(me);

                // the rammer boats ALL her oars as she closes and runs in on her way; they stay in until she is clear of her victim
                try
                {
                    // ...and the same when she goes alongside to board: oars in on both sides, always
                    var tgt = RamLink.IsRamming(me) ? RamLink.TargetOf(me) : BoardingLink.Target(me);
                    float now = (float)GameTime.missionElapsedTime;
                    bool want = false;
                    if (tgt != null && !tgt.IsDestroyed)
                    {
                        Vector3 d = ((Component)tgt).transform.position - p; d.y = 0f;
                        Vector2 ts = Ships.SizeM(tgt);
                        if (d.magnitude < (ms.x + ts.x) * 1.5f * M2U) { want = true; Last[me] = (tgt, now + 20f); }
                    }
                    else if (Last.TryGetValue(me, out var l))
                    {
                        bool near = false;
                        if (l.tgt != null && !l.tgt.IsDestroyed && now < l.until)
                        {
                            Vector3 d = ((Component)l.tgt).transform.position - p; d.y = 0f;
                            near = d.magnitude < ((ms.x + Ships.SizeM(l.tgt).x) * 0.5f + 8f) * M2U;
                        }
                        if (near) want = true; else Last.Remove(me);
                    }
                    bool had = AutoShipped.ContainsKey(me);
                    if (want != had)
                    {
                        g.ShipOars(-1f, want); g.ShipOars(1f, want);
                        if (want) AutoShipped[me] = 2; else AutoShipped.Remove(me);
                    }
                }
                catch { }

                foreach (var o in all)
                {
                    if (o == null || o == me || o.IsDestroyed || !(o is Vessel || o is Submarine)) continue;
                    try
                    {
                        Vector3 q = ((Component)o).transform.position; Vector3 d = q - p; d.y = 0f;
                        Vector2 os = Ships.SizeM(o);
                        if (d.magnitude > ((ms.x + os.x) * 0.5f + 6f) * M2U) continue;
                        // coming alongside slowly the crew boats the oars in time; only a sweep at speed breaks them
                        Vector3 vr = mt.forward * me._velocityInKnots - ((Component)o).transform.forward * o._velocityInKnots; vr.y = 0f;
                        if (vr.magnitude < 2f) continue;
                        int n = g.SweepAgainst(o, os.x * 0.5f * M2U, os.y * 0.5f * M2U);
                        if (n > 0)
                        {
                            Plugin.L.LogWarning($"Galley {g.Name}: {n} oars broken against {Ships.Name(o)} (port {g.IntactOn(-1f)}/{g.OarsOn(-1f)}, starboard {g.IntactOn(1f)}/{g.OarsOn(1f)} intact)");
                            float now = (float)GameTime.missionElapsedTime; var key = (me, o);
                            if (!LastSay.TryGetValue(key, out var ls) || now - ls > 3f)
                            {
                                LastSay[key] = now;
                                Ui.Alert(me, $"Oars broken against {Ships.Name(o)}! Port {g.IntactOn(-1f)}/{g.OarsOn(-1f)}, starboard {g.IntactOn(1f)}/{g.OarsOn(1f)}.");
                                if (o._taskforce == Globals._playerTaskforce) Ui.Alert(o, $"{Ships.Name(me)} is losing her oars against our hull!");
                            }
                        }
                    }
                    catch { }
                }
            }
        }
    }
}
