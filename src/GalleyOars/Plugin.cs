using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    /// <summary>
    /// Galleys: oars, rig and rowers for oared warships.
    /// - Oars: submodels with mesh "grc_oar_*" row with a stroke rate that follows the speed.
    /// - Rig: parts "grc_rig_*" raised / lowered and sail set / furled from the right-click menu, poses from the [Galley] section of the unit's ini.
    /// - Rowers: stamina; sprint (ramming speed) lasts minutes, cruise hours; they rest under sail or stopped.
    /// - Sail: speed from the wind (direction and strength); with the mast up the ship steers worse and is seen from farther away.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.silvio.seapower.galleyoars";
        public const string Name = "Galleys";
        public const string Version = "1.2.0";
        internal static ManualLogSource L;
        internal static Harmony H;
        internal static ConfigEntry<float> MinRate, SprintRate, SweepFwd, SweepAft, Lift, DriveShare;
        internal static ConfigEntry<string> MeshPrefix;
        internal static ConfigEntry<bool> SoundOn, AulosOn, PaeanOn;
        internal static ConfigEntry<int> SmoothRowers; internal static ConfigEntry<bool> FineTextures, AiSails;
        internal static ConfigEntry<float> SoundVolume, AulosVolume;
        internal static ConfigEntry<bool> Stamina, RowerAlerts;
        internal static ConfigEntry<float> SprintDrainPerMin, CruiseDrainPerMin, RestPerMin, SailRestPerMin, LagGreen;

        private void Awake()
        {
            L = Logger;
            MinRate     = Config.Bind("Oars", "MinStrokesPerMinute", 18f, "Strokes per minute just above standstill.");
            SprintRate  = Config.Bind("Oars", "SprintStrokesPerMinute", 46f, "Strokes per minute at sprint speed (Olympias: 38-50).");
            SweepFwd    = Config.Bind("Oars", "CatchAngle", 28f, "Degrees the blade reaches toward the bow at the catch.");
            SweepAft    = Config.Bind("Oars", "FinishAngle", 22f, "Degrees the blade reaches toward the stern at the finish.");
            Lift        = Config.Bind("Oars", "RecoveryLift", 9f, "Degrees the blade is raised during the recovery.");
            DriveShare  = Config.Bind("Oars", "DriveShare", 0.45f, "Fraction of the cycle spent with the blade in the water.");
            MeshPrefix  = Config.Bind("Oars", "OarMeshPrefix", "grc_oar_", "Submodel mesh names that are animated as oars.");
            Stamina     = Config.Bind("Rowers", "Stamina", true, "Rowers tire: above cruise speed the stamina drains, and the top speed falls with it.");
            SprintDrainPerMin = Config.Bind("Rowers", "SprintDrainPerMinute", 12f, "Stamina (%) lost per game minute at sprint speed (100% lasts ~8 minutes).");
            CruiseDrainPerMin = Config.Bind("Rowers", "CruiseDrainPerMinute", 0.4f, "Stamina (%) lost per game minute at cruise speed (hours).");
            RestPerMin  = Config.Bind("Rowers", "RestPerMinute", 4f, "Stamina (%) recovered per game minute when stopped (half of it at slow speed).");
            SailRestPerMin = Config.Bind("Rowers", "SailRestPerMinute", 3f, "Stamina (%) recovered per game minute under sail.");
            LagGreen = Config.Bind("Kybernetes", "ReactionSecondsGreen", 6f, "How often (game seconds) a green AI kybernetes re-judges where to steer; better crews faster (Trained x0.65, Seasoned x0.42, Veterans x0.25, Ultra x0.13). 0 = instant, as in the base game.");
            SoundOn = Config.Bind("Sound", "Enabled", true, "Oars, hull wash, aulos, paean and breaking oars (clips in audio/galleys/).");
            SoundVolume = Config.Bind("Sound", "Volume", 1f, "Master volume of the galley sounds (0-2).");
            AulosOn = Config.Bind("Sound", "Aulos", true, "The aulos player sets the stroke.");
            AulosVolume = Config.Bind("Sound", "AulosVolume", 0.35f, "Volume of the aulos (0-1).");
            PaeanOn = Config.Bind("Sound", "Paean", true, "The crew sings the paean as she goes in to ram.");
            SmoothRowers = Config.Bind("Performance", "SmoothRowers", 2, "Of how many ships near the camera the rowers move without steps (0: none).");
            FineTextures = Config.Bind("Performance", "FineTextures", true, "Smaller copies of the textures for distant ships, and the relief of planks and cloth.");
            AiSails = Config.Bind("Sails", "AiSails", true, "AI galleys step the mast and sail when the wind serves and no enemy is near (needs Sailing); they lower it when one comes.");
            RowerAlerts = Config.Bind("Rowers", "Alerts", true, "Messages when the rowers tire or recover.");
            H = new Harmony("com.silvio.seapower.galleyoars");
            Avoidance.Install(H);
            Kybernetes.Install(H);
            var go = new GameObject("Galleys_Runner");
            DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave;
            var rn = go.AddComponent<Runner>(); Sound.Load(rn);
            L.LogWarning("Galleys " + Version + " loaded");
        }
    }

    internal class Runner : MonoBehaviour
    {
        internal static readonly Dictionary<ObjectBase, Galley> Galleys = new Dictionary<ObjectBase, Galley>();
        private readonly HashSet<ObjectBase> _plain = new HashSet<ObjectBase>();
        private float _scan;
        private object _mission;

        private void LateUpdate()
        {
            try
            {
                var om = Singleton<ObjectsManager>.Instance;
                if (om == null || om._listOfAllUnits == null || om._listOfAllUnits.Count == 0) { if (Galleys.Count > 0) { Galleys.Clear(); _plain.Clear(); } return; }
                object key = Globals._playerTaskforce;
                if (!ReferenceEquals(key, _mission)) { _mission = key; foreach (var x in Galleys.Values) x.Free(); Galleys.Clear(); _plain.Clear(); Ships.Reset(); Kybernetes.Reset(); Defence.Reset(); Sweep.Reset(); Ui.InstallOnce(Plugin.H); }
                _scan -= Time.unscaledDeltaTime;
                if (_scan <= 0f) { _scan = 2f; Scan(om); }
                float dt = GameTime.deltaTime;
                if (dt <= 0f) return;
                List<ObjectBase> dead = null;
                foreach (var kv in Galleys)
                {
                    var g = kv.Value;
                    if (g.Unit == null || g.Root == null || g.Unit.IsDestroyed) { try { if (g.Unit != null) g.Wreck(); } catch { } (dead ??= new List<ObjectBase>()).Add(kv.Key); continue; }
                    try { g.Tick(dt); } catch (Exception e) { Plugin.L.LogError("Galley " + g.Name + ": " + e); (dead ??= new List<ObjectBase>()).Add(kv.Key); }
                }
                if (dead != null) foreach (var d in dead) { if (Galleys.TryGetValue(d, out var x)) x.Free(); Galleys.Remove(d); }
                Defence.Tick(dt);
                Sweep.Tick(dt);
            }
            catch (Exception e) { Plugin.L.LogError("Galleys: " + e); enabled = false; }
        }

        private void Scan(ObjectsManager om)
        {
            foreach (var u in om._listOfAllUnits)
            {
                if (u == null || u.IsDestroyed || Galleys.ContainsKey(u) || _plain.Contains(u)) continue;
                var g = Galley.TryCreate(u);
                if (g == null) { if (u._obp != null && u._obp._lod0Parent != null) _plain.Add(u); continue; }
                Galleys[u] = g; Paint.Ship(u);
                Plugin.L.LogWarning($"Galley found: {g.Name} - {g.OarCount} oars, {g.RigCount} rig parts, rig {g.State}");
            }
        }
    }
}
