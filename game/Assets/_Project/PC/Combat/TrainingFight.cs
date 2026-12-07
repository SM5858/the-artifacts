using System;
using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Game;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// The training fight's lessons [DECIDED 2026-12-03 by the student: a practice fight for a first-time player]:
    /// one thing at a time against the Lion's Echo (PrototypeContent.TrainingGuardian), which stands still until the
    /// lesson needs it to attack and cannot fall, nor she, until the last lesson. Each lesson ends when the player
    /// has done what it asks; nothing is timed. It watches the fight's events and sets the fight's training rules.
    /// </summary>
    public sealed class TrainingFight
    {
        sealed class Lesson
        {
            public string Title;
            public Func<string> Text;
            /// <summary>What it asks for, each with how far along it is (0 to 1).</summary>
            public Func<(string what, float done)[]> Goals;
            public Action Enter, Tick;
        }

        /// <summary>The fight's rules while it is a training fight; give them to the fight (CombatSim.Training).</summary>
        public readonly TrainingRules Rules = new TrainingRules { GuardianHolds = true, PlayerHpFloor = 1f };

        const float Praise = 1.4f, MinLesson = 5f;
        /// <summary>The blade's part of the training has this many lessons, and the staff's part the rest of <see cref="Count"/>.</summary>
        const int BladeLessons = 6, AllLessons = 12;
        /// <summary>The attack she learns to avoid: a slam beside it with the blade, a charge from afar with the staff.</summary>
        readonly string _attack;
        readonly float _attackWithin;

        /// <summary>From how far a Fire Bolt has to land in the lesson fought from afar.</summary>
        const float AfarDistance = 8f;

        readonly Func<string, string> _key;
        float _onFrost;
        int _farHits, _fireHits, _meteorHits;
        readonly Lesson[] _lessons;
        CombatSim _sim;
        int _index, _cursor;
        /// <summary>When the current lesson's goals were all met (real time); it gives way to the next a moment later.</summary>
        float _metAt = -1f;
        /// <summary>When the current lesson began (real time).</summary>
        float _lessonAt;
        // What the player has done in the current lesson.
        float _walked;
        Vec2 _last;
        int _autoHits, _avoided;
        bool _hitThisAttack, _attackOut;
        float _nextAttack;
        readonly HashSet<string> _used = new HashSet<string>();

        /// <param name="key">The button a skill is on in this fight ("Q"; an ability's name or an item's id), for the lessons' texts.</param>
        /// <param name="ranged">The training's second part, with the staff (spells, from afar), instead of its first, with the blade.</param>
        public TrainingFight(Func<string, string> key, bool ranged)
        {
            _key = key;
            Ranged = ranged;
            _attack = ranged ? "charge" : "slam";
            _attackWithin = ranged ? 13f : 7f;
            string K(Ability a) => $"<b>{_key(a.ToString())}</b>";
            float Used(Ability a) => _used.Contains(a.ToString()) ? 1f : 0f;

            var move = new Lesson
            {
                Title = "Move",
                Text = () => "The ring <b>lends you a dagger</b> for the first half of this training, and a staff for the second. Finish the training and both are yours. " +
                    "Walk with the <b>arrow keys</b>, or hold the mouse button on the ground where you want to go.",
                Goals = () => new[] { ("Walk around", _walked / 8f) },
            };
            var avoid = new Lesson
            {
                Title = "Avoid its attack",
                Text = () => ranged
                    ? "Distance is no shelter from every attack: the Echo <b>charges</b>. A <b>red lane</b> on the floor shows its path. " +
                      $"Step sideways out of the lane, or press {K(Ability.Evade)} to dash out of it."
                    : "Now the Echo strikes back. <b>Red on the floor</b> shows where its attack will land. " +
                      $"Stay near it, and when the red appears walk out of it, or press {K(Ability.Evade)} to dash through.",
                Goals = () => new[] { (ranged ? "Avoid two charges" : "Avoid two attacks", _avoided / 2f) },
                // With the staff she keeps away, so the Echo walks after her until it is near enough to charge.
                Enter = () => Rules.GuardianWalks = ranged,
                Tick = Attacks,
            };
            // The first item with a skill of its own [DECIDED 2026-12-06 by the student]: the training gives it and
            // tells her there are many more to collect.
            var charm = new Lesson
            {
                Title = "Artifacts",
                Text = () => "The ring gives you your first item of power, the <b>Hunter's Charm</b>. It is yours to keep, and it holds a skill of its own: " +
                             $"press <b>{_key(PrototypeContent.CharmId)}</b> for <b>Mana Bolt</b>, a bolt that follows the Echo and always lands. " +
                             "The Guardians' <b>artifacts</b> hold far stronger skills and powers. Beat the Guardians and collect them.",
                Goals = () => new[] { ("Cast Mana Bolt", _used.Contains(PrototypeContent.CharmId) ? 1f : 0f) },
                Enter = () => Rules.GuardianWalks = false,
            };
            var finish = new Lesson
            {
                Title = "Defeat the Echo",
                Text = () => ranged
                    ? "The Echo fights freely now, as a Guardian does. Use what you have learned and bring it down, and " +
                      "the dagger and the staff are your <b>gift</b>: you will choose which to carry. " +
                      "Afterwards, <b>I</b> is where you put on your gear, and <b>K</b> where you choose your skills."
                    // The blade's part ends in a fight of its own [DECIDED 2026-12-08 by the student].
                    : "The Echo fights freely now, as a Guardian does. Bring it down <b>with the blade</b>: avoid its attacks, " +
                      $"strike while it is open, and keep {K(Ability.UltimateSlash)} for when it glows green. The ring will call it up again for the staff.",
                Goals = () => new[] { ("Defeat the Echo", _sim.Outcome == CombatOutcome.Win ? 1f : 1f - _sim.GuardianHp / Mathf.Max(1f, _finishFrom)) },
                Enter = () =>
                {
                    _finishFrom = _sim.GuardianHp;
                    Rules.GuardianHolds = false;
                    Rules.GuardianWalks = false;
                    Rules.GuardianHpFloor = 0f;
                    Rules.LongerRecovery = 0f;
                    // As in a real fight: her mana and cooldowns.
                    Rules.ExtraMpRegen = 0f;
                    Rules.CooldownScale = 1f;
                },
            };

            _lessons = !ranged
                ? new[]
                {
                    move,
                    new Lesson
                    {
                        Title = "Attack",
                        Text = () => "Press <b>A</b> to turn auto-attack on, then walk up to the Echo. You strike by yourself while it is within reach.",
                        Goals = () => new[] { ("Land three hits", _autoHits / 3f) },
                    },
                    new Lesson
                    {
                        Title = "Sword skills",
                        Text = () => $"{K(Ability.DoubleStrike)} Double Strike cuts twice. {K(Ability.Lunge)} Lunge leaps onto the Echo from a distance. " +
                                     "A skill's slot goes dark after use: that is its cooldown.",
                        Goals = () => new[] { ("Use Double Strike", Used(Ability.DoubleStrike)), ("Use Lunge", Used(Ability.Lunge)) },
                    },
                    avoid,
                    new Lesson
                    {
                        Title = "The opening",
                        Text = () => "Right after its attack the Echo <b>glows green</b>: it is open. Avoid the attack, then press " +
                                     $"{K(Ability.UltimateSlash)} while it is green: Ultimate Slash, the blade's ultimate and your strongest blow.",
                        Goals = () => new[] { ("Use Ultimate Slash while it glows green", Used(Ability.UltimateSlash)) },
                        Enter = () => Rules.LongerRecovery = 2.5f,
                        Tick = Attacks,
                    },
                    finish,
                }
                // The staff's part [DECIDED 2026-12-06 by the student: ranged play has lessons of its own, so that a
                // new player can tell which way of fighting suits her; 2026-12-07: they follow the blade's in one
                // training, as a second fight]. Meteor is on R throughout, Frost Field is where Lunge would be and Repel where Double Strike would.
                : new[]
                {
                    new Lesson
                    {
                        Title = "Spells",
                        Text = () => "Now the other way to fight. The ring <b>lends you a staff</b>: it brings your mana back faster, and your skills have changed with it. " +
                                     $"Spells cost <b>MP</b>, the blue bar; it refills with time. {K(Ability.LightningBolt)} Lightning strikes around you. " +
                                     $"Hold {K(Ability.FireBolt)}, aim with the mouse, and release: Fire Bolt, which flies straight and can miss.",
                        Goals = () => new[] { ("Cast Lightning near the Echo", Used(Ability.LightningBolt)), ("Hit the Echo with Fire Bolt", (float)_fireHits) },
                        Enter = () =>
                        {
                            // In the lessons on spells mana comes back fast and a missed spell is soon ready again.
                            Rules.ExtraMpRegen = 8f;
                            Rules.CooldownScale = 0.3f;
                        },
                    },
                    avoid,
                    new Lesson
                    {
                        Title = "Fight from afar",
                        Text = () => "A caster keeps away and aims. The Echo <b>walks after you</b> now. " +
                                     $"Hold {K(Ability.FrostField)}, mark the ground in its way with the mouse, and release: on the ice it walks at under a third of its speed. " +
                                     $"Then hit it with {K(Ability.FireBolt)} Fire Bolt from a distance. When it reaches you all the same, {K(Ability.Repel)} <b>Repel</b> throws it back.",
                        Goals = () => new[]
                        {
                            ("Slow the Echo on the ice", _onFrost / 2f),
                            ("Throw the Echo back with Repel", Used(Ability.Repel)),
                            ($"Land a Fire Bolt from {AfarDistance:0} m or more", (float)_farHits),
                        },
                        Enter = () => Rules.GuardianWalks = true,
                    },
                    new Lesson
                    {
                        Title = "Meteor",
                        Text = () => $"{K(Ability.Meteor)} is <b>Meteor</b>, the staff's ultimate. Hold it, mark a spot, release: " +
                                     "it falls <b>two seconds later</b>, and misses if the Echo has walked out of the circle. " +
                                     $"Freeze the ground with {K(Ability.FrostField)} first to keep the Echo there.",
                        Goals = () => new[] { ("Hit the Echo with Meteor", (float)_meteorHits) },
                    },
                    charm,
                    finish,
                };
        }

        /// <summary>The training's second part, with the staff, not its first, with the blade.</summary>
        public bool Ranged { get; }

        /// <summary>The blade's part is done (the Echo fell to it, a moment ago): the fight starts again as the staff's part.</summary>
        public bool PartDone { get; private set; }

        float _finishFrom;

        /// <summary>The fight these lessons run in; call once it exists (its Training must be <see cref="Rules"/>).</summary>
        public void Begin(CombatSim sim)
        {
            _sim = sim;
            _lessonAt = Time.time;
            _last = sim.PlayerPosition;
            // It cannot fall before the last lesson, and keeps enough health for that one to be a short fight.
            Rules.GuardianHpFloor = sim.GuardianMaxHp * 0.45f;
        }

        public int Number => (Ranged ? BladeLessons : 0) + _index + 1;
        public int Count => AllLessons;
        public string Title => _lessons[_index].Title;
        public string Text => _lessons[_index].Text();
        public (string what, float done)[] Goals => _lessons[_index].Goals();
        /// <summary>The lesson's goals are met and the next is about to begin.</summary>
        public bool Praised => _metAt >= 0f && _index < _lessons.Length - 1;
        /// <summary>The blade's part has just been won, and the staff's is about to begin.</summary>
        public bool BetweenParts => !Ranged && _sim != null && _sim.Outcome == CombatOutcome.Win;
        float _wonAt = -1f;

        /// <summary>The Echo attacks whenever it is free and she is near, and each attack she is not hit by counts.</summary>
        void Attacks()
        {
            Rules.GuardianHolds = true;
            if (_attackOut || _sim.Time < _nextAttack || _sim.DistanceToGuardian > _attackWithin) return;
            if (_sim.CastNow(_attack))
            {
                _attackOut = true;
                _hitThisAttack = false;
            }
        }

        /// <summary>Each frame of the fight, after it has stepped.</summary>
        public void Update()
        {
            if (_sim == null) return;
            _walked += Vec2.Distance(_sim.PlayerPosition, _last);
            _last = _sim.PlayerPosition;
            if (_sim.GuardianOnFrost) _onFrost += Time.deltaTime;
            for (; _cursor < _sim.Events.Count; _cursor++)
            {
                var e = _sim.Events[_cursor];
                switch (e.Type)
                {
                    case CombatEventType.GuardianDamaged when e.Id == "auto": _autoHits++; break;
                    case CombatEventType.AbilityUsed: _used.Add(e.Id); break;
                    case CombatEventType.GuardianDamaged when e.Id == "fire_bolt":
                        _fireHits++;
                        if (_sim.DistanceToGuardian >= AfarDistance) _farHits++;
                        break;
                    case CombatEventType.GuardianDamaged when e.Id == "meteor": _meteorHits++; break;
                    case CombatEventType.PlayerDamaged: _hitThisAttack = true; break;
                    case CombatEventType.RecoveryStarted when _attackOut:
                        _attackOut = false;
                        if (!_hitThisAttack) _avoided++;
                        _nextAttack = e.Time + e.Amount + 1.2f;
                        break;
                }
            }
            if (BetweenParts)
            {
                // The Echo has fallen to the blade: a moment to see it, then the staff's part.
                if (_wonAt < 0f) _wonAt = Time.time;
                else if (Time.time - _wonAt >= 2.5f) PartDone = true;
            }
            if (_sim.Outcome != CombatOutcome.Ongoing) return;
            var lesson = _lessons[_index];
            if (_metAt < 0f)
            {
                lesson.Tick?.Invoke();
                if (_index < _lessons.Length - 1 && lesson.Goals().All(g => g.done >= 1f)) _metAt = Time.time;
            }
            // A lesson stays long enough to be read, even when what it asks was done at once.
            else if (Time.time - _metAt >= Praise && Time.time - _lessonAt >= MinLesson) Next();
        }

        void Next()
        {
            _metAt = -1f;
            _lessonAt = Time.time;
            _index++;
            _walked = 0f;
            _autoHits = _avoided = _farHits = _fireHits = _meteorHits = 0;
            _onFrost = 0f;
            _used.Clear();
            _attackOut = false;
            _nextAttack = _sim.Time + 1.5f;
            Rules.GuardianHolds = true;
            _lessons[_index].Enter?.Invoke();
        }

        GUIStyle _step, _title, _goal;

        /// <summary>The lesson's card, top left: which lesson, what to do, and how far along she is.</summary>
        public void Draw(float w, float h)
        {
            _step ??= GameUi.With(GameUi.Small, size: 13, color: GameUi.Gold);
            _title ??= GameUi.With(GameUi.Title, size: 24);
            _goal ??= GameUi.With(GameUi.Label, size: 15);
            const float width = 400f;
            var text = Text;
            var textHeight = GameUi.Wrap.CalcHeight(new GUIContent(text), width - 40f);
            var goals = Goals;
            var r = new Rect(16f, 16f, width, 76f + textHeight + goals.Length * 28f + 36f);
            GameUi.Panel(r, 0.9f, Praised ? GameUi.Good : GameUi.Gold);
            GUI.Label(new Rect(r.x + 20f, r.y + 10f, width - 40f, 18f), $"TRAINING   {Number} / {Count}", _step);
            GUI.Label(new Rect(r.x + 20f, r.y + 28f, width - 40f, 34f), Title, _title);
            GUI.Label(new Rect(r.x + 20f, r.y + 66f, width - 40f, textHeight), text, GameUi.Wrap);
            var y = r.y + 76f + textHeight;
            foreach (var (what, done) in goals)
            {
                var met = done >= 1f;
                var box = new Rect(r.x + 20f, y + 3f, 18f, 18f);
                GameUi.Inset(box);
                if (met) GameUi.Fill(new Rect(box.x + 4f, box.y + 4f, 10f, 10f), GameUi.Good, 2f);
                else if (done > 0f) GameUi.Fill(new Rect(box.x + 4f, box.y + 4f, 10f * Mathf.Clamp01(done), 10f), GameUi.Gold, 2f);
                _goal.normal.textColor = met ? GameUi.Good : GameUi.Text;
                GUI.Label(new Rect(box.xMax + 10f, y, width - 70f, 24f), what, _goal);
                y += 28f;
            }
            if (Praised) GUI.Label(new Rect(r.x + 20f, r.yMax - 32f, width - 40f, 22f), "Well done.", GameUi.With(GameUi.Bold, color: GameUi.Good));
            else GameUi.KeyHint(r.x + 20f, r.yMax - 32f, "Esc", "Skip the training");
        }
    }
}
