using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace GuardianModule
{
    /// <summary>What the model returned (fields may be null if malformed) and what it cost.</summary>
    public sealed class ModelAnswer
    {
        public GuardianSetup Proposal { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public string StopReason { get; set; }
    }

    /// <summary>The model behind the Guardian. Throws on service errors.</summary>
    public interface IGuardianModel
    {
        string ModelId { get; }
        Task<ModelAnswer> ProposeAsync(GuardianRequest request, CancellationToken cancellationToken);
    }

    /// <summary>
    /// One call at fight start: build the request from the allowed snapshot, call the model under the
    /// 3 s deadline with no retries, validate, and fall back to the default Guardian on any failure.
    /// </summary>
    public sealed class GuardianService
    {
        readonly IGuardianModel _model;

        public GuardianService(IGuardianModel model) => _model = model;

        /// <param name="attemptsOnThisGuardian">Failed attempts on this Guardian since the last win.</param>
        /// <param name="guardianId">The Guardian being fought; its loot pool sets the easing threshold.</param>
        /// <param name="skillIds">The skills on her buttons (ability names; anything else is ignored), or null for the default layout.</param>
        /// <param name="passiveSkill">Her passive skill's name, or null.</param>
        public async Task<GuardianDecision> DecideAsync(string[] equippedArtifactIds, int attemptsOnThisGuardian, bool adaptive,
            string guardianId = null, string[] skillIds = null, string passiveSkill = null)
        {
            guardianId ??= PrototypeContent.Guardian.Id;
            var build = PrototypeContent.Build(equippedArtifactIds ?? Array.Empty<string>());
            var eased = PrototypeContent.IsEased(guardianId, attemptsOnThisGuardian);
            // The Guardian's own pool (its creature type's skills, its nature's, and those of the artifacts it wears)
            // and its own scripted setup.
            var space = PrototypeContent.AllowedSpaceFor(build.GearScore, eased, PrototypeContent.GuardianById(guardianId));
            var defaultSetup = PrototypeContent.DefaultSetupFor(guardianId);
            var fallbackSetup = PrototypeContent.FallbackSetupFor(guardianId, build.GearScore, eased);

            var decision = new GuardianDecision
            {
                Adaptive = adaptive,
                GearScore = build.GearScore,
                AttemptsOnThisGuardian = attemptsOnThisGuardian,
                GuardianId = guardianId,
            };

            if (!adaptive || _model == null)
            {
                // Scripted baseline (or the human override in Configuration Document 2.10): no model call.
                Fill(decision, new SetupDecision(defaultSetup, FallbackReason.None));
                decision.UsedFallback = false;
                return decision;
            }

            // The scripted baseline never eases or speaks; only the adaptive Guardian does.
            decision.Eased = eased;
            decision.Announcement = PrototypeContent.Announcement(build.GearScore, eased);
            var request = GuardianRequest.Build(GuardianRequest.Snapshot(build, eased, skillIds, passiveSkill), space, PrototypeContent.GuardianById(guardianId));
            decision.SnapshotHash = request.SnapshotHash;
            decision.Model = _model.ModelId;

            ModelAnswer answer = null;
            var timer = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource();
            try
            {
                var call = _model.ProposeAsync(request, cts.Token);
                var deadline = Task.Delay(GuardianSetupValidator.Deadline + TimeSpan.FromMilliseconds(1));
                if (await Task.WhenAny(call, deadline).ConfigureAwait(false) == call)
                    answer = await call.ConfigureAwait(false);
                else
                    cts.Cancel();
            }
            catch (Exception)
            {
                answer = null; // service unavailable or request error
            }
            timer.Stop();

            decision.LatencyMs = timer.ElapsedMilliseconds;
            decision.InputTokens = answer?.InputTokens ?? 0;
            decision.OutputTokens = answer?.OutputTokens ?? 0;
            decision.StopReason = answer?.StopReason;
            // The engine sets the tier (PrototypeContent.TierFor); the model chooses only the skills and the strategy.
            if (answer?.Proposal != null)
                answer.Proposal = new GuardianSetup(PrototypeContent.TierFor(build.GearScore, eased), answer.Proposal.SkillIds, answer.Proposal.StrategyId);
            decision.ProposedSetup = answer?.Proposal?.ToString();

            var result = GuardianSetupValidator.Decide(answer?.Proposal, timer.Elapsed, space, fallbackSetup);
            Fill(decision, result);
            if (result.UsedFallback) decision.Announcement = null;  // the default Guardian did not adapt
            return decision;
        }

        /// <summary>
        /// Like <see cref="DecideAsync"/>, but an adaptive call with no model (no API key) returns the default
        /// Guardian marked ServiceUnavailable, so the client flags the session (Configuration Document 2.8).
        /// Shared by the Cloud Code function and the local stand-in server (tools/LiveEval serve).
        /// </summary>
        public static async Task<GuardianDecision> DecideOrUnavailableAsync(IGuardianModel model, string[] equippedArtifactIds,
            int attemptsOnThisGuardian, bool adaptive, string guardianId = null, string[] skillIds = null, string passiveSkill = null)
        {
            if (model != null || !adaptive)
                return await new GuardianService(model).DecideAsync(equippedArtifactIds, attemptsOnThisGuardian, adaptive, guardianId, skillIds, passiveSkill)
                    .ConfigureAwait(false);

            var d = await new GuardianService(null).DecideAsync(equippedArtifactIds, attemptsOnThisGuardian, adaptive: false, guardianId)
                .ConfigureAwait(false);
            d.Adaptive = true;
            Fill(d, new SetupDecision(PrototypeContent.FallbackSetupFor(d.GuardianId, d.GearScore, d.Eased), TheArtifacts.Core.Guardian.FallbackReason.ServiceUnavailable));
            d.UsedFallback = true;
            d.FallbackReason = nameof(TheArtifacts.Core.Guardian.FallbackReason.ServiceUnavailable);
            return d;
        }

        static void Fill(GuardianDecision d, SetupDecision result)
        {
            d.StatTier = result.Setup.StatTier;
            d.SkillIds = new string[result.Setup.SkillIds.Count];
            for (var i = 0; i < d.SkillIds.Length; i++) d.SkillIds[i] = result.Setup.SkillIds[i];
            d.StrategyId = result.Setup.StrategyId;
            d.UsedFallback = result.UsedFallback;
            d.FallbackReason = result.Reason.ToString();
        }
    }
}
