using System.Collections.Concurrent;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TheArtifacts.Core.Guardian;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudCode.Core;

namespace GuardianModule
{
    /// <summary>Cloud Code entry points. Module name: GuardianModule.</summary>
    public sealed class GuardianFunctions
    {
        /// <summary>Name of the Gemini API key in the UGS Secret Manager (preferred since 2026-11-28).</summary>
        public const string GeminiKeySecret = "GOOGLE_API_KEY";

        /// <summary>Optional secret naming the Gemini model; <see cref="GeminiGuardianModel.DefaultModel"/> when absent.</summary>
        public const string GeminiModelSecret = "COURSE_MODEL";

        /// <summary>Name of the Anthropic API key in the UGS Secret Manager (the alternative model).</summary>
        public const string ApiKeySecret = "ANTHROPIC_API_KEY";

        // Module state may not persist, but reusing one model (and its HTTP client) per key while it does is cheaper.
        static readonly ConcurrentDictionary<string, IGuardianModel> Models = new ConcurrentDictionary<string, IGuardianModel>();

        readonly ILogger<GuardianFunctions> _logger;

        public GuardianFunctions(ILogger<GuardianFunctions> logger) => _logger = logger;

        /// <summary>
        /// Called by the game before each attempt. The client sends only artifact ids, the Guardian, and the
        /// failed attempts on it since the last win;
        /// stats are recomputed here from content so the client cannot send its own numbers.
        /// </summary>
        [CloudCodeFunction("ConfigureGuardian")]
        public async Task<GuardianDecision> ConfigureGuardian(
            IExecutionContext context,
            ISecretClient secrets,
            string[] equippedArtifactIds,
            int attemptsOnThisGuardian,
            bool adaptive,
            string guardianId = null,
            string[] skillIds = null,
            string passiveSkill = null)
        {
            var model = adaptive ? await ResolveModelAsync(context, secrets) : null;
            var decision = await GuardianService.DecideOrUnavailableAsync(model, equippedArtifactIds, attemptsOnThisGuardian, adaptive, guardianId, skillIds, passiveSkill);

            _logger.LogInformation(
                "guardian_trace player={Player} guardian={Guardian} adaptive={Adaptive} gear={Gear} attempts={Attempts} eased={Eased} snapshot={Hash} " +
                "proposed={Proposed} used={Tier}/{Strategy}/{Skills} fallback={Fallback} reason={Reason} " +
                "latency_ms={Latency} in={In} out={Out} stop={Stop}",
                context.PlayerId, decision.GuardianId, decision.Adaptive, decision.GearScore, decision.AttemptsOnThisGuardian, decision.Eased, decision.SnapshotHash,
                decision.ProposedSetup, decision.StatTier, decision.StrategyId, string.Join(",", decision.SkillIds),
                decision.UsedFallback, decision.FallbackReason, decision.LatencyMs, decision.InputTokens, decision.OutputTokens,
                decision.StopReason);

            return decision;
        }

        /// <summary>Gemini when a GOOGLE_API_KEY secret exists, else Claude with ANTHROPIC_API_KEY, else null (default Guardian).</summary>
        async Task<IGuardianModel> ResolveModelAsync(IExecutionContext context, ISecretClient secrets)
        {
            var googleKey = await TryGetSecretAsync(context, secrets, GeminiKeySecret);
            if (!string.IsNullOrWhiteSpace(googleKey))
            {
                var modelName = await TryGetSecretAsync(context, secrets, GeminiModelSecret);
                if (string.IsNullOrWhiteSpace(modelName)) modelName = GeminiGuardianModel.DefaultModel;
                return Models.GetOrAdd("gemini|" + modelName.Trim() + "|" + googleKey, _ => new GeminiGuardianModel(googleKey, modelName));
            }

            var anthropicKey = await TryGetSecretAsync(context, secrets, ApiKeySecret);
            if (!string.IsNullOrWhiteSpace(anthropicKey))
                return Models.GetOrAdd("claude|" + anthropicKey, _ => new ClaudeGuardianModel(anthropicKey));

            _logger.LogWarning("No Guardian API key secret ({Gemini} or {Claude}); using the default Guardian.", GeminiKeySecret, ApiKeySecret);
            return null;
        }

        static async Task<string> TryGetSecretAsync(IExecutionContext context, ISecretClient secrets, string name)
        {
            try
            {
                return (await secrets.GetSecret(context, name))?.Value;
            }
            catch (System.Exception)
            {
                return null;  // missing secret: try the next option (never log the value)
            }
        }
    }

    public sealed class ModuleSetup : ICloudCodeSetup
    {
        public void Setup(ICloudCodeConfig config)
        {
            config.AddSecretClient();
        }
    }
}
