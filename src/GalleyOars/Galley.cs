using System;
using System.Collections.Generic;
using System.Globalization;
using SeaPower;
using UnityEngine;

namespace GalleyOars
{
    internal enum RigState { Stowed, Raising, Stepped, Setting, Sailing, Furling, Lowering }

    internal class RigPart
    {
        public Transform T; public string Mesh;
        public Vector3 UpPos, DownPos; public Quaternion UpRot, DownRot;
        public bool HasDown, IsSail, IsFurl, IsLines, IsMast;
    }

    internal class CrewMan { public Transform T; public Quaternion Rest; public Vector3 RestPos; public bool Mirror; public float Phase, Brace; public int Role, Index; }

    internal class Galley
    {
        readonly List<CrewMan> _crew = new List<CrewMan>();
        float _curYaw; bool _rowingNow;
        /// <summary>Heavy catheads (the Corinthian / Syracusan refit): her captain does not fear a head-on meeting.</summary>
        public bool ReinforcedBow;
        public ObjectBase Unit; public Vessel Vessel; public Transform Root; public string Name;
        // oars
        readonly List<Transform> _oars = new List<Transform>(); readonly List<Quaternion> _rest = new List<Quaternion>();
        readonly List<Vector3> _liftAxis = new List<Vector3>(); readonly List<float> _side = new List<float>();
        float _phase, _amp, _rate; Vector3 _lastPos; bool _hasLast;
        bool[] _broken; readonly float[] _shipped = new float[2]; readonly bool[] _shipOrder = new bool[2];   // [0] port, [1] starboard
        public int BrokenCount { get; private set; }
        // rig
        readonly List<RigPart> _rig = new List<RigPart>();
        public RigState State = RigState.Stowed;
        float _mast;   // 0 lowered .. 1 raised
        float _sail;   // 0 furled .. 1 set
        float _raiseSec = 120f, _sailSec = 30f, _sailMaxKn = 8f, _sailRudder = 0.55f, _sailVisual = 2f;
        // rowers
        internal Sound.Voice Voice;
        public float Stamina = 100f; float _cruiseKn = 5.5f, _sprintKn = 9f; int _alertLevel;
        // base values
        float _baseMaxKn, _baseRudder, _baseVisual, _baseSide;
        // ---------------------------------------------------------------- crew quality (the rowers made the trireme)
        public ObjectBase.CrewSkill Skill => Unit?._crew != null ? Unit._crew.OverallSkill : ObjectBase.CrewSkill.Trained;
        /// <summary>sprint, cruise, helm and fatigue factors: a green crew is slow, clumsy and tires fast; an elite one is the Athenian fleet.</summary>
        public void CrewFactors(out float sprint, out float cruise, out float helm, out float fatigue)
        {
            switch (Skill)
            {
                case ObjectBase.CrewSkill.Green:    sprint = 0.78f; cruise = 0.85f; helm = 0.65f; fatigue = 1.45f; break;
                case ObjectBase.CrewSkill.Trained:  sprint = 0.88f; cruise = 0.92f; helm = 0.80f; fatigue = 1.20f; break;
                case ObjectBase.CrewSkill.Seasoned: sprint = 0.95f; cruise = 0.97f; helm = 0.92f; fatigue = 1.05f; break;
                case ObjectBase.CrewSkill.Ultra:    sprint = 1.06f; cruise = 1.03f; helm = 1.15f; fatigue = 0.85f; break;
                default:                            sprint = 1.00f; cruise = 1.00f; helm = 1.00f; fatigue = 1.00f; break;   // Veterans
            }
        }
        public static string SkillText(ObjectBase.CrewSkill k)
            => k == ObjectBase.CrewSkill.Green ? "green" : k == ObjectBase.CrewSkill.Trained ? "trained" : k == ObjectBase.CrewSkill.Seasoned ? "seasoned" : k == ObjectBase.CrewSkill.Veterans ? "veteran" : "elite";
        float _baseTurnRate;

