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
  dotnet run --project tools/LiveEval -- eval --trials N --budget-usd X [--out docs/live-eval] [--thinking budget0|minimal|omit] [--offline]
  dotnet run --project tools/LiveEval -- serve [--port 8787] [--thinking budget0|minimal|omit]

Reads GOOGLE_API_KEY and COURSE_MODEL (default " + GeminiGuardianModel.DefaultModel + @") from the environment,
or from KEY=VALUE lines in a .env file at the repository root. The key is never printed.
--offline (eval only) uses a stub model instead of Gemini, to check the harness without spending anything.";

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

    /// <summary>GOOGLE_API_KEY and COURSE_MODEL from the environment, filled in from the repo-root .env when missing.</summary>
    sealed class Settings
    {
        public string GoogleApiKey { get; private set; }
        public string Model { get; private set; }
        public string KeySource { get; private set; }

        public static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (var d = dir; d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")))
                    return d.FullName;
            return dir.FullName;
        }

        public static Settings Load(string root)
        {
            var file = ReadDotEnv(Path.Combine(root, ".env"));
            string Get(string name, out string source)
            {
                var env = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(env)) { source = "environment"; return env.Trim(); }
                if (file.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v)) { source = ".env"; return v.Trim(); }
                source = null;
                return null;
            }

            var key = Get("GOOGLE_API_KEY", out var keySource);
            var model = Get("COURSE_MODEL", out _);
            return new Settings
            {
                GoogleApiKey = key,
                KeySource = keySource,
                Model = string.IsNullOrWhiteSpace(model) ? GeminiGuardianModel.DefaultModel : model,
            };
        }

        /// <summary>KEY=VALUE lines; blank lines and # comments skipped; optional surrounding quotes and "export " removed.</summary>
        static Dictionary<string, string> ReadDotEnv(string path)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!File.Exists(path)) return values;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                if (line.StartsWith("export ", StringComparison.Ordinal)) line = line.Substring(7).TrimStart();
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var value = line.Substring(eq + 1).Trim();
                if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[value.Length - 1] == value[0])
                    value = value.Substring(1, value.Length - 2);
                values[line.Substring(0, eq).Trim()] = value;
            }
            return values;
        }

        /// <summary>The Gemini model, or null without a key.</summary>
        public IGuardianModel CreateModel(GeminiThinking thinking) =>
            string.IsNullOrWhiteSpace(GoogleApiKey) ? null : new GeminiGuardianModel(GoogleApiKey, Model, thinking);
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

    /// <summary>Stands in for Gemini with --offline: always proposes a fixed in-range setup. Never calls the network.</summary>
    sealed class OfflineStubModel : IGuardianModel
    {
        public string ModelId => "offline-stub";

        public Task<ModelAnswer> ProposeAsync(GuardianRequest request, CancellationToken cancellationToken)
        {
            var tiers = new List<string>(request.Space.StatTiers);
            tiers.Sort(StringComparer.Ordinal);
            var skills = new List<string>(request.Space.SkillPool);
            skills.Sort(StringComparer.Ordinal);
            var count = Math.Min(Math.Max(request.Space.MinSkills, 1), Math.Min(request.Space.MaxSkills, skills.Count));
            var strategies = new List<string>(request.Space.Strategies);
            strategies.Sort(StringComparer.Ordinal);
            return Task.FromResult(new ModelAnswer
            {
                Proposal = new GuardianSetup(tiers[tiers.Count / 2], skills.GetRange(0, count), strategies[0]),
                InputTokens = request.SystemPrompt.Length / 4 + request.UserMessage.Length / 4,
                OutputTokens = 30,
                StopReason = "STUB",
            });
        }
    }
}
