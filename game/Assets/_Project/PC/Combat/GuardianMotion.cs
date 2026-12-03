using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Procedural animation for the rigged Guardian models (bones from tools/blender/rig_guardians.py), driven by the
    /// fight: every pose is also a tell. It winds up during a skill's tell, strikes when the skill lands, slumps in the
    /// opening, trembles under Fear, flinches when hit, and falls when beaten.
    /// <list type="bullet">
    /// <item>Alma Mater hovers upright above the floor like a ghost: she moves like a person from the waist up (breathing,
    /// looking about, raising the sceptre and casting with her left hand), and her robe trails as she glides.</item>
    /// <item>The Columbia Lion moves like a big cat: a four-beat walk that lengthens as it speeds up, a supple spine, a low
    /// stalking head, a swaying tail, a crouch before it pounces, and a roar.</item>
    /// <item>The Book Keeper moves like a heavy humanoid machine: stiff, slightly late, stomping steps, a head that
    /// turns in steps and holds, and both fists raised before it slams.</item>
    /// </list>
    /// Bones are turned about the Guardian's own axes (pitch about its right, positive tips forward; yaw about up;
    /// roll about forward), so bone orientation in the FBX does not matter. Missing bones are skipped.
    /// </summary>
    public sealed class GuardianMotion
    {
        enum Body { Lich, Lion, Golem, Sage, Other }

        readonly Transform _root, _frame;
        readonly Vector3 _rootPosition;
        readonly Quaternion _rootRotation;
        readonly Dictionary<string, (Transform T, Quaternion RestRotation)> _bones = new Dictionary<string, (Transform, Quaternion)>();
        readonly Body _body;
        /// <summary>How fast bones follow their target pose (1/s): the golem is slow, the lion quick.</summary>
        readonly float _follow;
        /// <summary>Radians of gait cycle per metre travelled.</summary>
        readonly float _stride;

        /// <summary>The skill being told, or the last one told, sweeps a cone (Cleave, Frost Wave).</summary>
        bool _coneSkill;
        /// <summary>The shape of that skill, and whether it is the stronger kind of buff (one that also quickens it: Beast Form).</summary>
        AreaShape _tellShape = AreaShape.Line;
        bool _tellBigBuff;
        float _time, _walkPhase, _speed, _moving, _windup, _slump, _tremble, _strike, _flinch, _death, _dt;
        Vec2? _lastPosition;
        float _lastSimTime;
        /// <summary>The Guardian's velocity over the last simulation step (m/s, floor plane).</summary>
        Vec2 _velocity;
        /// <summary>The Guardian's velocity in its own frame (x right, z forward), m/s.</summary>
        Vector3 _localVelocity;
        /// <summary>The lich's robe joints, top to bottom: each lags the one above it on a loose spring (x roll, y pitch).</summary>
        readonly Vector2[] _drag = new Vector2[3], _dragRate = new Vector2[3];

        /// <param name="model">The model's root, a child of <paramref name="frame"/>.</param>
        /// <param name="frame">The Guardian's transform: +Z is its facing, +Y up.</param>
        public GuardianMotion(Transform model, Transform frame, string guardianId)
        {
            _root = model;
            _frame = frame;
            _rootPosition = model.localPosition;
            _rootRotation = model.localRotation;
            (_body, _follow, _stride) = guardianId switch
            {
                "alma_mater" => (Body.Lich, 12f, 1.2f),
                "columbia_lion" => (Body.Lion, 22f, 1.5f),
                "book_keeper" => (Body.Golem, 7f, 2.4f),
                "origin_sage" => (Body.Sage, 7f, 1.2f),
                _ => (Body.Other, 10f, 2f),
            };
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t != model && !_bones.ContainsKey(t.name)) _bones[t.name] = (t, t.localRotation);
            _size = model.lossyScale.y;
            if (_body == Body.Golem)
            {
                _legs.Add(LegRig.At(this, "UpperLeg_L", "LowerLeg_L", "Foot_L"));
                _legs.Add(LegRig.At(this, "UpperLeg_R", "LowerLeg_R", "Foot_R"));
                _legs.RemoveAll(l => l == null);
            }
        }

        /// <summary>
        /// A two-bone leg solved in the Guardian's side view (z forward, y up, metres), from its rest pose: given where
        /// the ankle should be, it returns the hip, knee and ankle pitches (degrees, GuardianMotion's sign) that put it
        /// there with the knee in front and the sole level.
        /// </summary>
        sealed class LegRig
        {
            public string Upper, Lower, Foot;
            Vector2 _hip, _knee, _ankle; // (z, y)
            float _thigh, _shin;

            public static LegRig At(GuardianMotion m, string upper, string lower, string foot)
            {
                if (!m._bones.ContainsKey(upper) || !m._bones.ContainsKey(lower) || !m._bones.ContainsKey(foot)) return null;
                var leg = new LegRig { Upper = upper, Lower = lower, Foot = foot };
                leg._hip = m.Side(m._bones[upper].T.position);
                leg._knee = m.Side(m._bones[lower].T.position);
                leg._ankle = m.Side(m._bones[foot].T.position);
                leg._thigh = (leg._knee - leg._hip).magnitude;
                leg._shin = (leg._ankle - leg._knee).magnitude;
                return leg;
            }

            /// <summary>Angle of a side-view direction forward from straight down (radians).</summary>
            static float Down(Vector2 v) => Mathf.Atan2(v.x, -v.y);

            /// <param name="forward">How far ahead of its rest place the ankle goes (m).</param>
            /// <param name="up">How far above it (m).</param>
            public (float Hip, float Knee, float Ankle) Solve(float forward, float up)
            {
                var r = _ankle + new Vector2(forward, up) - _hip;
                var reach = Mathf.Clamp(r.magnitude, Mathf.Abs(_thigh - _shin) + 1e-3f, (_thigh + _shin) * 0.999f);
                var a = Mathf.Acos(Mathf.Clamp((_thigh * _thigh + reach * reach - _shin * _shin) / (2f * _thigh * reach), -1f, 1f));
                var b = Mathf.Acos(Mathf.Clamp((_shin * _shin + reach * reach - _thigh * _thigh) / (2f * _shin * reach), -1f, 1f));
                var thigh = Down(r) + a - Down(_knee - _hip);
                var shin = Down(r) - b - Down(_ankle - _knee);
                // A positive pitch swings a hanging bone backward, so each angle forward is a negative pitch.
                return (-thigh * Mathf.Rad2Deg, -(shin - thigh) * Mathf.Rad2Deg, shin * Mathf.Rad2Deg);
            }
        }

        readonly List<LegRig> _legs = new List<LegRig>();
        /// <summary>The model's size in the world relative to its FBX (the golem is drawn larger).</summary>
        readonly float _size;

        /// <summary>A world point in the Guardian's side view: (forward, up) in metres.</summary>
        Vector2 Side(Vector3 world)
        {
            var local = _frame.InverseTransformPoint(world) * _frame.localScale.y;
            return new Vector2(local.z, local.y);
        }

        /// <summary>A skill landed or an auto-attack swung: lunge and slam (weight 0–1).</summary>
        public void Strike(float weight = 1f)
        {
            _strike = Mathf.Max(_strike, weight);
            if (_clips == null) return;
            if (_clipTelling && _clipNow.Clip != null)
            {
                // The skill landed: its clip, wound up to the blow by the tell, runs on from there. (A skill of several
                // blows, such as Embers, runs on from its first.)
                if (!_clipStruck) { _clips.Scrub(_clipNow.Impact); _clips.Resume(); }
                _clipStruck = true;
            }
            else if (weight < 1f && !_clipTelling && _clipSet.Auto != null)
            {
                // Its own blow has no tell: the clip is joined a moment before the blow.
                _clips.Play(_clipSet.Auto, 0.1f);
                _clips.Scrub(Mathf.Max(0f, _clipSet.AutoImpact - 0.25f));
                _clips.Resume(1.3f);
            }
        }

        /// <summary>The player hit it: a short jolt back.</summary>
        public void Flinch()
        {
            _flinch = 1f;
            if (_clips != null && !_clips.Playing && _clipSet.Hit != null && _death <= 0f) _clips.Play(_clipSet.Hit, 0.08f);
        }

        // ---------------- Moved by humanoid clips (a bought pack's) instead of by the code below ----------------

        PlayerClipPlayer _clips;
        GuardianClipSet _clipSet;
        Quaternion _clipTurn = Quaternion.identity;
        GuardianClipSet.SkillClip _clipNow;
        bool _clipTelling, _clipStruck, _clipFell;
        /// <summary>The hips' and each finger bone's rest pose, for what the clips do not move or move too much.</summary>
        Quaternion _hipsRestInFrame;
        readonly List<(Transform T, Quaternion Curled)> _fists = new List<(Transform, Quaternion)>();

        /// <summary>For an animal moved by another animal's clips: its hidden rig, and what carries the pose over.</summary>
        GameObject _sourceRig;
        QuadrupedRetarget _retarget;

        public bool UsingClips => _clips != null;

        /// <summary>
        /// From now on its body is moved by these clips: an idle and a move clip blended by its speed, each skill's clip
        /// wound up by the tell so that its blow lands when the skill does, a clip for its own blow, for a hit taken and
        /// for its fall. The code still lifts a hovering body, trails its robe and closes its fists on its weapons.
        /// Call with the model in its rest pose. Null goes back to the code.
        /// </summary>
        /// <param name="sourceRig">For clips made for another animal: its rig, hidden under the Guardian (it is destroyed with the clips).</param>
        public void UseClips(PlayerClipPlayer player, GuardianClipSet set, GameObject sourceRig = null, QuadrupedRetarget retarget = null)
        {
            _clips?.Dispose();
            _retarget?.Restore();
            if (_sourceRig != null) Object.Destroy(_sourceRig);
            _sourceRig = player != null ? sourceRig : null;
            _retarget = player != null ? retarget : null;
            _clips = player;
            _clipSet = player != null ? set : null;
            _clipNow = default;
            _clipTelling = _clipStruck = _clipFell = false;
            // Humanoid clips face it the other way from its rest pose (PlayerHumanoid.FacesBack): the model is turned to match.
            _clipTurn = player != null && retarget == null && PlayerHumanoid.FacesBack(_root.gameObject) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            _fists.Clear();
            if (player == null) return;
            if (_bones.TryGetValue("Hips", out var hips)) _hipsRestInFrame = Quaternion.Inverse(_frame.rotation) * hips.T.rotation;
            // Fists (the Sage's, on his staff and sword): the fingers curl about the axis that pointed forward at rest.
            if (_body == Body.Sage)
                foreach (var (bone, angle) in new[] { ("Fingers_R", -75f), ("Fingers_L", 75f) })
                    if (_bones.TryGetValue(bone, out var f))
                        _fists.Add((f.T, Quaternion.AngleAxis(angle, f.T.parent.InverseTransformDirection(_frame.forward)) * f.RestRotation));
        }

        void ClipUpdate(CombatSim sim, float windup, float dt, bool ongoing)
        {
            if (sim.Outcome == CombatOutcome.Win)
            {
                if (!_clipFell && _clipSet.Death != null) _clips.Play(_clipSet.Death, 0.2f, 1f, hold: true);
                _clipFell = true;
            }
            else
            {
                _clipFell = false;
                var telling = ongoing && sim.Phase == GuardianPhase.Tell && sim.CurrentSkill != null;
                if (telling && !_clipTelling)
                {
                    _clipNow = _clipSet.For(sim.CurrentSkill.Id, sim.CurrentSkill.Shape.ToString());
                    _clipStruck = false;
                    if (_clipNow.Clip != null) _clips.Play(_clipNow.Clip, 0.15f);
                }
                // The tell winds the clip up to its blow; an interrupted tell (a stun) lets the clip go.
                if (telling && !_clipStruck && _clipNow.Clip != null) _clips.Scrub(_clipNow.Impact * windup);
                if (!telling && _clipTelling && !_clipStruck) _clips.Stop();
                _clipTelling = telling;
            }
            _clips.Tick(dt, _moving, _clipSet.MoveClipSpeed > 0.1f ? Mathf.Max(0.4f, _speed / _clipSet.MoveClipSpeed) : 1f);
        }

        /// <summary>What the code still does to a body the clips move.</summary>
        void ClipPose()
        {
            var robed = _body == Body.Lich || _body == Body.Sage;
            var rise = _body == Body.Lich ? 0.5f + 0.06f * Mathf.Sin(_time * 1.2f) : _body == Body.Sage ? 0.25f + 0.08f * Mathf.Sin(_time * 0.9f) : 0f;
            if (_clipFell) rise = Mathf.Max(0f, rise - _death);
            var metres = 1f / Mathf.Max(0.01f, _frame.localScale.y);
            _root.localPosition = _rootPosition + new Vector3(0f, rise, 0f) * metres;
            _root.localRotation = _rootRotation * _clipTurn;
            if (robed && _bones.TryGetValue("Hips", out var hips) && _bones.TryGetValue("Spine", out var spine))
            {
                // A robe has no legs to lean on: a clip that tips the hips would tip the whole robe like a bell. The
                // hips keep most of their upright rest pose, and the back takes the clip's lean (until it falls).
                var back = spine.T.rotation;
                hips.T.rotation = Quaternion.Slerp(_frame.rotation * _hipsRestInFrame, hips.T.rotation, _clipFell ? Mathf.Lerp(0.3f, 1f, _death) : 0.3f);
                spine.T.rotation = back;
                RobeTrail(0f, 0f, _time);
            }
            foreach (var (t, curled) in _fists) t.localRotation = curled;
            if (_retarget != null)
            {
                // The hidden rig takes this frame's pose now, and ours takes it from the rig.
                _clips.Evaluate(_dt);
                _retarget.Apply();
            }
        }

        /// <summary>
        /// Puts it once in the pose it stands in when nothing happens (a statue on campus): the Sage's arms come down
        /// from his T-pose with the staff upright. The model's root is left where it was.
        /// </summary>
        public void PoseOnce()
        {
            var (position, rotation) = (_root.localPosition, _root.localRotation);
            _dt = 10f;  // bones reach their pose at once
            var p = new Pose { Fury = 1f };
            switch (_body)
            {
                case Body.Lich: Lich(p); break;
                case Body.Lion: Lion(p); break;
                case Body.Golem: Golem(p); break;
                case Body.Sage: Sage(p); break;
            }
            _root.localPosition = position;
            _root.localRotation = rotation;
        }

        public void Reset()
        {
            _time = _walkPhase = _speed = _moving = _windup = _slump = _tremble = _strike = _flinch = _death = 0f;
            _lastPosition = null;
            _clips?.Stop();
            _clipTelling = _clipStruck = _clipFell = false;
            _velocity = Vec2.Zero;
            _localVelocity = Vector3.zero;
            for (var i = 0; i < _drag.Length; i++) _drag[i] = _dragRate[i] = Vector2.zero;
            foreach (var b in _bones.Values) b.T.localRotation = b.RestRotation;
            _retarget?.Restore();
        }

        public void Update(CombatSim sim, float dt)
        {
            if (dt <= 0f) return;
            _dt = dt;
            _time += dt;

            // Speed from the simulation, so a charge or a chase both move the legs.
            _velocity = SimVelocity(sim, sim.GuardianPosition, ref _lastPosition, ref _lastSimTime, _velocity);
            var speed = _velocity.Length;
            _localVelocity = Vector3.Lerp(_localVelocity, _frame.InverseTransformDirection(new Vector3(_velocity.X, 0f, _velocity.Y)),
                1f - Mathf.Exp(-8f * dt));
            _speed = Damp(_speed, speed, 6f, dt);
            var ongoing = sim.Outcome == CombatOutcome.Ongoing;
            _moving = Damp(_moving, ongoing && speed > 0.3f ? 1f : 0f, 6f, dt);
            _walkPhase += dt * Mathf.Min(speed, 14f) * _stride;

            var windup = 0f;
            if (ongoing && sim.Phase == GuardianPhase.Tell && sim.CurrentSkill != null && sim.ActiveTelegraphs.Count > 0)
            {
                var left = float.MaxValue;
                foreach (var t in sim.ActiveTelegraphs) left = Mathf.Min(left, t.HitTime - sim.Time);
                windup = 1f - Mathf.Clamp01(left / sim.TellFor(sim.CurrentSkill));
            }
            _windup = Damp(_windup, windup, 12f, dt);
            // Which kind of skill the tell is for, kept until the next tell: the lion swipes a paw for a cone.
            if (ongoing && sim.Phase == GuardianPhase.Tell && sim.CurrentSkill != null)
            {
                _coneSkill = sim.CurrentSkill.Shape == AreaShape.Cone;
                _tellShape = sim.CurrentSkill.Shape;
                _tellBigBuff = sim.CurrentSkill.BuffSpeedMultiplier > 1f;
            }
            _slump = Damp(_slump, ongoing && sim.Phase == GuardianPhase.Recovery ? 1f : 0f, 6f, dt);
            _tremble = Damp(_tremble, ongoing && sim.Phase == GuardianPhase.Incapacitated ? 1f : ongoing && sim.IsStaggered ? 0.5f : 0f, 8f, dt);
            _strike = Mathf.Max(0f, _strike - dt / 0.6f);
            _flinch = Mathf.Max(0f, _flinch - dt / 0.25f);
            // Staggered by a hit: it stays knocked back, shaking, until it recovers.
            if (ongoing && sim.IsStaggered) _flinch = Mathf.Max(_flinch, 0.75f);
            _death = sim.Outcome == CombatOutcome.Win ? Mathf.Min(1f, _death + dt / 1.6f) : 0f;

            var p = new Pose
            {
                Fury = sim.IsFuryActive ? 1.8f : 1f,
                Strike = Mathf.Sin(_strike * Mathf.PI * 0.5f), // snaps out, eases back
                Shake = _tremble * (Mathf.PerlinNoise(_time * 18f, 0.3f) - 0.5f) * 8f,
                Death = Smooth(_death),
            };
            p.Breath = Mathf.Sin(_time * Mathf.PI * 2f * 0.3f * p.Fury);

            if (_clips != null)
            {
                ClipUpdate(sim, windup, dt, ongoing);
                ClipPose();
                return;
            }
            switch (_body)
            {
                case Body.Lich: Lich(p); break;
                case Body.Lion: Lion(p); break;
                case Body.Golem: Golem(p); break;
                case Body.Sage: Sage(p); break;
                default: Root(p, Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f * _moving, 0f, 0f); break;
            }
        }

        struct Pose
        {
            public float Fury, Strike, Shake, Death, Breath;
        }

        /// <summary>
        /// The ghost scholar: hovers upright and still below the waist, moves like a person above it (breathing,
        /// looking about, raising the sceptre and casting with her left hand); her robe trails as she glides.
        /// </summary>
        void Lich(Pose p)
        {
            float w = _windup, s = p.Strike, sl = _slump, tr = _tremble, d = p.Death, m = _moving, t = _time;
            // Upright: she rises and sinks but does not lean or roll as she flies.
            var hover = 0.5f + 0.06f * Mathf.Sin(t * 1.2f) - 0.15f * sl - 0.5f * d + 0.2f * w;
            Root(p, hover, 6f * s + 6f * sl, 0f);

            var idle = (1f - w) * (1f - s) * (1f - tr);
            var look = (Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f) * 70f * (1f - w);
            var conjure = Mathf.Clamp01(Mathf.PerlinNoise(t * 0.4f, 6.3f) * 2.2f - 0.9f) * idle;
            var drift = Mathf.Sin(t * 1.1f * p.Fury);
            Turn("Hips", 4f * sl);
            // The upper body bends through three joints, so it arches and twists smoothly.
            Spread(new[] { "Spine", "Spine2", "Chest" }, p.Breath * 6f - 30f * w + 45f * s + 20f * sl - 25f * _flinch + 25f * d,
                30f * w - 20f * s + look * 0.35f, p.Shake);
            Turn("Neck", 5f * sl - 6f * w + 6f * s, look * 0.3f);
            Turn("Head", -14f * w + 12f * s + 15f * sl + 20f * d, look * 0.35f + p.Shake * 1.5f, 8f * Mathf.Sin(t * 0.45f));

            // The sceptre arm raises it high in the tell and drives it down when the spell lands.
            Turn("Shoulder_R", -8f * w + 8f * s);
            Turn("UpperArm_R", -60f * w * (1f - s) + 30f * s + 10f * drift * idle + 8f * sl - 30f * tr, 0f, -10f * w);
            Turn("LowerArm_R", -40f * w + 15f * s - 8f * drift * idle - 25f * tr);
            Turn("Hand_R", 10f * drift * idle - 15f * w + 20f * s);
            // The casting hand: conjures while idle, reaches out during the tell, thrusts when it lands, shields under Fear.
            var cast = Mathf.Max(w, conjure * 0.6f);
            Turn("Shoulder_L", -10f * cast - 12f * s);
            Turn("UpperArm_L", -60f * cast * (1f - s) - 80f * s - 55f * tr + 6f * sl, 20f * conjure * Mathf.Sin(t * 1.3f));
            Turn("LowerArm_L", -45f * cast - 25f * s - 60f * tr + 8f * drift * idle);
            Turn("Hand_L", -35f * cast + 12f * Mathf.Sin(t * 10f) * cast);

            RobeTrail(s, w, t);
        }

        /// <summary>
        /// The Origin Sage: seven metres of robe, unhurried. His model rests in a T-pose, so every frame starts by
        /// lowering his arms to his sides with the forearms out in front, the staff upright in his right fist and the
        /// sword low in his left (the weapons were posed in Blender for exactly these angles:
        /// tools/blender/rig_guardians.py). In a tell the staff rises and the sword draws back; when the skill lands
        /// the staff comes down and the sword sweeps across.
        /// </summary>
        void Sage(Pose p)
        {
            float w = _windup, s = p.Strike, sl = _slump, tr = _tremble, d = p.Death, t = _time;
            Root(p, 0.25f + 0.08f * Mathf.Sin(t * 0.9f) - 0.2f * sl - 0.25f * d + 0.3f * w, 5f * s + 6f * sl, 0f);

            var idle = (1f - w) * (1f - s) * (1f - tr);
            var look = (Mathf.PerlinNoise(t * 0.3f, 1.7f) - 0.5f) * 50f * (1f - w);
            var drift = Mathf.Sin(t * 0.8f * p.Fury);
            Turn("Hips", 4f * sl);
            Spread(new[] { "Spine", "Spine2", "Chest" }, p.Breath * 4f - 18f * w + 30f * s + 18f * sl - 15f * _flinch + 20f * d,
                18f * w - 14f * s + look * 0.35f, p.Shake);
            Turn("Neck", 5f * sl - 5f * w + 5f * s, look * 0.3f);
            Turn("Head", -10f * w + 10f * s + 14f * sl + 18f * d, look * 0.35f + p.Shake * 1.5f, 5f * Mathf.Sin(t * 0.4f));

            // The staff arm (his right). Roll -62 lowers it from the T-pose; the tell lifts it high, the blow drives it down.
            Turn("UpperArm_R", -25f * w * (1f - s) + 30f * s - 12f * tr, 0f, -62f + 80f * w * (1f - s) + 4f * drift * idle - 8f * sl);
            Turn("LowerArm_R", -75f + 30f * w * (1f - s) - 15f * s + 5f * drift * idle + 20f * sl);
            Turn("Hand_R", 0f, 0f, -80f);
            Turn("Fingers_R", 0f, 0f, -75f);
            // The sword arm (his left). Roll +62 lowers it; it draws back and out in the tell and cuts across on the blow.
            Turn("UpperArm_L", -20f * s - 12f * tr, -40f * w * (1f - s) + 75f * s, 62f - 30f * w - 4f * drift * idle + 8f * sl);
            Turn("LowerArm_L", -75f + 15f * w - 25f * s - 5f * drift * idle + 20f * sl, 30f * s);
            Turn("Hand_L", 0f, 0f, 80f);
            Turn("Fingers_L", 0f, 0f, 75f);

            RobeTrail(s, w, t);
        }

        /// <summary>
        /// A robe that hangs to the floor (bones Robe1..3), on a body that glides rather than walks: it swings like
        /// cloth through three joints. It trails against the motion, each joint a little later than the one above,
        /// and swings past and settles when the body stops or turns.
        /// </summary>
        void RobeTrail(float s, float w, float t)
        {
            var lag = Mathf.Min(_dt, 0.05f);
            var pull = new Vector2(-_localVelocity.x * 3f, _localVelocity.z * 3.5f);
            pull = Vector2.ClampMagnitude(pull, 10f); // per joint: about 30° at the hem at full speed
            for (var i = 0; i < _drag.Length; i++)
            {
                var target = i == 0 ? pull : _drag[i - 1];
                _dragRate[i] += (40f * (target - _drag[i]) - 5f * _dragRate[i]) * lag;
                _drag[i] += _dragRate[i] * lag;
                Turn($"Robe{i + 1}", _drag[i].y + 6f * s - 3f * w + 2f * Mathf.Sin(t * 1.3f - i * 0.6f), 0f,
                    _drag[i].x + 2f * Mathf.Sin(t * 1.0f - i * 0.6f), 20f);
            }
        }

        /// <summary>
        /// The big cat: a four-beat walk (hind, fore, hind, fore; it lengthens its stride as it speeds up), shoulder
        /// blades that roll with the front legs, a low stalking head, a tail that sways and lashes, a crouch before the
        /// pounce, a roar.
        /// </summary>
        void Lion(Pose p)
        {
            float w = _windup, s = p.Strike, sl = _slump, tr = _tremble, d = p.Death, m = _moving, t = _time;
            var a = _walkPhase;
            var run = Mathf.Clamp01((_speed - 4f) / 3f);
            var bob = Mathf.Abs(Mathf.Sin(a * 2f)) * (0.1f + 0.08f * run) * m;
            // Standing, it shifts its weight from paw to paw and breathes hard.
            var shift = Mathf.Sin(t * 0.9f) * (1f - m) * (1f - w);

            // A cone skill [DECIDED 2026-12-01 by the student]: it rears up on its hind legs with both front paws
            // raised (the tell), then swings its right paw from high on its right down across to its lower left as the
            // skill lands, and drops back to all fours. "rear" is how far up it is; "across" how far the paw has swung.
            // The pounce's crouch and lunge (w, s below) are left out of it. (Posed first in Blender with these angles.)
            var cone = _coneSkill ? 1f : 0f;
            var across = _strike > 0f ? Smooth(Mathf.Clamp01((1f - _strike) / 0.35f)) : 0f;
            // The other shapes have a move each as well, so no two of its skills look alike (2026-12-01); only a rush
            // (a line it runs down) keeps the crouch and pounce. Each is told by the same tell (w) and blow (s):
            //   a circle around it (Maul): it rears with both paws high and brings both down together;
            //   a ring (Resonance): it plants itself and bellows, swinging its head from side to side;
            //   areas laid on the player (Shrapnel): it shakes itself from mane to tail, harder and harder;
            //   a buff (Fury, Tempered, Beast Form): it throws its head back and roars; Beast Form rears higher.
            float w0 = w, s0 = s, tell = Mathf.Max(w, s);
            var circle = _tellShape == AreaShape.Circle ? 1f : 0f;
            var bellow = _tellShape == AreaShape.Ring ? tell : 0f;
            var shake = _tellShape == AreaShape.CirclesOnPlayer ? tell : 0f;
            var buff = _tellShape == AreaShape.None ? tell : 0f;
            var swipe = tell * cone;                       // the right paw's cock and cut (a cone)
            var slam = circle * s0;                        // both paws driven down (a circle)
            var rear = swipe + circle * w0 * (1f - s0) + buff * (_tellBigBuff ? 0.5f : 0.25f) + bellow * 0.12f;
            var shudder = Mathf.Sin(t * 38f) * shake;
            var special = _tellShape == AreaShape.Line ? 0f : 1f;
            w *= 1f - special;
            s *= 1f - special;
            p.Strike *= 1f - 0.7f * special;  // it steps into these rather than leaping

            Root(p, bob - 0.6f * w + 0.4f * s - 0.25f * sl - 0.2f * tr + 0.04f * p.Breath - 0.35f * slam,
                8f * w + 12f * s + 5f * sl, 3f * shift + 4f * shudder);

            // Every leg keeps its own beat (hind L, fore L, hind R, fore R), so the two front legs always alternate.
            var reach = Mathf.Lerp(32f, 48f, run) * m;
            void Leg(string blade, string upper, string lower, string paw, string toe, float offset, bool fore, float side)
            {
                var phase = a + offset * Mathf.PI * 2f;
                var lift = Mathf.Max(0f, Mathf.Cos(phase)) * m;
                var swing = -reach * Mathf.Sin(phase);
                var stand = 6f * shift * side;
                if (fore)
                {
                    // Reared: both paws come up in front of the chest; the right one is cocked high and out to its
                    // right, then cuts down and across to the left.
                    var right = side < 0f;
                    var raise = -25f * rear + 45f * slam + (right ? -40f * swipe * (1f - across) + 60f * swipe * across : 0f);
                    var aside = right ? 35f * swipe * (1f - across) - 50f * swipe * across : -10f * swipe;
                    Turn(blade, 0.35f * swing + 8f * w - 20f * s - 10f * rear);
                    Turn(upper, 0.65f * swing + 15f * w - 60f * s + 12f * sl + 25f * d + 12f * tr + stand + raise, aside);
                    Turn(lower, 65f * lift - 20f * w - 25f * s + 30f * d
                                + (right ? 20f * swipe * (1f - across) - 10f * swipe * across + 35f * (rear - swipe) : 35f * rear) - 20f * slam);
                    Turn(paw, 40f * lift + 15f * w - 30f * s + 30f * rear - 20f * slam);
                    Turn(toe, 30f * lift - 30f * s + 10f * w - 30f * swipe * across - 25f * slam); // the claws spread as it pounces, swipes or slams
                }
                else
                {
                    // Reared, the hips tip back (below); the hind legs turn the other way and stay planted.
                    Turn(upper, swing - 30f * w + 40f * s - 22f * sl - 30f * d - 12f * tr - stand + 22f * rear);
                    Turn(lower, -45f * lift - 30f * w + 30f * s - 25f * sl - 30f * d);
                    Turn(paw, 45f * lift + 40f * w - 20f * s + 20f * sl + 30f * d);
                    Turn(toe, 25f * lift - 20f * w + 15f * s);
                }
            }
            Leg(null, "RearUpper_L", "RearLower_L", "RearFoot_L", "RearToe_L", 0f, false, 1f);
            Leg("Scapula_L", "FrontUpper_L", "FrontLower_L", "FrontPaw_L", "FrontToe_L", 0.25f, true, 1f);
            Leg(null, "RearUpper_R", "RearLower_R", "RearFoot_R", "RearToe_R", 0.5f, false, -1f);
            Leg("Scapula_R", "FrontUpper_R", "FrontLower_R", "FrontPaw_R", "FrontToe_R", 0.75f, true, -1f);

            // A supple spine: it bends side to side through three joints with the walk.
            var sway = Mathf.Sin(a) * m;
            // Reared, the back rises joint by joint to stand it nearly upright, and turns with the swing.
            Turn("Hips", -22f * rear, 9f * sway, 5f * sway + 3f * shift);
            Spread(new[] { "Spine", "Spine2", "Chest" }, p.Breath * 4.5f - 8f * w + 4f * s + 8f * run * Mathf.Sin(a * 2f) * m - 36f * rear + 12f * slam,
                -18f * sway + (15f * (1f - across) - 25f * across) * swipe, p.Shake - 3f * shift + 9f * shudder);

            // The head: low and level while it stalks, scanning when it stands; it roars in the tell and bites.
            var look = (Mathf.PerlinNoise(t * 0.45f, 4.2f) - 0.5f) * 80f * (1f - m) * (1f - w);
            var roar = Mathf.Max(Mathf.Max(Mathf.Max(s, Mathf.Clamp01((w - 0.4f) * 2f)), 0.8f * rear), Mathf.Max(buff, bellow));
            var snarl = Mathf.Clamp01(Mathf.PerlinNoise(t * 0.5f, 8.8f) * 2.5f - 1.3f) * (1f - m) * (1f - w);
            Spread(new[] { "Neck", "Neck2" }, 18f * m + 20f * w - 28f * s + 25f * sl + 20f * tr + 25f * d - 10f * snarl + 40f * rear,
                look * 0.6f + 6f * sway);
            Turn("Head", -12f * m - 18f * w - 20f * roar + 10f * sl + p.Breath * 3f - 8f * snarl - 22f * buff,
                look * 0.4f + p.Shake * 1.5f + 30f * Mathf.Sin(t * 5f) * bellow, 8f * Mathf.Sin(t * 0.6f) * (1f - m) + 14f * Mathf.Sin(t * 38f + 1f) * shake);
            Turn("Jaw", 4f + 3f * Mathf.Sin(t * 0.9f) + 40f * roar + 22f * snarl + 12f * d + 4f * Mathf.Sin(t * 30f) * roar);

            // The tail: a slow S-curve through six joints, flicking now and then, lashing in the tell, tucked under Fear.
            var lash = 1f + 2.5f * w * p.Fury + 1.2f * m;
            var flick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.7f)), 8f);
            for (var i = 1; i <= 6; i++)
            {
                var yaw = (5f + 3.5f * i) * lash * Mathf.Sin(t * (1.8f + 6f * w) - i * 0.55f);
                var pitch = i == 1 ? 20f * w - 40f * tr - 20f * d + 10f * s
                    : 5f * Mathf.Sin(t * 1.3f - i * 0.7f) - 7f * tr - 18f * flick * (i - 1) / 5f;
                Turn($"Tail{i}", pitch, yaw);
            }
        }

        /// <summary>
        /// The stone machine: stiff, a little late (bones follow slowly), stomping steps with a weight shift, a head
        /// that turns in steps and holds, fists that clench as both arms rise overhead before the slam.
        /// </summary>
        void Golem(Pose p)
        {
            float w = _windup, s = p.Strike, sl = _slump, tr = _tremble, d = p.Death, m = _moving, t = _time;
            var a = _walkPhase;
            var step = Mathf.Cos(a) * m; // +1 when the left foot is out in front
            var stomp = Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 8f) * m; // a jolt as each foot lands
            // Standing, it sways its weight from leg to leg like a machine idling.
            var idle = Mathf.Sin(t * 0.8f) * (1f - m) * (1f - w);
            // Walking, the hips ride low so both feet reach the floor, and drop as each foot lands.
            var walkRise = (-0.18f - 0.08f * stomp + 0.04f * Mathf.Abs(Mathf.Sin(a))) * m * _size;
            Root(p, walkRise - 0.25f * w - 0.4f * s - 0.15f * sl - 1.0f * d,
                -14f * w + 25f * s + 10f * sl + 30f * d, 2f * idle); // upright as it walks: a lean would sink the front foot

            // Legs: each foot stays planted on the floor and slides back under the body while the other lifts its knee
            // and steps through (solved as a two-bone leg so the feet do not skate); a wide braced stance in the tell;
            // kneel when it falls.
            // The planted foot slides back exactly as far as the body travels while it is down, so it does not skate
            // (up to what the legs can reach).
            const float stance = 0.6f;
            var stride = Mathf.Min(stance * Mathf.PI * 2f / _stride, 1.2f * _size);
            var lift = 0.6f * _size;
            for (var i = 0; i < _legs.Count; i++)
            {
                var leg = _legs[i];
                var side = i == 0 ? 1f : -1f;
                var u = Mathf.Repeat((a + i * Mathf.PI) / (Mathf.PI * 2f), 1f);
                float forward, up, toe;
                if (u < stance)
                {
                    forward = stride * (0.5f - u / stance);
                    up = 0f;
                    toe = 0f;
                }
                else
                {
                    var v = (u - stance) / (1f - stance);
                    forward = stride * (Smooth(v) - 0.5f);
                    up = lift * Mathf.Sin(v * Mathf.PI);
                    toe = 15f * Mathf.Sin(v * Mathf.PI);
                }
                var (hip, knee, ankle) = leg.Solve(forward * m, up * m - walkRise);
                Turn(leg.Upper, hip - 20f * w + 10f * s - 70f * d, 0f, side * (8f * w + 3f * idle), 18f);
                Turn(leg.Lower, knee + 30f * w + 15f * s + 100f * d, 0f, 0f, 18f);
                Turn(leg.Foot, ankle - 10f * w - 30f * d, 0f, 0f, 18f);
                Turn(i == 0 ? "Toe_L" : "Toe_R", toe * m + 15f * d, 0f, 0f, 18f);
            }

            Turn("Hips", 0f, 10f * step, 3f * idle);
            // The body heaves over the planted foot (left while the left foot is down), so the alternation reads from
            // the front as well as the side.
            var weight = Mathf.Sin(a - 0.1f * Mathf.PI) * m;
            Turn("Spine", p.Breath * 2f - 10f * w + 20f * s + 8f * sl, -10f * step + 15f * w - 10f * s, 7f * weight);
            Turn("Chest", -18f * w + 35f * s + 15f * sl - 15f * _flinch + 25f * d, -6f * step, p.Shake - 3f * idle + 4f * weight);

            // The head scans in steps and holds, like a machine (neck first, then head); it looks up at its fists in the tell.
            var scan = Mathf.Round((Mathf.PerlinNoise(t * 0.3f, 9.1f) - 0.5f) * 4f) * 20f * (1f - w);
            Turn("Neck", -8f * w + 6f * s + 8f * sl, scan * 0.6f);
            Turn("Head", -14f * w + 10f * s + 10f * sl + 15f * d, scan * 0.4f + p.Shake * 1.5f);

            // Arms: a heavy swing against the legs with a set elbow; overhead in the tell with fists clenched; the slam;
            // a guard under Fear.
            void Arm(string shoulder, string upper, string lower, string hand, string fingers, float swing, float side)
            {
                Turn(shoulder, 5f * swing - 15f * w + 10f * s - 15f * tr);
                Turn(upper, swing * 24f - 135f * w * (1f - s) + 35f * s - 65f * tr + 6f * sl + 10f * d - 4f * idle * side,
                    0f, side * 6f * Mathf.Abs(swing));
                Turn(lower, -20f - 40f * w - 15f * s - 90f * tr + 10f * sl - 10f * Mathf.Abs(swing));
                Turn(hand, -15f * w + 20f * s);
                Turn(fingers, 20f + 40f * Mathf.Max(w, s) + 30f * tr);
            }
            Arm("Shoulder_L", "UpperArm_L", "LowerArm_L", "Hand_L", "Fingers_L", step, 1f);
            Arm("Shoulder_R", "UpperArm_R", "LowerArm_R", "Hand_R", "Fingers_R", -step, -1f);
        }

        /// <summary>The whole body: rises (metres), leans (degrees, forward positive), rolls, lunges on a strike.</summary>
        void Root(Pose p, float rise, float lean, float roll)
        {
            var reach = _body == Body.Lion ? 1.4f : 0.8f;
            var metres = 1f / Mathf.Max(0.01f, _frame.localScale.y); // the model sits under the scaled capsule
            _root.localPosition = _rootPosition + new Vector3(0f, rise, reach * p.Strike - 0.2f * _flinch) * metres;
            var bodyLean = (_body == Body.Lion ? 0.3f : 0.7f) * lean + 28f * p.Death * (_body == Body.Golem ? 0.3f : 1f) - 5f * _flinch;
            _root.localRotation = Quaternion.AngleAxis(bodyLean, Vector3.right)
                                  * Quaternion.AngleAxis(roll + p.Shake + 10f * p.Death, Vector3.forward) * _rootRotation;
        }

        /// <summary>Splits a bend evenly over a chain of bones, so it curves instead of kinking at one joint.</summary>
        void Spread(string[] bones, float pitch, float yaw = 0f, float roll = 0f)
        {
            var n = bones.Length;
            foreach (var b in bones) Turn(b, pitch / n, yaw / n, roll / n);
        }

        /// <summary>Eases a bone toward a pose: pitch about the Guardian's right (positive tips forward), yaw about up, roll about forward.</summary>
        void Turn(string bone, float pitch, float yaw = 0f, float roll = 0f, float follow = 0f)
        {
            if (bone == null || !_bones.TryGetValue(bone, out var b)) return;
            var parent = b.T.parent;
            var right = parent.InverseTransformDirection(_frame.right);
            var up = parent.InverseTransformDirection(_frame.up);
            var forward = parent.InverseTransformDirection(_frame.forward);
            var target = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(roll, forward) * b.RestRotation;
            b.T.localRotation = Quaternion.Slerp(b.T.localRotation, target, 1f - Mathf.Exp(-(follow > 0f ? follow : _follow) * _dt));
        }

        /// <summary>
        /// Velocity measured over simulation time, not frame time: the sim steps at 60 Hz, so at a higher frame rate
        /// most frames see no movement, and a per-frame speed would read as standing still. Holds the last step's value
        /// between steps; zero once the fight is over.
        /// </summary>
        internal static Vec2 SimVelocity(CombatSim sim, Vec2 position, ref Vec2? lastPosition, ref float lastTime, Vec2 current)
        {
            if (sim.Outcome != CombatOutcome.Ongoing || lastPosition == null || sim.Time < lastTime)
            {
                lastPosition = position;
                lastTime = sim.Time;
                return Vec2.Zero;
            }
            var elapsed = sim.Time - lastTime;
            if (elapsed <= 1e-5f) return current;
            var velocity = (position - lastPosition.Value) * (1f / elapsed);
            lastPosition = position;
            lastTime = sim.Time;
            return velocity;
        }

        static float Damp(float current, float target, float rate, float dt) =>
            Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