        public int OarCount => _oars.Count; public int RigCount => _rig.Count;
        public bool HasRig => _rig.Count > 0;
        public float WindFactorShown; public float SailSpeedShown;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Galley TryCreate(ObjectBase u)
        {
            var obp = u._obp; if (obp == null || obp._lod0Parent == null) return null;
            var root = obp._lod0Parent.transform;
            var g = new Galley { Unit = u, Vessel = u as Vessel, Root = root, Name = u.getUIDAndName() };
            string prefix = (Plugin.MeshPrefix.Value ?? "").TrimEnd('_'); if (prefix.Length == 0) prefix = "grc_oar";      // one mesh for all the banks, or grc_oar_<bank>
            var parts = new Dictionary<string, RigPart>(StringComparer.OrdinalIgnoreCase);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (g._rowers.Take(t, t.name.ToLowerInvariant())) continue;
                if (t.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    g._oars.Add(t); g._rest.Add(t.localRotation);
                    Vector3 d = t.localRotation * Vector3.right;
                    g._liftAxis.Add(Vector3.Cross(d, Vector3.up).normalized);
                    g._side.Add(t.localPosition.x >= 0f ? 1f : -1f);
                }
                else if (t.name.StartsWith("grc_crew_", StringComparison.OrdinalIgnoreCase) || t.name.StartsWith("grc_steer", StringComparison.OrdinalIgnoreCase))
                {
                    if (t.GetComponent<MeshFilter>() == null && t.childCount == 0) continue;
                    string n = t.name.ToLowerInvariant();
                    g._crew.Add(new CrewMan { T = t, Rest = t.localRotation, RestPos = t.localPosition, Mirror = t.localScale.x < 0f, Phase = UnityEngine.Random.Range(0f, 6.28f),
                        Role = n.Contains("thranite") ? 1 : n.Contains("kybernetes") ? 2 : n.Contains("steer") ? 3 : n.Contains("hoplite") || n.Contains("shield") ? 4 : n.Contains("archer") ? 5 : n.Contains("auletes") ? 6 : 7 });
                }
                else if (t.name.StartsWith("grc_rig_", StringComparison.OrdinalIgnoreCase) && !parts.ContainsKey(t.name))
                {
                    var p = new RigPart { T = t, Mesh = t.name, UpPos = t.localPosition, UpRot = t.localRotation };
                    string n = t.name.ToLowerInvariant();
                    p.IsSail = n.EndsWith("_sail") || n.Contains("_set_"); p.IsFurl = n.EndsWith("_furl") || n.Contains("_furled_"); p.IsLines = n.EndsWith("_lines"); p.IsMast = n.EndsWith("_mast");
                    parts[t.name] = p;
                }
            }
            if (g._oars.Count == 0 && parts.Count == 0) return null;
            g._broken = new bool[g._oars.Count];
            // a hoplite and his shield are two models in the same place: they come and go together
            var places = new List<Vector3>();
            foreach (var c in g._crew)
            {
                if (c.Role != 4) continue;
                int at = places.FindIndex(q => (q - c.RestPos).sqrMagnitude < 1e-8f); if (at < 0) { at = places.Count; places.Add(c.RestPos); }
                c.Index = at; c.Phase = at * 1.7f;
            }
            g._rig.AddRange(parts.Values);
            g.ReadIni(parts);
            if (g.Vessel != null)
            {
                g._baseMaxKn = g.Vessel.VP._maxForwardVelocityInKnots;
                g._baseRudder = g.Vessel.VP._rudderForce;
                g._baseTurnRate = g.Vessel.VP._rudderTurnRate;
            }
            if (u._sensorData != null) { g._baseVisual = u._sensorData._visualIdentificationRange; g._baseSide = u._sensorData._sideAreaM2; }
            if (g._sprintKn <= 0f) g._sprintKn = g._baseMaxKn;
            g.ApplyRig(); g.ApplyEffects();
            return g;
        }

        void ReadIni(Dictionary<string, RigPart> parts)
        {
            try
            {
                var obp = Unit._obp;
                string folder = string.IsNullOrEmpty(obp._objectIniFolder) ? "vessels" : obp._objectIniFolder;
                var ini = Utils.openIniFile("/" + folder, "/" + obp._objectIniName + ".ini", false);
                if (ini == null || !ini.doesSectionExist("Galley")) { _sprintKn = 0f; return; }
                string def = ini.readValue("Galley", "RigDefault", "Stowed", performLogging: false);
                _raiseSec = ini.readValue("Galley", "RaiseSeconds", 120f, performLogging: false);
                _sailSec = ini.readValue("Galley", "SailSeconds", 30f, performLogging: false);
                _sailMaxKn = ini.readValue("Galley", "SailMaxKnots", 8f, performLogging: false);
                _sailRudder = ini.readValue("Galley", "SailRudderFactor", 0.55f, performLogging: false);
                _sailVisual = ini.readValue("Galley", "SailVisualFactor", 2f, performLogging: false);
                _cruiseKn = ini.readValue("Galley", "CruiseKnots", 5.5f, performLogging: false);
                _sprintKn = ini.readValue("Galley", "SprintKnots", 0f, performLogging: false);
                ReinforcedBow = ini.readValue("Galley", "ReinforcedBow", "false", performLogging: false).Trim().ToLowerInvariant() == "true";
                foreach (var p in parts.Values)
                {
                    string v = ini.readValue("Galley", "Stowed_" + p.Mesh, "", performLogging: false);
                    if (string.IsNullOrEmpty(v)) continue;
                    var halves = v.Split('|'); if (halves.Length != 2) continue;
                    p.DownPos = Vec(halves[0]); p.DownRot = Quaternion.Euler(Vec(halves[1])); p.HasDown = true;
                }
                switch (def.Trim().ToLowerInvariant())
                {
                    case "stepped": State = RigState.Stepped; _mast = 1f; _sail = 0f; break;
                    case "sailing": State = RigState.Sailing; _mast = 1f; _sail = 1f; break;
                    default: State = RigState.Stowed; _mast = 0f; _sail = 0f; break;
                }
                if (_rig.Count == 0) { State = RigState.Stowed; }
            }
            catch (Exception e) { Plugin.L.LogError("Galley ini: " + e.Message); }
        }

