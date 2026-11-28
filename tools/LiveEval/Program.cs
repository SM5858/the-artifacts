using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GuardianModule;
using TheArtifacts.Core.Guardian;

namespace LiveEval
{
    /// <summary>
    /// <c>eval</c>: bounded live trials of the adaptive Guardian (Configuration Document 2.9).
    /// <c>serve</c>: a localhost stand-in for the ConfigureGuardian Cloud Code function.
    /// Both read GOOGLE_API_KEY and COURSE_MODEL from the environment or a git-ignored .env at the repo root.
    /// </summary>
    static class Program
    {
        const string Usage = @"Usage:
  dotnet run --project tools/LiveEval -- eval --trials N --budget-usd X [--out docs/live-eval] [--thinking budget0|minimal|omit] [--offline [timeout]]
  dotnet run --project tools/LiveEval -- serve [--port 8787] [--thinking budget0|minimal|omit]

Credentials, from the environment or KEY=VALUE lines in a .env file at the repository root:
  Vertex AI   GOOGLE_CLOUD_PROJECT (selects Vertex), GOOGLE_CLOUD_LOCATION (default global); token from
              `gcloud auth print-access-token` (run `gcloud auth login` first)
  Gemini API  GOOGLE_API_KEY (used when GOOGLE_CLOUD_PROJECT is not set)
  Both        COURSE_MODEL (default " + GeminiGuardianModel.DefaultModel + @")
Keys and tokens are never printed.
--offline (eval only) uses a stub model instead of Gemini, to check the harness without spending anything;
--offline timeout uses a stub that never answers, to check that timed-out calls still count toward the budget.";

        static async Task<int> Main(string[] args)
        {
            if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
            {
                Console.WriteLine(Usage);
                return args.Length == 0 ? 2 : 0;
            }

            Dictionary<string, string> options;
            try
            {
                options = ParseOptions(args, 1);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Usage);
                return 2;
            }

            var root = Settings.FindRepoRoot();
            var settings = Settings.Load(root);
            if (!TryThinking(options, out var thinking)) return 2;

            switch (args[0])
            {
                case "eval":
                    return await Eval.RunAsync(options, settings, root, thinking);
                case "serve":
                    return await Serve.RunAsync(options, settings, thinking);
                default:
                    Console.Error.WriteLine($"Unknown command '{args[0]}'.");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        static bool TryThinking(Dictionary<string, string> options, out GeminiThinking thinking)
        {
            thinking = GeminiThinking.BudgetZero;
            if (!options.TryGetValue("thinking", out var value)) return true;
            switch (value)
            {
                case "budget0": thinking = GeminiThinking.BudgetZero; return true;
                case "minimal": thinking = GeminiThinking.Minimal; return true;
                case "omit": thinking = GeminiThinking.Omit; return true;
                default:
                    Console.Error.WriteLine("--thinking must be budget0, minimal, or omit.");
                    return false;
            }
        }

        /// <summary><c>--name value</c> pairs; a flag with no value (or followed by another flag) is "true".</summary>
        static Dictionary<string, string> ParseOptions(string[] args, int start)
        {
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = start; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"Unexpected argument '{args[i]}'.");
                var name = args[i].Substring(2);
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) options[name] = args[++i];
                else options[name] = "true";
            }
            return options;
        }

        public static bool TryInt(Dictionary<string, string> options, string name, int fallback, out int value)
        {
            value = fallback;
            if (!options.TryGetValue(name, out var text)) return true;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0) return true;
            Console.Error.WriteLine($"--{name} must be a positive integer.");
            return false;
        }
    }

    /// <summary>The trace line GuardianFunctions logs, in the same field order.</summary>
    static class Trace
    {
        public static string Line(GuardianDecision d, string player) =>
            $"guardian_trace player={player} guardian={d.GuardianId} adaptive={d.Adaptive} gear={d.GearScore} " +
            $"attempts={d.AttemptsOnThisGuardian} eased={d.Eased} snapshot={d.SnapshotHash} proposed={d.ProposedSetup} " +
            $"used={d.StatTier}/{d.StrategyId}/{string.Join(",", d.SkillIds ?? Array.Empty<string>())} " +
            $"fallback={d.UsedFallback} reason={d.FallbackReason} latency_ms={d.LatencyMs} in={d.InputTokens} " +
            $"out={d.OutputTokens} stop={d.StopReason}";
    }

    /// <summary>
    /// Stands in for Gemini with --offline: proposes a fixed in-range setup, or with <c>--offline timeout</c> never
    /// answers (until the service's 3 s deadline cancels it). Never calls the network.
    /// </summary>
    sealed class OfflineStubModel : IGuardianModel
    {
        readonly bool _hang;

        public OfflineStubModel(bool hang = false) => _hang = hang;

        public string ModelId => _hang ? "offline-stub-timeout" : "offline-stub";

        public async Task<ModelAnswer> ProposeAsync(GuardianRequest request, CancellationToken cancellationToken)
        {
            if (_hang) await Task.Delay(Timeout.Infinite, cancellationToken);

            var tiers = new List<string>(request.Space.StatTiers);
            tiers.Sort(StringComparer.Ordinal);
            var skills = new List<string>(request.Space.SkillPool);
            skills.Sort(StringComparer.Ordinal);
            var count = Math.Min(Math.Max(request.Space.MinSkills, 1), Math.Min(request.Space.MaxSkills, skills.Count));
            var strategies = new List<string>(request.Space.Strategies);
            strategies.Sort(StringComparer.Ordinal);
            return new ModelAnswer
            {
                Proposal = new GuardianSetup(tiers[tiers.Count / 2], skills.GetRange(0, count), strategies[0]),
                InputTokens = request.SystemPrompt.Length / 4 + request.UserMessage.Length / 4,
                OutputTokens = 30,
                StopReason = "STUB",
            };
        }
    }
}
