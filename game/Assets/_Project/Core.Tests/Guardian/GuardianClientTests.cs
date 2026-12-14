using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace TheArtifacts.Core.Tests.Guardian
{
    public class GuardianClientTests
    {
        const string Lion = "columbia_lion";

        sealed class FakeBackend : IGuardianBackend
        {
            public Func<GuardianCall, CancellationToken, Task<GuardianDecision>> Answer;
            public int Calls;

            public Task<GuardianDecision> ConfigureAsync(GuardianCall call, CancellationToken cancellationToken)
            {
                Calls++;
                return Answer(call, cancellationToken);
            }
        }

        static GuardianCall Call(bool adaptive = true) =>
            new GuardianCall(Lion, PrototypeContent.StarterBuild.Artifacts.Select(a => a.Id), 0, adaptive);

        /// <summary>A setup inside the starter build's allowed range that is not the default.</summary>
        static GuardianDecision InRange(string announcement = null)
        {
            var space = PrototypeContent.AllowedSpaceFor(PrototypeContent.StarterBuild.GearScore);
            return new GuardianDecision
            {
                StatTier = space.StatTiers.OrderBy(t => t).First(),
                SkillIds = space.SkillPool.OrderBy(s => s).Take(space.MinSkills).ToArray(),
                StrategyId = space.Strategies.OrderBy(s => s).First(),
                Adaptive = true,
                FallbackReason = nameof(FallbackReason.None),
                Announcement = announcement,
            };
        }

        static FakeBackend Returning(GuardianDecision d) =>
            new FakeBackend { Answer = (c, t) => Task.FromResult(d) };

        [Test]
        public async Task ScriptedMode_UsesTheDefault_WithoutCallingTheServer()
        {
            var backend = Returning(InRange());

            var fight = await new GuardianClient(backend).ConfigureAsync(Call(adaptive: false));

            Assert.That(backend.Calls, Is.EqualTo(0));
            Assert.That(fight.Source, Is.EqualTo(SetupSource.Scripted));
            Assert.That(fight.Setup.ToString(), Is.EqualTo(PrototypeContent.DefaultSetupFor(PrototypeContent.Guardian.Id).ToString()));
        }

        [Test]
        public async Task NoServer_UsesTheLocalDefault()
        {
            var fight = await new GuardianClient(null).ConfigureAsync(Call());

            Assert.That(fight.Source, Is.EqualTo(SetupSource.LocalFallback));
            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.ServiceUnavailable)));
            Assert.That(fight.Setup.ToString(), Is.EqualTo(PrototypeContent.FallbackSetupFor(PrototypeContent.Guardian.Id, 0).ToString()));
        }

        [Test]
        public void ThePlanLine_NamesTheStrategyAndEverySkillOfTheSetup_InTheEnginesWords()
        {
            foreach (var g in PrototypeContent.Guardians)
            foreach (var strategy in PrototypeContent.StrategyIds)
            {
                var ids = PrototypeContent.PoolFor(g).Concat(PrototypeContent.HeldSkills(g)).Select(k => k.Id).Distinct().ToArray();
                var line = PrototypeContent.PlanLine(new GuardianSetup("T3", ids, strategy));
                foreach (var id in ids)
                {
                    Assert.That(line, Does.Contain(PrototypeContent.Skill(id).Name), $"{g.Id}: {id}");
                    if (id.Contains("_")) Assert.That(line, Does.Not.Contain(id), "a name, not an id");
                }
                Assert.That(line, Does.StartWith("It means to"), strategy);
            }
            var one = PrototypeContent.PlanLine(new GuardianSetup("T1", new[] { "cleave", "maul" }, "combo"));
            Assert.That(one, Is.EqualTo("It means to pin you down, then strike. It brings Cleave, Maul."));
        }

        [Test]
        public void WithoutTheAgent_AGuardianIsFoughtAtTheTierOfHerGearScore_WithTheFirstSkillsOfItsPool()
        {
            // 2026-12-14: the fallback follows the challenger (it was T2 for everyone), so a new account meets T1 with or without the agent.
            foreach (var g in PrototypeContent.Guardians)
            foreach (var (gear, tier, count) in new[] { (0, "T1", 4), (2, "T1", 4), (3, "T2", 4), (5, "T2", 4), (6, "T3", 5), (9, "T3", 5) })
            {
                var setup = PrototypeContent.FallbackSetupFor(g.Id, gear);
                Assert.That(setup.StatTier, Is.EqualTo(tier), $"{g.Id} at gear score {gear}");
                Assert.That(setup.StatTier, Is.EqualTo(PrototypeContent.TierFor(gear)), "the tier the engine gives with the agent");
                Assert.That(setup.StrategyId, Is.EqualTo("reactive"), g.Id);
                Assert.That(setup.SkillIds.Count, Is.EqualTo(count), g.Id);
                Assert.That(setup.SkillIds.Take(4), Is.EqualTo(PrototypeContent.SpeciesPools[g.Type]), g.Id);
                Assert.That(setup.SkillIds.Distinct().Count(), Is.EqualTo(count), g.Id);
            }
            Assert.That(PrototypeContent.FallbackSetupFor(PrototypeContent.Guardian.Id, 6, eased: true).StatTier, Is.EqualTo("T2"), "one lower when eased");
            Assert.That(PrototypeContent.StrategyIds, Does.Not.Contain("steady"), "no Guardian's setup has the plain rotation");
            Assert.That(PrototypeContent.DefaultSetupFor(PrototypeContent.Guardian.Id).StatTier, Is.EqualTo("T3"), "the scripted mode is as it was");
        }

        [Test]
        public async Task ServerSetup_InRange_IsUsed_WithItsAnnouncement()
        {
            var answer = InRange("At last, a worthy challenger.");

            var fight = await new GuardianClient(Returning(answer)).ConfigureAsync(Call());

            Assert.That(fight.Source, Is.EqualTo(SetupSource.Server));
            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.None)));
            Assert.That(fight.Setup.ToString(), Is.EqualTo(answer.ToSetup().ToString()));
            Assert.That(fight.Announcement, Is.EqualTo("At last, a worthy challenger."));
        }

        [Test]
        public async Task ServerFallback_UsesTheDefault_AndSaysNothing()
        {
            var answer = InRange("ignored");
            answer.UsedFallback = true;
            answer.FallbackReason = nameof(FallbackReason.Timeout);

            var fight = await new GuardianClient(Returning(answer)).ConfigureAsync(Call());

            Assert.That(fight.Source, Is.EqualTo(SetupSource.Server));
            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.Timeout)));
            Assert.That(fight.Setup.ToString(), Is.EqualTo(PrototypeContent.FallbackSetupFor(PrototypeContent.Guardian.Id, 0).ToString()));
            Assert.That(fight.Announcement, Is.Null);
        }

        [Test]
        public async Task SlowServer_FallsBackAtTheClientTimeout()
        {
            var backend = new FakeBackend
            {
                Answer = async (c, t) => { await Task.Delay(TimeSpan.FromSeconds(5), t); return InRange(); },
            };
            var client = new GuardianClient(backend, TimeSpan.FromMilliseconds(50));

            var fight = await client.ConfigureAsync(Call());

            Assert.That(fight.Source, Is.EqualTo(SetupSource.LocalFallback));
            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.Timeout)));
            Assert.That(fight.LatencyMs, Is.LessThan(2000));
            Assert.That(client.SessionFlagged, Is.False, "a late answer is not an outage");
        }

        [Test]
        public async Task ServerError_FlagsTheSession_AndLaterAttemptsSkipTheCall()
        {
            var backend = new FakeBackend { Answer = (c, t) => throw new InvalidOperationException("offline") };
            var client = new GuardianClient(backend);

            var first = await client.ConfigureAsync(Call());
            var second = await client.ConfigureAsync(Call());

            Assert.That(first.FallbackReason, Is.EqualTo(nameof(FallbackReason.ServiceUnavailable)));
            Assert.That(second.Source, Is.EqualTo(SetupSource.LocalFallback));
            Assert.That(client.SessionFlagged, Is.True);
            Assert.That(backend.Calls, Is.EqualTo(1));
        }

        [Test]
        public async Task ServerUnavailableReply_AlsoFlagsTheSession()
        {
            var answer = InRange();
            answer.UsedFallback = true;
            answer.FallbackReason = nameof(FallbackReason.ServiceUnavailable);
            var backend = Returning(answer);
            var client = new GuardianClient(backend);

            await client.ConfigureAsync(Call());
            await client.ConfigureAsync(Call());

            Assert.That(client.SessionFlagged, Is.True);
            Assert.That(backend.Calls, Is.EqualTo(1));
        }

        [Test]
        public async Task OutOfRangeReply_IsReplacedByTheLocalDefault()
        {
            var answer = InRange("ignored");
            answer.StatTier = "T9";

            var fight = await new GuardianClient(Returning(answer)).ConfigureAsync(Call());

            Assert.That(fight.Source, Is.EqualTo(SetupSource.LocalFallback));
            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.TierOutOfRange)));
            Assert.That(fight.Announcement, Is.Null);
        }

        [Test]
        public async Task EmptyReply_IsMalformed()
        {
            var fight = await new GuardianClient(Returning(null)).ConfigureAsync(Call());

            Assert.That(fight.FallbackReason, Is.EqualTo(nameof(FallbackReason.Malformed)));
        }
    }
}