        static Vector3 Vec(string s)
        {
            var a = s.Split(','); var r = Vector3.zero;
            for (int i = 0; i < 3 && i < a.Length; i++) { float f; float.TryParse(a[i].Trim(), NumberStyles.Float, Inv, out f); r[i] = f; }
            return r;
        }

        // ---------------------------------------------------------------- orders
        public bool CanRaise => HasRig && State == RigState.Stowed;
        public bool CanLower => HasRig && State == RigState.Stepped;
        public bool CanSet => HasRig && State == RigState.Stepped;
        public bool CanFurl => HasRig && State == RigState.Sailing;
        public void Raise() { if (CanRaise) { State = RigState.Raising; Ui.Alert(Unit, "Raising the mast"); } }
        public void Lower() { if (CanLower) { State = RigState.Lowering; Ui.Alert(Unit, "Lowering the mast"); } }
        public void SetSail() { if (CanSet) { State = RigState.Setting; Ui.Alert(Unit, "Setting sail"); } }
        public void Furl() { if (CanFurl) { State = RigState.Furling; Ui.Alert(Unit, "Furling the sail"); } }
        /// <summary>The oars are in and she goes by the wind.</summary>
        public bool UnderSail => _link != null ? !_link.Oars : State == RigState.Sailing || State == RigState.Setting || State == RigState.Furling;

        // ---------------------------------------------------------------- with Sailing: she has the sails, we have the masts and the oars
        SailLink _link; bool _linked, _sailWhenUp, _downWhenIn; float _aiSail; float _nextLink;
        public bool Linked => _link != null;
        public bool MastUp => _mast >= 0.999f;
        public bool CanMakeSail => HasRig && Linked && (State == RigState.Stowed || State == RigState.Stepped && _link.Furled);
        public bool CanClear => HasRig && Linked && (State == RigState.Raising || State == RigState.Stepped);

        /// <summary>One order for the whole: masts up, sails set, oars in.</summary>
        public void MakeSail()
        {
            if (!CanMakeSail) return;
            _downWhenIn = false; _sailWhenUp = true;
            if (State == RigState.Stowed) { State = RigState.Raising; Ui.Alert(Unit, "Stepping the masts to make sail"); }
        }

        /// <summary>One order for the whole: oars out, sails in, masts down.</summary>
        public void ClearForBattle()
        {
            if (!CanClear) return;
            _sailWhenUp = false; _downWhenIn = true;
            _link.Oars = true; if (!_link.Furled) _link.Furled = true;
            if (State == RigState.Raising) { State = RigState.Lowering; _downWhenIn = false; }
            Ui.Alert(Unit, "Clear for battle: oars out, sails in, masts down");
        }

        /// <summary>Hand the rig over to Sailing (masts up, everything square and full size), or take it back.</summary>
        void SetRig(bool up)
        {
            if (!up) { _link.RigDown = true; ApplyRig(); return; }
            _theirs = false; ApplyRig();
            foreach (var p in _rig) if (p.IsSail && p.T != null) p.T.localScale = Vector3.one;
            _link.RigUp(); _theirs = true; ApplyRig();
        }
        bool _theirs;

        void TickLink(float dt)
        {
            if (_link == null)
            {
                if ((_nextLink -= dt) > 0f) return; _nextLink = 1f;
                _link = SailLink.Of(Unit); if (_link == null) return;
                if (!_linked)
                {
                    _linked = true; Plugin.L.LogWarning($"Galley {Name}: her sails are worked by Sailing");
                    bool sail = State == RigState.Sailing; if (sail) State = RigState.Stepped;
                    SetRig(MastUp); if (_link.Oars == sail) _link.Oars = !sail; if (_link.Furled == sail) _link.Furled = !sail;
                    _sail = 0f;
                }
            }
            OarState(out float power, out _);
            _link.OarKn = Mathf.Max(0.4f, RowingCapKn() * Mathf.Max(0.12f, power));
            bool up = MastUp && State == RigState.Stepped;
            if (_link.RigDown == up) SetRig(up);
            if (up && _sailWhenUp) { _sailWhenUp = false; if (_link.Furled) _link.Furled = false; _link.Oars = false; }
            if (_downWhenIn && _link.Furled && _link.Set < 0.03f && State == RigState.Stepped) { _downWhenIn = false; State = RigState.Lowering; _link.RigDown = true; }
            if (!Unit.IsPlayerObject) AiSail(dt);
        }

