using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// How an AI galley meets an enemy galley that comes at her: the historical answer is to turn and present the bow
    /// (ram against ram, the catheads take the blow). The game's own collision avoidance - which knows everything at
    /// once - is switched off between enemy galleys; instead the kybernetes sees the threat only within his range of
    /// judgement (Green 200 m ... Ultra 700 m) and turns to face it, through his reaction time (Kybernetes) and with a
    /// green crew's error of aim.
    /// </summary>
    internal static class Defence
    {
        sealed class Snap { public float T; public Vector3 P; public Vector3 F; public float Kn; }
        sealed class Watch
        {
            public ObjectBase Threat; public bool Override, Prev; public float AimErr; public float Away; public float Seen = -1f;
            public bool WillFlinch, Flinched, ShipsOars, FromRam; public float NerveT, FlinchUntil, FlinchHead; public int FlinchSide, Exposed;
        }
        static readonly Dictionary<ObjectBase, float> Calm = new Dictionary<ObjectBase, float>();   // no new threat before this time

        /// <summary>The nerve test of a head-on charge: does she swerve, when, and does she get her oars in?</summary>
        static void Roll(Galley g, Watch w, ObjectBase threat)
        {
            float p, a, b, ship;
            switch (g.Skill)
            {
                case ObjectBase.CrewSkill.Green: p = 0.85f; a = 9f; b = 13f; ship = 0.10f; break;
                case ObjectBase.CrewSkill.Trained: p = 0.70f; a = 7f; b = 10f; ship = 0.25f; break;
                case ObjectBase.CrewSkill.Seasoned: p = 0.55f; a = 6f; b = 8f; ship = 0.45f; break;
                case ObjectBase.CrewSkill.Veterans: p = 0.40f; a = 5f; b = 7f; ship = 0.65f; break;
                default: p = 0.25f; a = 4f; b = 6f; ship = 0.80f; break;
            }
            if (g.ReinforcedBow) p *= 0.15f;                                            // Syracuse: she welcomes the head-on
            if (Runner.Galleys.TryGetValue(threat, out var tg) && tg.ReinforcedBow) p = Mathf.Min(0.95f, p * 1.3f);
            w.WillFlinch = UnityEngine.Random.value < p;
            w.NerveT = UnityEngine.Random.Range(a, b);
            w.FlinchSide = UnityEngine.Random.value < 0.5f ? 1 : -1;
            if (Runner.Galleys.TryGetValue(threat, out var ag)) ship = Mathf.Clamp01(ship - 0.12f * ((int)ag.Skill - (int)g.Skill));   // a better attacker gives her less warning
            w.ShipsOars = false;              // she needs every oar to swerve: hers stay in the water
            Plugin.L.LogWarning($"Galley {g.Name}: nerve vs {Ships.Name(threat)} - {(w.WillFlinch ? $"will flinch at ~{w.NerveT:0} s to the {(w.FlinchSide > 0 ? "right" : "left")}, oars {(w.ShipsOars ? "in" : "left out")}" : "holds her course")}");
        }
        static readonly Dictionary<ObjectBase, List<Snap>> Hist = new Dictionary<ObjectBase, List<Snap>>();
        static float _now;
        /// <summary>What the kybernetes knows of a ship: where she was and how she headed 'lag' seconds ago.</summary>
        static Snap Seen(ObjectBase o, float lag)
        {
            if (!Hist.TryGetValue(o, out var h) || h.Count == 0) return null;
            float t = _now - lag; Snap best = h[0];
            foreach (var s in h) { if (s.T <= t) best = s; else break; }
            return best;
        }
        static readonly Dictionary<ObjectBase, Watch> W = new Dictionary<ObjectBase, Watch>();
        static float _clock;
        public static void Reset() { W.Clear(); Hist.Clear(); Calm.Clear(); _now = 0f; }

        public static float Range(ObjectBase.CrewSkill k)
        {
            switch (k)
            {
                case ObjectBase.CrewSkill.Green: return 200f;
                case ObjectBase.CrewSkill.Trained: return 300f;
                case ObjectBase.CrewSkill.Seasoned: return 400f;
                case ObjectBase.CrewSkill.Veterans: return 550f;
                default: return 700f;
            }
        }

        public static bool IsEnemyGalley(ObjectBase me, ObjectBase other)
            => other != null && me != null && other._taskforce != me._taskforce && Runner.Galleys.ContainsKey(other) && Runner.Galleys[other].OarCount > 0;

        public static void Tick(float dt)
        {
            _clock += dt; _now += dt; bool judge = _clock >= 0.5f; if (judge) _clock = 0f;
            // record every galley's track (a few times a second) so a kybernetes can act on what he saw 'lag' seconds ago
            if (judge)
                foreach (var kv in Runner.Galleys)
                {
                    var o = kv.Key; if (o == null || o.IsDestroyed) continue;
                    if (!Hist.TryGetValue(o, out var h)) { h = new List<Snap>(); Hist[o] = h; }
                    var tr = ((Component)o).transform; Vector3 f = tr.forward; f.y = 0f; f.Normalize(); Vector3 pp = tr.position; pp.y = 0f;
                    h.Add(new Snap { T = _now, P = pp, F = f, Kn = o._velocityInKnots });
                    while (h.Count > 0 && h[0].T < _now - 12f) h.RemoveAt(0);
                }
            foreach (var kv in Runner.Galleys)
            {
                var me = kv.Key; var g = kv.Value;
                if (me == null || me.IsDestroyed || me.IsPlayerObject || g.OarCount == 0 || !(me is Vessel v)) continue;
                if (!W.TryGetValue(me, out var w)) { w = new Watch(); W[me] = w; }
                var tm = ((Component)me).transform; Vector3 p = tm.position; p.y = 0f;
                // a galley that is herself ramming keeps her own helm (the ram steers her); only her nerve is tested, against her target
                bool ramming = !w.Flinched && RamLink.IsRamming(me);
                if (!ramming && w.FromRam && !w.Flinched) { Release(me); continue; }      // her ram is over: nothing left to fear
                if (ramming)
                {
                    w.FromRam = true;
                    var tg = RamLink.TargetOf(me);
                    if (tg == null || tg.IsDestroyed || !IsEnemyGalley(me, tg)) { Release(me); continue; }
                    if (w.Override) { try { me._playerCommandOverride = w.Prev; } catch { } w.Override = false; }
                    if (w.Threat != tg) { Roll(g, w, tg); w.Threat = tg; w.Away = 0f; }
                }
                else if (judge && !w.Flinched)
                {
                    // the most threatening enemy galley: bow pointed at us, closing, within his judgement
                    ObjectBase best = null; float bestT = float.MaxValue; float range = Range(g.Skill);
                    foreach (var kv2 in Runner.Galleys)
                    {
                        var o = kv2.Key; if (o == me || o == null || o.IsDestroyed || !IsEnemyGalley(me, o)) continue;
                        var sn = Seen(o, Kybernetes.Lag(g.Skill)); if (sn == null) continue;
                        Vector3 q = sn.P;
                        float d = (q - p).magnitude * Constants.UNITY_TO_METER; if (d > range) continue;
                        Vector3 of = sn.F;
                        float aimAngle = Vector3.Angle(of, (p - q).normalized);
                        float closing = Vector3.Dot(of, (p - q).normalized) * sn.Kn;
                        if (aimAngle > 30f || closing < 2f) continue;
                        float tti = d / (closing * 0.514444f);
                        if (tti < bestT) { bestT = tti; best = o; }
                    }
                    if (best != null && Calm.TryGetValue(me, out var calmT) && _now < calmT) best = null;
                    if (best != null && w.Threat != best) { Roll(g, w, best); w.Threat = best; w.AimErr = g.Skill == ObjectBase.CrewSkill.Green ? UnityEngine.Random.Range(-5f, 5f) : g.Skill == ObjectBase.CrewSkill.Trained ? UnityEngine.Random.Range(-3f, 3f) : 0f; w.Away = 0f; }
                    if (best == null && w.Threat != null) { w.Away += 0.5f; if (w.Away > 4f) { Release(me); continue; } }
                }
                if (w.Threat == null || w.Threat.IsDestroyed) continue;
                if (!ramming && !w.Override) { w.Prev = me._playerCommandOverride; w.Override = true; try { me._playerCommandOverride = true; } catch { } Plugin.L.LogWarning($"Galley {g.Name}: turning to face {Ships.Name(w.Threat)} (crew {Galley.SkillText(g.Skill)})"); }
                // he steers for where he SAW her (lag seconds ago), not where she is: a late swerve goes unseen until too late
                var seen = Seen(w.Threat, Kybernetes.Lag(g.Skill)); if (seen == null) continue;
                // the nerve test: as the bows close, a captain who fears the head-on swerves hard away
                if (w.WillFlinch && !w.Flinched)
                {
                    // fear works on what he sees now (it is his helm orders that lag): about a second of perception
                    var now1 = Seen(w.Threat, 1f) ?? seen;
                    float dM = (now1.P - p).magnitude * Constants.UNITY_TO_METER;
                    Vector3 sf = now1.F; float cl = Vector3.Dot(sf, (p - now1.P).normalized) * now1.Kn * 0.514444f + me._velocityInKnots * 0.514444f;
                    float L = 0f; try { L = (me._obp._length + w.Threat._obp._length) * 0.5f; } catch { }
                    float tti = cl > 0.5f ? Mathf.Max(0f, dM - L) / cl : 999f;
                    // fear only of a true head-on, the blow that wrecks both: her bow on the enemy and the enemy's bow on her
                    Vector3 mf = tm.forward; mf.y = 0f; mf.Normalize();
                    bool headOn = Vector3.Angle(mf, (now1.P - p).normalized) < 20f && Vector3.Angle(sf, (p - now1.P).normalized) < 20f;
                    if (tti <= w.NerveT && headOn)
                    {
                        if (ramming) { RamLink.Cancel(me); ramming = false; }          // she breaks off her own attack
                        if (!w.Override) { w.Prev = me._playerCommandOverride; w.Override = true; try { me._playerCommandOverride = true; } catch { } }
                        w.Flinched = true; w.FlinchUntil = _now + 14f; w.Exposed = -w.FlinchSide;   // turning right shows her port side
                        // she sheers off, she does not turn tail: a swerve of 8-15 deg, the greener the wider
                        float sheer = g.Skill == ObjectBase.CrewSkill.Green ? 15f : g.Skill == ObjectBase.CrewSkill.Trained ? 13f : g.Skill == ObjectBase.CrewSkill.Seasoned ? 11f : g.Skill == ObjectBase.CrewSkill.Veterans ? 9f : 8f;
                        w.FlinchHead = tm.eulerAngles.y + w.FlinchSide * sheer;
                        if (w.ShipsOars) g.ShipOars(w.Exposed, true);
                        // the one who kept her nerve holds straight on: her bow takes our side as we sheer off
                        if (RamLink.IsRamming(w.Threat) && RamLink.TargetOf(w.Threat) == me)
                        {
                            RamLink.Hold(w.Threat, 15f);
                            Ui.Alert(w.Threat, $"{Ships.Name(me)} loses her nerve! Holding on.");
                        }
                        Plugin.L.LogWarning($"Galley {g.Name}: loses her nerve at {dM:0} m ({tti:0.0} s) and swerves {(w.FlinchSide > 0 ? "right" : "left")}{(w.ShipsOars ? ", oars in" : "")}");
                    }
                }
                if (w.Flinched)
                {
                    Kybernetes.Bypass = true;
                    try { v.setRudderAngle(Mathf.Clamp(Mathf.DeltaAngle(tm.eulerAngles.y, w.FlinchHead) / 1.5f, -25f, 25f)); } catch { }
                    finally { Kybernetes.Bypass = false; }
                    if (_now >= w.FlinchUntil) { if (w.ShipsOars) g.ShipOars(w.Exposed, false); Calm[me] = _now + 30f; Release(me); }
                    continue;
                }
                if (ramming) continue;
                Vector3 tq = seen.P;
                float crs = Mathf.Atan2(tq.x - p.x, tq.z - p.z) * Mathf.Rad2Deg + w.AimErr;
                float delta = Mathf.DeltaAngle(tm.eulerAngles.y, crs);
                float rudder = Mathf.Abs(delta) < 4f ? 0f : Mathf.Clamp(delta / 2f, -25f, 25f);   // already bow-on: hold her steady
                Kybernetes.Bypass = true;
                try { v.setRudderAngle(rudder); } catch { }
                finally { Kybernetes.Bypass = false; }
            }
        }

        static void Release(ObjectBase me)
        {
            if (!W.TryGetValue(me, out var w)) return;
            if (w.Override) { try { me._playerCommandOverride = w.Prev; ((Vessel)me).setRudderAngle(0f); } catch { } }
            W.Remove(me);
        }
    }
}
