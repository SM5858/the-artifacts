using System;
using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// The hunting ground [DECIDED 2026-12-18 by the student: ordinary monsters roam a field east of the campus and she
    /// fights them where she walks, several at once, not one at a time in an arena as a Guardian is fought]. College
    /// Walk's east end leads onto the avenue east of the campus and the blocks beyond it, where the faded
    /// (<see cref="FieldRules.Monsters"/>) keep in packs. The rules are <see cref="FieldSim"/>'s; this draws them: the
    /// monsters, where a blow of theirs will land, her spells, the numbers, and her health, mana and skill buttons.
    /// </summary>
    public sealed partial class CampusHub
    {
        /// <summary>Map x of the campus's east edge, and how far east she can walk (the ground picture ends at 720).</summary>
        const float CampusEast = 651f, HuntEast = 716f;
        /// <summary>Where she wakes after falling on the field: College Walk's east end, inside the campus.</summary>
        static readonly Vector2 WakeSpot = new Vector2(638f, 630f);

        sealed class MobView
        {
            /// <summary>The Guardian whose model it borrows, and how tall it stands (metres).</summary>
            public float Height;
            public GameObject Model;
            /// <summary>A plain capsule stands in for a model that is missing: its origin is its middle.</summary>
            public bool Capsule;
            public Vector3 Scale;
            public float Flinch, ShownHpUntil;
        }

        /// <summary>The packs, in map units: (monster, the Guardian whose look it borrows, height, x, y).</summary>
        static readonly (string monster, string look, float height, float x, float y)[] FieldSpots =
        {
            ("faded_hound", "columbia_lion", 1.4f, 686f, 556f), ("faded_hound", "columbia_lion", 1.4f, 696f, 564f), ("faded_hound", "columbia_lion", 1.4f, 690f, 548f),
            ("faded_hound", "columbia_lion", 1.4f, 672f, 696f), ("faded_hound", "columbia_lion", 1.4f, 682f, 706f), ("faded_sentinel", "book_keeper", 2.3f, 676f, 712f),
            ("faded_hound", "columbia_lion", 1.4f, 698f, 756f), ("faded_hound", "columbia_lion", 1.4f, 704f, 766f), ("faded_hound", "columbia_lion", 1.4f, 692f, 770f),
            ("faded_sentinel", "book_keeper", 2.3f, 680f, 470f), ("faded_hound", "columbia_lion", 1.4f, 688f, 478f), ("faded_hound", "columbia_lion", 1.4f, 674f, 462f),
            ("faded_sentinel", "book_keeper", 2.3f, 694f, 380f), ("faded_sentinel", "book_keeper", 2.3f, 684f, 372f), ("faded_hound", "columbia_lion", 1.4f, 700f, 390f),
            ("faded_hound", "columbia_lion", 1.4f, 690f, 366f),
            ("faded_hound", "columbia_lion", 1.4f, 674f, 312f), ("faded_hound", "columbia_lion", 1.4f, 684f, 304f), ("faded_hound", "columbia_lion", 1.4f, 692f, 316f),
        };

        FieldSim _field;
        readonly List<MobView> _mobViews = new List<MobView>();
        Camera _fieldCamera;
        string _fieldNote;
        float _fieldNoteUntil;

        /// <summary>The ten skill buttons' skills (Progress.SkillKeys), set by whoever holds the profile.</summary>
        public string[] FieldSkillKeys;
        /// <summary>A monster fell: the experience it gives. Whoever holds the profile adds it.</summary>
        public Action<FieldMonsterDef> MonsterDown;

        /// <summary>She is east of the campus, on the hunting ground.</summary>
        public bool InField => ToMap(_player.position).x > CampusEast;
        /// <summary>She is on the field or monsters are still after her: the field's keys and bars are hers.</summary>
        public bool Hunting => _field != null && (InField || _field.InFight || _field.PlayerDown);

        /// <summary>Her build as it is now (items, level, passive skill); <paramref name="refill"/> after a level gained.</summary>
        public void FieldBuild(PlayerBuild build, bool refill = false)
        {
            if (_field != null && build != null) _field.SetBuild(build, refill);
        }

        static Vec2 ToSim(Vector2 map) => new Vec2(map.x * MetresPerUnit, map.y * MetresPerUnit);
        static Vector2 FromSim(Vec2 sim) => new Vector2(sim.X / MetresPerUnit, sim.Y / MetresPerUnit);
        /// <summary>A point of the field in the world, on the ground.</summary>
        Vector3 FieldWorld(Vec2 sim, float up = 0f)
        {
            var map = FromSim(sim);
            return _root.TransformPoint(Local(map.x, map.y) + Vector3.up * (HeightAt(map.x, map.y) + up));
        }

        void BuildField(Func<string, GameObject> statue, Material fallback)
        {
            _field = new FieldSim(PrototypeContent.BuildAt(1), FieldSpots.Select(s => (s.monster, ToSim(new Vector2(s.x, s.y)))), 20261218,
                ToSim(new Vector2(CampusEast + 4f, 280f)), ToSim(new Vector2(HuntEast - 2f, 810f)));
            for (var i = 0; i < FieldSpots.Length; i++)
            {
                var (monster, look, height, _, _) = FieldSpots[i];
                var view = new MobView { Height = height };
                GameObject model = null;
                try { model = statue?.Invoke(look); }
                catch (Exception e) { Debug.LogException(e); }
                if (model != null)
                {
                    model.transform.SetParent(_root, false);
                    FitHeight(model, height);
                }
                else
                {
                    view.Capsule = true;
                    model = Primitive(PrimitiveType.Capsule, "Faded", Vector3.zero, new Vector3(height * 0.5f, height * 0.5f, height * 0.5f), fallback).gameObject;
                }
                model.name = $"Field monster {i} ({monster})";
                view.Model = model;
                view.Scale = model.transform.localScale;
                _landmarkProps.Add(model);  // hidden during a Guardian's fight with everything else that stands on the campus
                _mobViews.Add(view);
            }
            SyncMobs(0f);
        }

        // ---------------- Each frame ----------------

        static readonly Func<Keyboard, UnityEngine.InputSystem.Controls.KeyControl>[] FieldButtons =
        {
            k => k.qKey, k => k.wKey, k => k.eKey, k => k.rKey, k => k.tKey, k => k.fKey,
            k => k.digit1Key, k => k.digit2Key, k => k.digit3Key, k => k.digit4Key,
        };

        /// <summary>Where the mouse points on the field's ground, for an aimed spell; null when it points at none.</summary>
        Vec2? FieldAim()
        {
            var mouse = Mouse.current;
            if (_fieldCamera == null || mouse == null) return null;
            var ray = _fieldCamera.ScreenPointToRay(mouse.position.ReadValue());
            var ground = new Plane(Vector3.up, new Vector3(0f, _root.position.y, 0f));
            if (!ground.Raycast(ray, out var far) || far > 200f) return null;
            return ToSim(ToMap(ray.GetPoint(far)));
        }

        /// <summary>The walk she would make this frame, as the field rules have it: none while down, a dash's while one runs.</summary>
        Vector3 FieldVelocity(Vector3 walking)
        {
            if (_field == null) return walking;
            if (_field.PlayerDown) return Vector3.zero;
            if (_field.IsDashing) return new Vector3(_field.DashVelocity.X, 0f, -_field.DashVelocity.Y);
            return walking * _field.SpeedMultiplier;
        }

        /// <summary>Each frame on the campus, after she has moved: her keys, the rules' step, and what they did, shown.</summary>
        void FieldUpdate(Keyboard kb, float dt, Vector3 walking)
        {
            if (_field == null) return;
            var ability = Ability.None;
            string item = null;
            var toggle = false;
            if (kb != null && Hunting && !_field.PlayerDown)
            {
                for (var i = 0; i < FieldButtons.Length && ability == Ability.None; i++)
                {
                    if (!FieldButtons[i](kb).wasPressedThisFrame) continue;
                    var id = FieldSkillKeys != null && i < FieldSkillKeys.Length ? FieldSkillKeys[i] : null;
                    if (id == null) continue;
                    if (Enum.TryParse<Ability>(id, out var a)) ability = a;
                    else
                    {
                        item = id;
                        break;
                    }
                }
                toggle = kb.aKey.wasPressedThisFrame;
            }
            _field.ClearEvents();
            _field.Step(Mathf.Min(dt, 0.05f), ToSim(ToMap(_player.position)),
                new FieldInput(ability, FieldAim(), toggle, new Vec2(walking.x, -walking.z), item));
            if (_motion != null) _motion.Empowered = _field.IsEmpowered;

            if (_field.ReadyToWake)
            {
                EnterAt(WakeSpot);
                _field.Wake(ToSim(WakeSpot));
                Notify("You fell on the field and woke on College Walk. Nothing is lost.");
            }
            if (_motion != null) _motion.Armed = Hunting;
            // Standing, she faces what she is fighting.
            if (walking.sqrMagnitude < 0.25f && _field.InFight && !_field.PlayerDown)
            {
                var f = _field.PlayerFacing;
                _player.rotation = Quaternion.Slerp(_player.rotation, Quaternion.LookRotation(new Vector3(f.X, 0f, -f.Y)), 1f - Mathf.Exp(-16f * dt));
            }
            foreach (var e in _field.Events) Show(e);
            SyncMobs(dt);
            TickFx(dt);
        }

        void FieldNote(string text)
        {
            _fieldNote = text;
            _fieldNoteUntil = Time.time + 1.4f;
        }

        void SyncMobs(float dt)
        {
            for (var i = 0; i < _mobViews.Count; i++)
            {
                var mob = _field.Mobs[i];
                var view = _mobViews[i];
                if (view.Model.activeSelf != mob.Alive) view.Model.SetActive(mob.Alive);
                if (!mob.Alive) continue;
                view.Flinch = Mathf.Max(0f, view.Flinch - dt / 0.18f);
                // Winding up it rears back, then throws itself at where the blow lands.
                var lean = 0f;
                if (mob.State == FieldMobState.Windup)
                {
                    var t = 1f - Mathf.Clamp01(mob.StateLeft / mob.Def.Windup);
                    lean = t < 0.75f ? -0.5f * (t / 0.75f) : Mathf.Lerp(-0.5f, 1.1f, (t - 0.75f) / 0.25f);
                }
                var at = mob.Position + mob.Facing * lean;
                var bob = mob.State == FieldMobState.Chase || mob.State == FieldMobState.Wander ? Mathf.Abs(Mathf.Sin(Time.time * (mob.State == FieldMobState.Chase ? 9f : 4f) + i)) * 0.08f : 0f;
                view.Model.transform.position = FieldWorld(at, (view.Capsule ? view.Height * 0.5f : 0f) + bob);
                // Models face -Z (south) at yaw 0; the map's y grows southward.
                if (mob.Facing.LengthSquared > 1e-6f)
                {
                    var want = Quaternion.LookRotation(-new Vector3(mob.Facing.X, 0f, -mob.Facing.Y));
                    view.Model.transform.rotation = dt <= 0f ? want : Quaternion.Slerp(view.Model.transform.rotation, want, 1f - Mathf.Exp(-12f * dt));
                }
                view.Model.transform.localScale = view.Scale * (1f + 0.18f * view.Flinch);
            }
        }

        // ---------------- What the rules did, shown ----------------

        sealed class Fx
        {
            public Transform T;
            public Material M;
            public Color Color;
            public float Born, Life, AlphaFrom, AlphaTo;
            public Vector3 From, To, ScaleFrom, ScaleTo;
        }

        sealed class Number
        {
            public Vector3 At;
            public string Text;
            public Color Color;
            public int Size;
            public float Born;
        }

        readonly List<Fx> _fx = new List<Fx>();
        readonly List<Number> _numbers = new List<Number>();
        Shader _glowShader;

        Material Glow(Color color)
        {
            _glowShader ??= Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(_glowShader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            return m;
        }

        /// <summary>A solid, bright material: a bolt or a ball that must be seen against the ground in daylight.</summary>
        Material Solid(Color color)
        {
            _glowShader ??= Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(_glowShader);
            m.SetColor("_BaseColor", color);
            return m;
        }

        Fx Spawn_(PrimitiveType type, Color color, float life, Vector3 from, Vector3 to, Vector3 scaleFrom, Vector3 scaleTo, float alphaFrom = 0.8f, float alphaTo = 0f, bool solid = false)
        {
            var m = solid ? Solid(color) : Glow(color);
            var t = Primitive(type, "Field effect", Vector3.zero, scaleFrom, m);
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.position = from;
            var fx = new Fx { T = t, M = m, Color = color, Born = Time.time, Life = Mathf.Max(0.05f, life), From = from, To = to, ScaleFrom = scaleFrom, ScaleTo = scaleTo, AlphaFrom = alphaFrom, AlphaTo = alphaTo };
            _fx.Add(fx);
            return fx;
        }

        /// <summary>A flat disc on the ground, <paramref name="radius"/> wide at its widest.</summary>
        void Disc(Color color, Vec2 at, float radius, float life, float startShare = 1f, float alphaFrom = 0.45f, float alphaTo = 0.45f)
        {
            var p = FieldWorld(at, 0.06f);
            Spawn_(PrimitiveType.Cylinder, color, life, p, p, new Vector3(radius * 2f * startShare, 0.02f, radius * 2f * startShare), new Vector3(radius * 2f, 0.02f, radius * 2f), alphaFrom, alphaTo);
        }

        void Burst(Color color, Vec2 at, float radius, float life, float up = 1f)
        {
            var p = FieldWorld(at, up);
            Spawn_(PrimitiveType.Sphere, color, life, p, p, Vector3.one * 0.4f, Vector3.one * radius * 2f, 0.95f, 0f);
        }

        void TickFx(float dt)
        {
            for (var i = _fx.Count - 1; i >= 0; i--)
            {
                var fx = _fx[i];
                var t = (Time.time - fx.Born) / fx.Life;
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(fx.T.gameObject);
                    UnityEngine.Object.Destroy(fx.M);
                    _fx.RemoveAt(i);
                    continue;
                }
                fx.T.position = Vector3.Lerp(fx.From, fx.To, t);
                fx.T.localScale = Vector3.Lerp(fx.ScaleFrom, fx.ScaleTo, t);
                var c = fx.Color;
                c.a = Mathf.Lerp(fx.AlphaFrom, fx.AlphaTo, t * t);
                fx.M.SetColor("_BaseColor", c);
            }
            _numbers.RemoveAll(n => Time.time - n.Born > 1.1f);
        }

        static readonly Color FireColor = new Color(1f, 0.5f, 0.15f), FrostColor = new Color(0.5f, 0.8f, 1f), BoltColor = new Color(1f, 0.95f, 0.6f),
            DangerColor = new Color(0.95f, 0.15f, 0.1f), HolyColor = new Color(1f, 0.9f, 0.55f);

        void Say(Vec2 at, float up, string text, Color color, int size) =>
            _numbers.Add(new Number { At = FieldWorld(at, up) + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), 0f, 0f), Text = text, Color = color, Size = size, Born = Time.time });

        void Animate(string id) => _motion?.OnEvent(new CombatEvent(_field.Time, CombatEventType.AbilityUsed, id, 0f));

        /// <summary>How far her swing reaches, shown on the ground before her for a moment (a blade's only).</summary>
        void Sweep()
        {
            if (_field.Build.IsRanged) return;
            var reach = FieldRules.CleaveReach + 0.8f;
            Disc(Color.white, _field.PlayerPosition + _field.PlayerFacing * (reach * 0.45f), reach * 0.75f, 0.22f, 0.5f, 0.5f, 0f);
        }

        void Show(FieldEvent e)
        {
            switch (e.Type)
            {
                case FieldEventType.AbilityUsed:
                    if (e.Id == "auto")
                    {
                        Animate("auto_swing");
                        GameAudio.Play(GameAudio.Sound.Swish, 0.5f);
                        Sweep();
                    }
                    else
                    {
                        Animate(e.Id);
                        switch (e.Id)
                        {
                            case "DoubleStrike": Sweep(); break;
                            case "UltimateSlash": GameAudio.Play(GameAudio.Sound.UltimateCry); break;
                            case "Evade": case "Lunge": case "Repel": GameAudio.Play(GameAudio.Sound.Whoosh); break;
                            case "LightningBolt": GameAudio.Play(GameAudio.Sound.Lightning); break;
                            case "FireBolt": case "Meteor": GameAudio.Play(GameAudio.Sound.Fire); break;
                            case "Guard": FieldNote("Guarding"); break;
                        }
                    }
                    break;
                case FieldEventType.AbilityRejected: FieldNote(e.Id); break;
                case FieldEventType.MobDamaged:
                {
                    var view = _mobViews[e.Mob];
                    view.Flinch = 1f;
                    view.ShownHpUntil = Time.time + 6f;
                    var skill = e.Id != "auto";
                    Say(e.At, view.Height + 0.4f, Mathf.RoundToInt(e.Amount).ToString(), e.Crit ? GameUi.Gold : Color.white, e.Crit ? 26 : skill ? 21 : 17);
                    if (e.Id == "auto" || e.Id == "DoubleStrike" || e.Id == "UltimateSlash" || e.Id == "Lunge") GameAudio.Play(GameAudio.Sound.Clang, 0.7f);
                    Burst(Color.white, e.At, 0.7f, 0.15f, view.Height * 0.5f);
                    break;
                }
                case FieldEventType.MobDown:
                {
                    var def = _field.Mobs[e.Mob].Def;
                    GameAudio.Play(GameAudio.Sound.Crumble, 0.8f);
                    Burst(new Color(0.75f, 0.8f, 1f), e.At, 1.8f, 0.45f, _mobViews[e.Mob].Height * 0.5f);
                    Say(e.At, _mobViews[e.Mob].Height + 1.2f, $"+{def.Xp} XP", GameUi.Gold, 19);
                    try { MonsterDown?.Invoke(def); }
                    catch (Exception ex) { Debug.LogException(ex); }
                    break;
                }
                case FieldEventType.MobWindup:
                    // Where the blow will land, filling as it comes: step out of it.
                    Disc(DangerColor, e.At, e.Amount, _field.Mobs[e.Mob].Def.Windup, 1f, 0.12f, 0.6f);
                    break;
                case FieldEventType.MobStruck:
                    Burst(DangerColor, e.At, e.Amount * 0.6f, 0.18f, 0.5f);
                    break;
                case FieldEventType.PlayerDamaged:
                    GameAudio.Play(GameAudio.Sound.Hurt);
                    _motion?.OnEvent(new CombatEvent(_field.Time, CombatEventType.PlayerDamaged, e.Id, e.Amount));
                    Say(e.At, 2.4f, $"-{Mathf.RoundToInt(e.Amount)}", GameUi.Bad, 20);
                    break;
                case FieldEventType.PlayerEvaded: Say(e.At, 2.4f, "evaded", GameUi.Blue, 16); break;
                case FieldEventType.PlayerDown: FieldNote("You fell"); break;
                case FieldEventType.BoltStruck:
                {
                    var from = _player.position + Vector3.up * 0.4f;
                    Spawn_(PrimitiveType.Sphere, GameUi.Blue, 0.14f, from, FieldWorld(e.At, 1f), Vector3.one * 0.8f, Vector3.one * 0.8f, solid: true);
                    Burst(GameUi.Blue, e.At, 1.3f, 0.35f);
                    GameAudio.Play(GameAudio.Sound.Lightning, 0.4f);
                    break;
                }
                case FieldEventType.ShotFired:
                {
                    // A shaft of light down the whole lane, thinning away.
                    var a = _player.position + Vector3.up * 0.3f;
                    var b = FieldWorld(e.At, 1.3f);
                    var fx = Spawn_(PrimitiveType.Cylinder, HolyColor, 0.5f, (a + b) * 0.5f, (a + b) * 0.5f,
                        new Vector3(e.Amount * 0.6f, Vector3.Distance(a, b) * 0.5f, e.Amount * 0.6f), new Vector3(0.05f, Vector3.Distance(a, b) * 0.5f, 0.05f), solid: true);
                    fx.T.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                    GameAudio.Play(GameAudio.Sound.Lightning);
                    break;
                }
                case FieldEventType.Empowered: FieldNote("Empowered"); GameAudio.Play(GameAudio.Sound.Roar, 0.6f); break;
                case FieldEventType.MobBound: Say(e.At, _mobViews[e.Mob].Height + 1f, "bound", GameUi.Blue, 15); break;
                case FieldEventType.BlastCalled:
                    if (e.Id != "Meteor" && e.Id != "FireBolt")
                    {
                        // An item's strike from above: the ground it will fall on, and a blade of light coming down.
                        var radius = _field.Blasts.LastOrDefault(b => b.Skill == e.Id)?.Radius ?? 2.5f;
                        Disc(HolyColor, e.At, radius, e.Amount, 1f, 0.15f, 0.55f);
                        var ground = FieldWorld(e.At, 2.5f);
                        Spawn_(PrimitiveType.Cylinder, HolyColor, e.Amount, ground + Vector3.up * 30f, ground, new Vector3(0.5f, 2.5f, 0.5f), new Vector3(0.5f, 2.5f, 0.5f), solid: true);
                    }
                    else if (e.Id == "Meteor")
                    {
                        Disc(FireColor, e.At, PlayerRules.MeteorRadius, e.Amount, 1f, 0.15f, 0.5f);
                        var ground = FieldWorld(e.At, 0.5f);
                        Spawn_(PrimitiveType.Sphere, FireColor, e.Amount, ground + new Vector3(8f, 40f, 0f), ground, Vector3.one * 3.5f, Vector3.one * 3.5f, solid: true);
                    }
                    else
                    {
                        var from = _player.position + Vector3.up * 0.4f;
                        Spawn_(PrimitiveType.Sphere, FireColor, Mathf.Max(0.12f, e.Amount), from, FieldWorld(e.At, 1f), Vector3.one * 1.3f, Vector3.one * 1.3f, solid: true);
                    }
                    break;
                case FieldEventType.BlastLanded:
                    if (e.Id != "Meteor" && e.Id != "FireBolt")
                    {
                        GameAudio.Play(GameAudio.Sound.Clang, 0.8f);
                        Burst(HolyColor, e.At, e.Amount, 0.4f);
                        Disc(HolyColor, e.At, e.Amount, 0.5f, 1f, 0.7f, 0f);
                        break;
                    }
                    GameAudio.Play(GameAudio.Sound.Fire, 1f, 0f);
                    Burst(FireColor, e.At, e.Amount, 0.7f);
                    Burst(new Color(1f, 0.9f, 0.5f), e.At, e.Amount * 0.5f, 0.45f);
                    Disc(FireColor, e.At, e.Amount, 0.9f, 1f, 0.7f, 0f);
                    break;
                case FieldEventType.LightningStruck:
                {
                    // A solid bolt from the sky that thins away, a flash where it strikes, and the ground lit under it.
                    var p = FieldWorld(e.At, 12f);
                    Spawn_(PrimitiveType.Cylinder, Color.white, 0.5f, p, p, new Vector3(1.1f, 12f, 1.1f), new Vector3(0.05f, 12f, 0.05f), solid: true);
                    Spawn_(PrimitiveType.Cylinder, BoltColor, 0.5f, p, p, new Vector3(1.8f, 12f, 1.8f), new Vector3(0.3f, 12f, 0.3f), 0.6f, 0f);
                    Burst(BoltColor, e.At, 2.2f, 0.45f, 1f);
                    Disc(BoltColor, e.At, 2.6f, 0.6f, 0.4f, 0.8f, 0f);
                    break;
                }
                case FieldEventType.FrostLaid: Disc(FrostColor, e.At, e.Amount, PlayerRules.FrostFieldSeconds, 1f, 0.6f, 0.35f); Burst(FrostColor, e.At, e.Amount * 0.5f, 0.5f); break;
                case FieldEventType.Repelled: Disc(Color.white, e.At, e.Amount, 0.3f, 0.15f, 0.6f, 0f); break;
            }
        }

        // ---------------- On screen ----------------

        GUIStyle _mobName, _numberStyle, _slotKey, _slotName;

        static string SkillLabel(string id) => id switch
        {
            "DoubleStrike" => "Double\nStrike", "UltimateSlash" => "Ultimate\nSlash", "LightningBolt" => "Lightning\nBolt", "FireBolt" => "Fire\nBolt",
            "FrostField" => "Frost\nField", _ => id,
        };

        /// <summary>Names and health over the faded in sight, the numbers, and on the field her health, mana and skill buttons.</summary>
        void DrawField(Camera camera, float scale, float w, float h, PlayerProfile profile)
        {
            _fieldCamera = camera;
            if (_field == null) return;
            _mobName ??= GameUi.With(GameUi.SmallCenter, size: 13, color: GameUi.Bad);
            _numberStyle ??= new GUIStyle(GameUi.Center) { fontStyle = FontStyle.Bold };
            _slotKey ??= GameUi.With(GameUi.Small, size: 12, color: GameUi.Gold);
            _slotName ??= GameUi.With(GameUi.SmallCenter, size: 10);

            Vector2? Screen_(Vector3 world)
            {
                var s = camera.WorldToScreenPoint(world);
                return s.z <= 0f ? (Vector2?)null : new Vector2(s.x / scale, (Screen.height - s.y) / scale);
            }

            for (var i = 0; i < _mobViews.Count; i++)
            {
                var mob = _field.Mobs[i];
                if (!mob.Alive) continue;
                var world = FieldWorld(mob.Position, _mobViews[i].Height + 0.7f);
                if (Vector3.Distance(Flat(world), Flat(_player.position)) > 45f) continue;
                if (!(Screen_(world) is Vector2 at)) continue;
                GameUi.Shadow(new Rect(at.x - 90f, at.y - 20f, 180f, 18f), mob.Def.Name, _mobName, new Color(0f, 0f, 0f, 0.8f));
                if (mob.Hp < mob.Def.Hp || mob.State != FieldMobState.Wander || Time.time < _mobViews[i].ShownHpUntil)
                    GameUi.Bar(new Rect(at.x - 34f, at.y - 2f, 68f, 7f), mob.Hp / mob.Def.Hp, GameUi.Foe);
            }

            foreach (var n in _numbers)
            {
                var age = Time.time - n.Born;
                if (!(Screen_(n.At + Vector3.up * (age * 1.6f)) is Vector2 at)) continue;
                _numberStyle.fontSize = n.Size;
                var c = n.Color;
                c.a = Mathf.Clamp01((1.1f - age) / 0.4f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, c.a);
                GameUi.Shadow(new Rect(at.x - 80f, at.y - 16f, 160f, 32f), n.Text, GameUi.With(_numberStyle, color: c), new Color(0f, 0f, 0f, 0.9f));
                GUI.color = old;
            }

            if (!Hunting || profile == null) return;

            // Her health and mana, and the ten skill buttons with what is on each and how long until it is ready.
            const float slot = 54f, gap = 6f;
            var rowWidth = 10f * slot + 9f * gap;
            var left = w * 0.5f - rowWidth * 0.5f;
            var top = h - 132f;
            GameUi.Panel(new Rect(left - 14f, top - 44f, rowWidth + 28f, 128f), 0.78f);
            GameUi.Bar(new Rect(left, top - 34f, rowWidth * 0.58f, 20f), _field.PlayerHp / _field.PlayerMaxHp, GameUi.Health,
                $"{Mathf.CeilToInt(_field.PlayerHp)} / {Mathf.RoundToInt(_field.PlayerMaxHp)}", GameUi.With(GameUi.SmallCenter, size: 12));
            GameUi.Bar(new Rect(left + rowWidth * 0.6f, top - 34f, rowWidth * 0.4f, 20f), _field.PlayerMp / Mathf.Max(1f, _field.PlayerMaxMp), GameUi.Mana,
                $"{Mathf.FloorToInt(_field.PlayerMp)} / {Mathf.RoundToInt(_field.PlayerMaxMp)}", GameUi.With(GameUi.SmallCenter, size: 12));
            for (var i = 0; i < 10; i++)
            {
                var r = new Rect(left + i * (slot + gap), top - 6f, slot, slot);
                var id = FieldSkillKeys != null && i < FieldSkillKeys.Length ? FieldSkillKeys[i] : null;
                var own = Enum.TryParse<Ability>(id ?? "", out var ability);
                var itemName = !own && id != null ? _field.ItemSkillName(id) : null;
                var known = own || itemName != null;
                GameUi.Fill(r, id != null && known ? new Color(0.1f, 0.125f, 0.18f, 0.95f) : new Color(0.06f, 0.07f, 0.1f, 0.7f), 6f);
                GUI.Label(new Rect(r.x + 4f, r.y + 1f, 20f, 16f), Progress.SkillButtonNames[i], _slotKey);
                if (id == null) continue;
                _slotName.normal.textColor = known ? GameUi.Text : GameUi.Faint;
                GUI.Label(new Rect(r.x, r.y + 14f, r.width, r.height - 14f), own ? SkillLabel(id) : itemName != null ? itemName.Replace(' ', '\n') : "not\nworn", _slotName);
                if (!known) continue;
                var cd = own ? _field.CooldownRemaining(ability) : _field.ItemCooldownRemaining(id);
                if (cd <= 0f) continue;
                GameUi.Fill(r, new Color(0f, 0f, 0f, 0.62f), 6f);
                GUI.Label(r, cd >= 1f ? Mathf.CeilToInt(cd).ToString() : cd.ToString("0.0"), GameUi.Center);
            }
            GUI.Label(new Rect(left, top + 54f, rowWidth, 20f),
                $"A  auto-attack {(_field.AutoAttacking ? "on" : "off")}   ·   a blow lands in the red circle: step out of it   ·   spells go where the mouse points",
                GameUi.With(GameUi.SmallCenter, size: 11, color: GameUi.Dim));

            if (_field.PlayerDown)
                GameUi.Banner(new Rect(w * 0.5f - 230f, h * 0.4f, 460f, 50f), "You fell.  Waking on College Walk…", GameUi.Bad);
            else if (_fieldNote != null && Time.time < _fieldNoteUntil)
            {
                var width = GameUi.Center.CalcSize(new GUIContent(_fieldNote)).x + 50f;
                GameUi.Banner(new Rect(w * 0.5f - width * 0.5f, top - 92f, width, 36f), _fieldNote, GameUi.Blue);
            }
        }
    }
}