        /// <summary>An AI galley on passage spares her rowers when the wind serves; with an enemy near she fights with her masts down.</summary>
        void AiSail(float dt)
        {
            if ((_aiSail -= dt) > 0f || !HasRig) return; _aiSail = 10f;
            float near = float.MaxValue; Vector3 p = ((Component)Unit).transform.position;
            foreach (var o in Singleton<ObjectsManager>.Instance._listOfAllUnits)
            {
                if (o == null || o.IsDestroyed || !(o is Vessel) || o._taskforce != Globals._playerTaskforce && o._taskforce != Globals._enemyTaskforce || o._taskforce == Unit._taskforce) continue;
                near = Mathf.Min(near, (((Component)o).transform.position - p).magnitude * Constants.UNITY_TO_METER);
            }
            if (near < 5500f || RamLink.IsRamming(Unit)) { if (State == RigState.Stepped || State == RigState.Raising) ClearForBattle(); return; }
            if (!Plugin.AiSails.Value || near < 11000f || _downWhenIn || _sailWhenUp) return;
            bool serves = _link.Twa > 100f && _link.WindKn > 7f && _link.WindKn < 24f, moving = Mathf.Abs(Unit._velocityInKnots) > 1f;
            if (serves && moving && CanMakeSail) MakeSail();
            else if (State == RigState.Stepped && !_link.Oars && (_link.Twa < 82f || _link.WindKn < 4f)) { _link.Oars = true; if (!_link.Furled) _link.Furled = true; }
        }

        bool _dmg; float _dmgLook;
        /// <summary>The game shows her damaged model: the men and the rig of the sound one stay away.</summary>
        bool Damaged()
        {
            if (Time.unscaledTime < _dmgLook) return _dmg; _dmgLook = Time.unscaledTime + 0.3f; _dmg = _wrecked;
            var l = Unit._obp._damageObjects; if (!_dmg && l != null) foreach (var o in l) if (o != null && o.activeInHierarchy && o.name.IndexOf("hull_d", StringComparison.OrdinalIgnoreCase) >= 0) { _dmg = true; break; }
            return _dmg;
        }

        // ---------------------------------------------------------------- per frame
        public void Tick(float dt)
        {
            float before = _mast + 10f * _sail;
            switch (State)
            {
                case RigState.Raising: _mast = Mathf.MoveTowards(_mast, 1f, dt / Mathf.Max(1f, _raiseSec)); if (_mast >= 1f) { State = RigState.Stepped; Ui.Alert(Unit, "Mast raised"); } break;
                case RigState.Lowering: _mast = Mathf.MoveTowards(_mast, 0f, dt / Mathf.Max(1f, _raiseSec)); if (_mast <= 0f) { State = RigState.Stowed; Ui.Alert(Unit, "Mast lowered: ready for battle"); } break;
                case RigState.Setting: _sail = Mathf.MoveTowards(_sail, 1f, dt / Mathf.Max(1f, _sailSec)); if (_sail >= 1f) { State = RigState.Sailing; Ui.Alert(Unit, "Under sail"); } break;
                case RigState.Furling: _sail = Mathf.MoveTowards(_sail, 0f, dt / Mathf.Max(1f, _sailSec)); if (_sail <= 0f) { State = RigState.Stepped; Ui.Alert(Unit, "Sail furled: rowing"); } break;
            }
            if (_mast + 10f * _sail != before) ApplyRig();
            TickLink(dt);
            UpdateRowers(dt);
            ApplyEffects();
            AnimateOars(dt);
            AnimateCrew(dt);
        }

