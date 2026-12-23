using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// Oars and hulls. A galley's oars break wherever another hull passes over them (a bow sliding down her side, a ship
    /// alongside); a galley that is ramming or boarding boats all her oars as she closes, on both sides, and keeps them in
    /// until her hull is clear of the other, so her own survive.
    /// </summary>
    internal static class Sweep
    {
        static float _clock;
        static readonly HashSet<ObjectBase> AutoShipped = new HashSet<ObjectBase>();
        /// <summary>the oars reach about 3.5 m out from the thole: they go out again with this much water between the hulls</summary>
        const float ClearM = 7f;
        static readonly Dictionary<(ObjectBase, ObjectBase), float> LastSay = new Dictionary<(ObjectBase, ObjectBase), float>();
        static readonly Dictionary<ObjectBase, ObjectBase> Last = new Dictionary<ObjectBase, ObjectBase>();   // the ship she rammed or boarded, until she is clear of her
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

                // who rams or boards draws in ALL her oars as she closes; they stay in until her hull is clear of the other's
                ObjectBase boarding = null;
                try
                {
                    boarding = BoardingLink.Target(me);
                    var tgt = RamLink.IsRamming(me) ? RamLink.TargetOf(me) : boarding;
                    bool want = false;
                    if (tgt != null && !tgt.IsDestroyed)
                    {
                        Vector3 d = ((Component)tgt).transform.position - p; d.y = 0f;
                        if (d.magnitude < (ms.x + Ships.SizeM(tgt).x) * 1.5f * M2U) { want = true; Last[me] = tgt; }
                    }
                    // the attack or the fight is over (she has taken her, or let go): still side by side, the oars would go into the other hull
                    if (!want && Last.TryGetValue(me, out var l))
                    {
                        if (l != null && !l.IsDestroyed && Hulls.GapM(p, mt.forward, ms, ((Component)l).transform.position, ((Component)l).transform.forward, Ships.SizeM(l)) < ClearM) want = true;
                        else Last.Remove(me);
                    }
                    // said again every time: a crew that has just sheered off from a head-on would put them out again
                    if (want) { g.ShipOars(-1f, true); g.ShipOars(1f, true); AutoShipped.Add(me); }
                    else if (AutoShipped.Remove(me)) { g.ShipOars(-1f, false); g.ShipOars(1f, false); }
                }
                catch { }

                foreach (var o in all)
                {
                    if (o == null || o == me || o.IsDestroyed || !(o is Vessel || o is Submarine)) continue;
                    // the ship she is boarding, or has just boarded: her own oars are in, or being drawn in
                    if (o == boarding || AutoShipped.Contains(me) && !RamLink.IsRamming(me) && Last.TryGetValue(me, out var mine) && mine == o) continue;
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
