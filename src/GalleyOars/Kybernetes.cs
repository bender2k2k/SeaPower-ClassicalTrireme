using System;
using System.Collections.Generic;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// The kybernetes of an AI galley: he does not see and decide at once. The heading he steers for is re-judged only
    /// every few seconds, the more often the better he is (Green 6 s ... Ultra 0.8 s); in between he holds the course he
    /// last chose. So a green galley cannot swerve at the last moment to dodge a ram, while a
    /// veteran one can. The player's own galleys are steered by the player (the trierarch) and are not affected.
    /// </summary>
    internal static class Kybernetes
    {
        sealed class Mind { public float Heading; public double Next; }
        static readonly Dictionary<Vessel, Mind> Minds = new Dictionary<Vessel, Mind>();

        public static void Reset() { Minds.Clear(); RudderMinds.Clear(); }

        public static void Install(Harmony h)
        {
            try { h.Patch(AccessTools.Method(typeof(Vessel), nameof(Vessel.SetRudderToHeading)), prefix: new HarmonyMethod(typeof(Kybernetes), nameof(Pre))); }
            catch (Exception e) { Plugin.L.LogError("Kybernetes patch: " + e.Message); }
            try { h.Patch(AccessTools.Method(typeof(Vessel), nameof(Vessel.setRudderAngle)), prefix: new HarmonyMethod(typeof(Kybernetes), nameof(RudderPre))); }
            catch (Exception e) { Plugin.L.LogError("Kybernetes rudder patch: " + e.Message); }
        }

        public static float Lag(ObjectBase.CrewSkill k)
        {
            switch (k)
            {
                case ObjectBase.CrewSkill.Green: return Plugin.LagGreen.Value;
                case ObjectBase.CrewSkill.Trained: return Plugin.LagGreen.Value * 0.65f;
                case ObjectBase.CrewSkill.Seasoned: return Plugin.LagGreen.Value * 0.42f;
                case ObjectBase.CrewSkill.Veterans: return Plugin.LagGreen.Value * 0.25f;
                default: return Plugin.LagGreen.Value * 0.13f;
            }
        }

        /// <summary>
        /// Orders that steer the rudder directly (a ram by Ramming & Collisions): the rudder they ask for
        /// is read as a heading (rudder = delta / 2), and that heading too is re-judged only every few seconds.
        /// </summary>
        public static bool Bypass;
        static readonly Dictionary<Vessel, Mind> RudderMinds = new Dictionary<Vessel, Mind>();
        static void RudderPre(Vessel __instance, ref float set)
        {
            try
            {
                if (Bypass || __instance == null || __instance.IsPlayerObject || Plugin.LagGreen.Value <= 0f) return;
                if (!Runner.Galleys.TryGetValue(__instance, out var g) || g.OarCount == 0) return;
                float now = (float)GameTime.missionElapsedTime;
                float cur = ((Component)__instance).transform.eulerAngles.y;
                float wanted = cur + (Mathf.Abs(set) >= 24.9f ? Mathf.Sign(set) * 70f : 2f * set);
                if (!RudderMinds.TryGetValue(__instance, out var m)) { m = new Mind { Heading = wanted, Next = now + Lag(g.Skill) }; RudderMinds[__instance] = m; return; }
                if (now >= m.Next) { m.Heading = wanted; m.Next = now + Lag(g.Skill) * UnityEngine.Random.Range(0.7f, 1.3f); return; }
                float r = Mathf.Clamp(Mathf.DeltaAngle(cur, m.Heading) / 2f, -25f, 25f);
                if (Mathf.Abs(r) > 0.25f && Mathf.Abs(r) < 1f) r = Mathf.Sign(r);
                set = r;
            }
            catch { }
        }

        static void Pre(Vessel __instance, ref float deltaHeading)
        {
            try
            {
                if (__instance == null || __instance.IsPlayerObject || Plugin.LagGreen.Value <= 0f) return;
                if (!Runner.Galleys.TryGetValue(__instance, out var g) || g.OarCount == 0) return;
                float now = (float)GameTime.missionElapsedTime;
                float cur = ((Component)__instance).transform.eulerAngles.y;
                if (!Minds.TryGetValue(__instance, out var m)) { m = new Mind { Heading = cur + deltaHeading, Next = now + Lag(g.Skill) }; Minds[__instance] = m; return; }
                if (now >= m.Next) { m.Heading = cur + deltaHeading; m.Next = now + Lag(g.Skill) * UnityEngine.Random.Range(0.7f, 1.3f); return; }
                deltaHeading = Mathf.DeltaAngle(cur, m.Heading);      // still steering for what he decided last time
            }
            catch { }
        }
    }
}