        // ---------------------------------------------------------------- crew on deck
        void AnimateCrew(float dt)
        {
            if (_crew.Count == 0) return;
            bool damaged = Damaged();
            var u = Unit; bool sinking = u.Compartments != null && u.Compartments._isSinking;
            float time = (float)GameTime.missionElapsedTime;
            float rudder = 0f; try { if (Vessel != null) rudder = Vessel.getCurrentRudderAngle(); } catch { }
            int men = BoardingLink.Men(u);
            // brace for impact: a ram under way and the target close
            bool brace = false;
            try
            {
                if (RamLink.IsRamming(u))
                {
                    var tgt = RamLink.TargetOf(u);
                    if (tgt != null && (((Component)tgt).transform.position - ((Component)u).transform.position).magnitude * Constants.UNITY_TO_METER < 150f) brace = true;
                }
            }
            catch { }
            float M2U = Constants.METER_TO_UNITY;
            foreach (var c in _crew)
            {
                if (c.T == null) continue;
                switch (c.Role)
                {
                    case 1: // thranite: leans with the stroke, toward the stern at the catch
                    {
                        float side = c.T.localPosition.x >= 0f ? 1f : -1f;
                        float lean = _rowingNow && OarsOut(side) ? _curYaw * 0.8f : 0f;
                        if (sinking) lean = 25f;
                        c.T.localRotation = c.Rest * Quaternion.AngleAxis(-lean, Vector3.right);
                        break;
                    }
                    case 2: c.T.localRotation = c.Rest * Quaternion.AngleAxis(-rudder * 0.6f, Vector3.up); break;
                    case 3: c.T.localRotation = c.Rest * Quaternion.AngleAxis((c.Mirror ? -1f : 1f) * rudder * 1.2f, Vector3.up); break;
                    case 4: // hoplites: as many as the boarding party has men; they crouch before the blow
                    {
                        bool vis = !damaged && (men < 0 || c.Index < men);
                        if (c.T.gameObject.activeSelf != vis) c.T.gameObject.SetActive(vis);
                        c.Brace = Mathf.MoveTowards(c.Brace, brace ? 1f : 0f, dt * 1.5f);
                        float sway = Mathf.Sin(time * 0.6f + c.Phase) * 2.5f;
                        c.T.localRotation = c.Rest * Quaternion.AngleAxis(sway, Vector3.forward) * Quaternion.AngleAxis(8f * c.Brace, Vector3.right);
                        c.T.localPosition = c.RestPos + Vector3.down * (0.08f * M2U * c.Brace);
                        break;
                    }
                    case 6: c.T.localRotation = c.Rest * Quaternion.AngleAxis(_rowingNow ? _curYaw * 0.15f : Mathf.Sin(time + c.Phase) * 2f, Vector3.right); break;
                    default: c.T.localRotation = c.Rest * Quaternion.AngleAxis(Mathf.Sin(time * 0.5f + c.Phase) * 2f, Vector3.forward); break;
                }
            }
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        void ApplyRig()
        {
            bool n0(RigPart p, string mast) => !p.IsLines && p.Mesh.IndexOf(mast, StringComparison.OrdinalIgnoreCase) >= 0 && _link.Lost(mast);
            if (_mast < 0.999f) _theirs = false;
            bool theirs = _link != null && _theirs;            // masts up: yards and sails are Sailing's from here on
            float tm = Smooth(_mast / 0.7f), ty = Smooth((_mast - 0.55f) / 0.45f);
            foreach (var p in _rig)
            {
                if (p.T == null) continue;
                if (p.HasDown && !theirs)
                {
                    float t = p.IsMast ? tm : ty;
                    p.T.localPosition = Vector3.Lerp(p.DownPos, p.UpPos, t);
                    p.T.localRotation = Quaternion.Slerp(p.DownRot, p.UpRot, t);
                }
                bool vis = true;
                if (_link != null && (n0(p, "main") || n0(p, "fore") || p.IsLines && (_link.Lost("main") || _link.Lost("fore")))) vis = false;     // carried away
                else if (p.IsLines) vis = _mast >= 0.999f;
                else if (theirs && (p.IsSail || p.IsFurl)) continue;
                else if (p.IsSail) { vis = _sail > 0.01f; p.T.localScale = new Vector3(1f, Mathf.Max(0.02f, _sail), 1f); }
                else if (p.IsFurl) vis = _sail < 0.5f;
                if (p.T.gameObject.activeSelf != vis) p.T.gameObject.SetActive(vis);
            }
        }

        // ---------------------------------------------------------------- rowers, sail, effects
        void UpdateRowers(float dt)
        {
            if (!Plugin.Stamina.Value || _oars.Count == 0) { Stamina = 100f; return; }
            float kn = Mathf.Abs(Unit._velocityInKnots), min = dt / 60f, rate;
            if (UnderSail) rate = Plugin.SailRestPerMin.Value;
            else if (kn < 0.5f) rate = Plugin.RestPerMin.Value;
            else if (kn <= _cruiseKn * 0.75f) rate = 0.5f * Plugin.RestPerMin.Value;
            else if (kn <= _cruiseKn + 0.25f) rate = -Plugin.CruiseDrainPerMin.Value;
            else rate = -Mathf.Lerp(1.5f, Plugin.SprintDrainPerMin.Value, Mathf.Clamp01((kn - _cruiseKn) / Mathf.Max(0.5f, _sprintKn - _cruiseKn)));
            { float a, b, c2, fat; CrewFactors(out a, out b, out c2, out fat); if (rate < 0f) rate *= fat; else rate /= Mathf.Max(0.5f, fat); }
            Stamina = Mathf.Clamp(Stamina + rate * min, 0f, 100f);
            if (Plugin.RowerAlerts.Value && Unit._taskforce == Globals._playerTaskforce)
            {
                int lvl = Stamina < 10f ? 2 : Stamina < 30f ? 1 : 0;
                if (lvl > _alertLevel) Ui.Alert(Unit, lvl == 2 ? "Rowers exhausted: the ship can barely make way" : "Rowers tiring: ramming speed will not last");
                else if (lvl == 0 && _alertLevel > 0 && Stamina > 60f) Ui.Alert(Unit, "Rowers rested");
                if (lvl > _alertLevel || (lvl == 0 && Stamina > 60f)) _alertLevel = lvl;
            }
        }

        /// <summary>
        /// Helm against speed. Slow, a galley turns on her oars (one side backing water): tight, and the better the
        /// crew the tighter. At sprint speed only the steering oars bite and the hull carries her on: the turn opens
        /// up (the game would otherwise turn faster the faster she goes). 1 at cruise, up to +40% stopped (x crew),
        /// down to 40% at sprint.
        /// </summary>
        public float SpeedHelm(float crewHelm)
        {
            float kn = Mathf.Abs(Unit._velocityInKnots);
            float fs, fc, fh, ff; CrewFactors(out fs, out fc, out fh, out ff);
            float cruise = Mathf.Max(1f, _cruiseKn * fc), sprint = Mathf.Max(cruise + 0.5f, _sprintKn * fs);
            if (kn <= cruise) return 1f + 0.4f * (1f - kn / cruise) * Mathf.Clamp01(crewHelm);
            return Mathf.Max(0.35f, Mathf.Lerp(1f, 0.4f, (kn - cruise) / (sprint - cruise)));
        }

        public float RowingCapKn()
        {
            float fs, fc, fh, ff; CrewFactors(out fs, out fc, out fh, out ff);
            float sprint = _sprintKn * fs, cruise = _cruiseKn * fc;
            if (!Plugin.Stamina.Value) return sprint;
            if (Stamina < 5f) return cruise * 0.55f;
            return cruise + (sprint - cruise) * Mathf.Clamp01((Stamina - 10f) / 30f);
        }

        public float SailSpeedKn()
        {
            float windKn = 0f; Vector3 windTo = Vector3.forward;
            try { var cm = Singleton<CloudsManager>.Instance; windKn = cm.GetWindSpeedInKnots(); windTo = cm.GetWindDirectionVector(); } catch { }
            Vector3 f = ((Component)Unit).transform.forward; f.y = 0f; f.Normalize(); windTo.y = 0f; windTo.Normalize();
            float ang = Vector3.Angle(f, windTo);           // 0 = running before the wind
            float k = ang <= 60f ? 1f : ang <= 90f ? Mathf.Lerp(1f, 0.7f, (ang - 60f) / 30f) : ang <= 130f ? Mathf.Lerp(0.7f, 0f, (ang - 90f) / 40f) : 0f;
            WindFactorShown = k;
            SailSpeedShown = _sailMaxKn * k * Mathf.Clamp01(windKn / 14f);
            return SailSpeedShown;
        }

        void ApplyEffects()
        {
            if (Vessel == null) return;
            float cap = _baseMaxKn;
            float power = 1f, imb = 0f; if (_oars.Count > 0) OarState(out power, out imb);
            float cfs, cfc, cfh, cff; CrewFactors(out cfs, out cfc, out cfh, out cff);
            if (_oars.Count > 0 && _sprintKn > 0f) cap = Mathf.Min(_baseMaxKn * Mathf.Max(1f, cfs), RowingCapKn() * Mathf.Max(0.12f, power));
            if (State == RigState.Sailing) cap = Mathf.Max(0.5f, Mathf.Min(_baseMaxKn, SailSpeedKn()));
            if (_link == null) Vessel.VP._maxForwardVelocityInKnots = cap;      // otherwise Sailing sets her speed, from the oars and the wind
            Vessel.VP._rudderForce = _baseRudder * Mathf.Lerp(1f, _sailRudder, _mast) * (1f - 0.6f * imb) * (_oars.Count > 0 && !UnderSail ? cfh * SpeedHelm(cfh) : 1f);
            if (_baseTurnRate > 0f) Vessel.VP._rudderTurnRate = _baseTurnRate * (_oars.Count > 0 ? Mathf.Lerp(1f, cfh, 0.7f) : 1f);
            var sd = Unit._sensorData;
            if (sd != null && _baseVisual > 0f)
            {
                float vf = Mathf.Lerp(1f, Mathf.Sqrt(_sailVisual), _mast) * Mathf.Lerp(1f, Mathf.Sqrt(_sailVisual), _link != null ? _link.Set : _sail);
                sd._visualIdentificationRange = _baseVisual * vf;
                if (_baseSide > 0f) sd._sideAreaM2 = _baseSide + 100f * (_link != null ? _link.Set : _sail);
            }
        }

        // ---------------------------------------------------------------- broken and shipped oars
        static int SideIdx(float side) => side < 0f ? 0 : 1;
        public int OarsOn(float side) { int n = 0; for (int i = 0; i < _oars.Count; i++) if (SideIdx(_side[i]) == SideIdx(side)) n++; return n; }
        public int IntactOn(float side) { int n = 0; for (int i = 0; i < _oars.Count; i++) if (SideIdx(_side[i]) == SideIdx(side) && !_broken[i]) n++; return n; }
        public bool OarsOut(float side) => _shipped[SideIdx(side)] < 0.5f;
        public void ShipOars(float side, bool ship) { _shipOrder[SideIdx(side)] = ship; }

        /// <summary>Breaks the oars of one side whose thole is ahead of localZ (unit local frame, game units); returns how many.</summary>
        public int BreakOars(float side, float localZFrom, float localZTo)
        {
            if (_broken == null) return 0;
            int n = 0; float a = Mathf.Min(localZFrom, localZTo), b = Mathf.Max(localZFrom, localZTo);
            for (int i = 0; i < _oars.Count; i++)
            {
                if (_broken[i] || SideIdx(_side[i]) != SideIdx(side) || _oars[i] == null) continue;
                Vector3 lp = Root.InverseTransformPoint(_oars[i].position);
                if (lp.z < a || lp.z > b) continue;
                _broken[i] = true; n++;
                var tr = _oars[i];
                tr.localScale = new Vector3(0.28f, 1f, 1f);                                   // a stump at the thole
                tr.localRotation = Quaternion.AngleAxis(UnityEngine.Random.Range(-25f, 25f), Vector3.up) * Quaternion.AngleAxis(UnityEngine.Random.Range(-8f, 12f), _liftAxis[i]) * _rest[i];
            }
            BrokenCount += n;
            if (n > 0) Sound.Break(this, n);
            return n;
        }

        /// <summary>
        /// Oars against another hull: every oar still out whose loom or blade lies inside the other ship's hull (her
        /// length x beam, oars excluded) is broken. Shipped oars are safe. Returns how many broke.
        /// </summary>
        public int SweepAgainst(ObjectBase other, float halfLenU, float halfBeamU)
        {
            if (_broken == null || other == null) return 0;
            var ot = ((Component)other).transform; Quaternion inv = Quaternion.Inverse(ot.rotation); Vector3 op = ot.position;
            Vector3 right = ((Component)Unit).transform.right; int n = 0;
            for (int i = 0; i < _oars.Count; i++)
            {
                if (_broken[i] || _oars[i] == null || !OarsOut(_side[i])) continue;
                Vector3 th = _oars[i].position, outw = right * (_side[i] < 0f ? -1f : 1f);
                for (int k = 1; k <= 3; k++)
                {
                    Vector3 lp = inv * (th + outw * (1.15f * k * Constants.METER_TO_UNITY) - op);
                    if (Mathf.Abs(lp.x) < halfBeamU && Mathf.Abs(lp.z) < halfLenU && lp.y > -3f * Constants.METER_TO_UNITY)
                    {
                        _broken[i] = true; n++;
                        var tr = _oars[i];
                        tr.localScale = new Vector3(0.28f, 1f, 1f);
                        tr.localRotation = Quaternion.AngleAxis(UnityEngine.Random.Range(-25f, 25f), Vector3.up) * Quaternion.AngleAxis(UnityEngine.Random.Range(-8f, 12f), _liftAxis[i]) * _rest[i];
                        break;
                    }
                }
            }
            BrokenCount += n;
            if (n > 0) Sound.Break(this, n);
            return n;
        }

        bool _wrecked; float _breachSide = 1f;
        readonly Rowers _rowers = new Rowers();
        public void Free() => _rowers.Free();
        /// <summary>A disabled galley: about half of the oars broken, the rest trailing at odd angles.</summary>
        public void Wreck()
        {
            if (_wrecked || _broken == null) return; _wrecked = true;
            MirrorDamage();
            for (int i = 0; i < _oars.Count; i++)
            {
                var tr = _oars[i]; if (tr == null) continue;
                // the thole pins and the benches of the breach are gone, and their oars with them
                Vector3 at = ((Component)Unit).transform.InverseTransformPoint(tr.position);
                if (at.x * _breachSide > 0f && Mathf.Abs(at.z * Constants.UNITY_TO_METER - 0.2f) < 2.35f) { _broken[i] = true; tr.gameObject.SetActive(false); continue; }
                if (_broken[i]) continue;
                if (UnityEngine.Random.value < 0.55f) { _broken[i] = true; tr.localScale = new Vector3(UnityEngine.Random.Range(0.2f, 0.5f), 1f, 1f); }
                tr.localRotation = Quaternion.AngleAxis(UnityEngine.Random.Range(-40f, 30f), Vector3.up) * Quaternion.AngleAxis(UnityEngine.Random.Range(-14f, 6f), _liftAxis[i]) * _rest[i];
            }
        }

        /// <summary>
        /// The damaged hull has its breach on the starboard side: when the blow came from port, the damaged model is
        /// mirrored, so the hole is where the ram struck. The side is that of the nearest ship touching her (the rammer),
        /// otherwise the side with more water in it.
        /// </summary>
        void MirrorDamage()
        {
            try
            {
                var me = (Component)Unit; float best = 80f * Constants.METER_TO_UNITY; float side = 0f;
                var om = Singleton<ObjectsManager>.Instance;
                if (om?._listOfAllUnits != null)
                    foreach (var o in om._listOfAllUnits)
                    {
                        if (o == null || o == Unit || !(o is Vessel || o is Submarine)) continue;
                        Vector3 d = ((Component)o).transform.position - me.transform.position; d.y = 0f;
                        if (d.magnitude < best) { best = d.magnitude; side = Mathf.Sign(me.transform.InverseTransformDirection(d).x); }
                    }
                if (side == 0f && Unit.Compartments != null)
                {
                    float port = 0f, stbd = 0f;
                    for (int i = 0; i < Unit.Compartments._compartmentsCount; i++) { port += Unit.Compartments._portCompartments[i]._currentFlooding; stbd += Unit.Compartments._starboardCompartments[i]._currentFlooding; }
                    side = stbd >= port ? 1f : -1f;
                }
                _breachSide = side >= 0f ? 1f : -1f;
                if (side >= 0f) return;
                int n = 0;
                foreach (var go in Unit._obp._damageObjects)
                {
                    if (go == null || !go.name.StartsWith("grc_trireme_hull_d")) continue;
                    var s = go.transform.localScale; go.transform.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z); n++;
                }
                Plugin.L.LogWarning($"Galley {Name}: breach on the port side ({n} damaged meshes mirrored)");
            }
            catch (Exception e) { Plugin.L.LogError("MirrorDamage: " + e.Message); }
        }

        /// <summary>Share of the rowing power left, and the imbalance between the two sides (0..1).</summary>
        public void OarState(out float power, out float imbalance)
        {
            int nl = OarsOn(-1f), nr = OarsOn(1f);
            if (nl + nr == 0) { power = 1f; imbalance = 0f; return; }
            float l = nl > 0 ? IntactOn(-1f) / (float)nl : 1f, r = nr > 0 ? IntactOn(1f) / (float)nr : 1f;
            // a side that has lost a fifth of its oars is out of the stroke altogether: it counts for nothing
            if (l < 0.8f) l = 0f; if (r < 0.8f) r = 0f;
            power = (l + r) * 0.5f;
            imbalance = Mathf.Abs(l - r);
        }

        // ---------------------------------------------------------------- oars
        void AnimateOars(float dt)
        {
            if (_oars.Count == 0) return;
            var u = Unit;
            bool sinking = u.Compartments != null && u.Compartments._isSinking;
            if (sinking) { Wreck(); Sound.Silence(this); _rowers.Tick(u, false, false, 0f, 0.45f); return; }
            Vector3 p = ((Component)u).transform.position; float fwd = 1f;
            if (_hasLast) { Vector3 dv = p - _lastPos; if (dv.sqrMagnitude > 1e-12f && Vector3.Dot(dv, ((Component)u).transform.forward) < 0f) fwd = -1f; }
            _lastPos = p; _hasLast = true;
            float kn = Mathf.Abs(u._velocityInKnots);
            bool rowing = !sinking && !UnderSail && kn >= 0.4f;
            float sk = _sprintKn > 0f ? _sprintKn : 9f;
            float targetRate = rowing ? Mathf.Lerp(Plugin.MinRate.Value, Plugin.SprintRate.Value, Mathf.Clamp01(kn / sk)) : 0f;
            _rate = Mathf.MoveTowards(_rate, targetRate, 20f * dt);
            _amp = Mathf.MoveTowards(_amp, rowing ? 1f : 0f, 0.5f * dt);
            float prevPhase = _phase;
            _phase += fwd * _rate / 60f * dt; _phase -= Mathf.Floor(_phase);
            // sounds in time with the stroke: the catch at the start of the drive, the release at its end
            float ds = Mathf.Clamp(Plugin.DriveShare.Value, 0.2f, 0.8f);
            if (rowing && _amp > 0.3f)
            {
                if (fwd > 0f ? prevPhase > _phase : prevPhase < _phase) Sound.Catch(this, kn, sk);
                else if ((prevPhase < ds && _phase >= ds) || (prevPhase > ds && _phase <= ds)) Sound.Release(this, kn, sk);
            }
            Sound.Update(this, rowing ? kn : kn * 0.6f, sk);
            float yaw, lift; Stroke(_phase, out yaw, out lift);
            yaw *= _amp; lift *= _amp;
            _curYaw = yaw; _rowingNow = rowing;
            if (UnderSail) lift = Mathf.Lerp(8f, lift, _amp);   // oars held clear of the water under sail
            for (int s = 0; s < 2; s++) _shipped[s] = Mathf.MoveTowards(_shipped[s], _shipOrder[s] ? 1f : 0f, dt / 2.5f);
            _rowers.Tick(u, !Damaged(), rowing && _amp > 0.35f && _shipped[0] < 0.4f && _shipped[1] < 0.4f, _phase, ds);
            if (_rowers.Any && !_rowers.Seen) return;                 // too far off for the eye to follow an oar
            for (int i = 0; i < _oars.Count; i++)
            {
                var t = _oars[i]; if (t == null || _broken[i]) continue;
                float k = _shipped[SideIdx(_side[i])];
                float y = Mathf.Lerp(yaw, -78f, k), l = Mathf.Lerp(lift, 6f, k);       // drawn in: blade along the hull, toward the stern
                t.localRotation = Quaternion.AngleAxis(-_side[i] * y, Vector3.up) * Quaternion.AngleAxis(l, _liftAxis[i]) * _rest[i];
            }
        }

        static void Stroke(float ph, out float yaw, out float lift)
        {
            float a = Plugin.SweepFwd.Value, b = Plugin.SweepAft.Value, s = Mathf.Clamp(Plugin.DriveShare.Value, 0.2f, 0.8f);
            float mid = (a - b) * 0.5f, half = (a + b) * 0.5f;
            if (ph < s) { float t = ph / s; yaw = mid + half * Mathf.Cos(Mathf.PI * t); lift = -2f; }
            else { float t = (ph - s) / (1f - s); yaw = mid - half * Mathf.Cos(Mathf.PI * t); lift = Plugin.Lift.Value * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.15f)); }
        }
    }
}
