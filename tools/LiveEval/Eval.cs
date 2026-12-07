using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using GuardianModule;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace LiveEval
{
    /// <summary>
    /// Live adaptive decisions through the real GuardianService over a fixed matrix (build x attempts x Guardian),
    /// stopping before the estimated spend would pass the budget. One JSON line per trial plus a markdown summary.
    /// </summary>
    static class Eval
    {
        // Rates and the worst-case charge for calls without usage live in GuardianModule.CostEstimate (an ESTIMATE).

        sealed class BuildCase
        {
            public string Name;
            public string[] Artifacts;
            /// <summary>The skills on her buttons (null: the default layout, with Ultimate Slash) and her passive skill (null: none).</summary>
            public string[] Skills;
            public string Passive;
        }

        static readonly string[] MeleeSkills = { "DoubleStrike", "Evade", "Lunge", "UltimateSlash", "LightningBolt", "FireBolt", "ManaBolt", "FrostField" };
        static readonly string[] CasterSkills = { "DoubleStrike", "Evade", "Lunge", "Meteor", "LightningBolt", "FireBolt", "ManaBolt", "FrostField" };

        static readonly BuildCase[] Builds =
        {
            new BuildCase { Name = "starter", Artifacts = new string[0] },
            new BuildCase { Name = "geared", Artifacts = new[] { "wreath_of_alma_mater", "columbia_lions_fang", "columbia_blue_robe" } },
            new BuildCase { Name = "bookstore", Artifacts = new[] { "columbia_blue_mortarboard", "columbia_blue_robe" } },
            new BuildCase { Name = "mythic", Artifacts = new[] { "columbia_lions_pelt", "staff_of_alma_mater" } },
            // Pairs at one tier each, alike in strength and unlike in how they fight (2026-12-06, the student: does the agent
            // answer a ranged build differently from a melee one?). T2: gear score 5 and 4. T3: 8 and 9.
            new BuildCase { Name = "melee_t2", Artifacts = new[] { "columbia_lions_fang", "columbia_blue_robe" }, Skills = MeleeSkills, Passive = "Momentum" },
            new BuildCase { Name = "ranged_t2", Artifacts = new[] { "staff_of_alma_mater" }, Skills = CasterSkills, Passive = "Meditation" },
            new BuildCase { Name = "melee_t3", Artifacts = new[] { "sage_sword", "columbia_lions_pelt" }, Skills = MeleeSkills, Passive = "Momentum" },
            new BuildCase { Name = "ranged_t3", Artifacts = new[] { "staff_of_alma_mater", "wreath_of_alma_mater", "columbia_blue_robe" }, Skills = CasterSkills, Passive = "Meditation" },
            // One who mixes blade and spell, at T2 (gear score 5): the Fang and the Robe as melee_t2, with Mana Vamp.
            new BuildCase { Name = "mixed_t2", Artifacts = new[] { "columbia_lions_fang", "columbia_blue_robe" }, Skills = MeleeSkills, Passive = "ManaVamp" },
        };

        static readonly int[] Attempts = { 0, 2, 5 };
        static readonly string[] Guardians = { "alma_mater", "columbia_lion", "book_keeper" };

        sealed class TrialRecord
        {
            public int Trial { get; set; }
            public string Timestamp { get; set; }
            public string Model { get; set; }
            public string Provider { get; set; }
            public string Thinking { get; set; }
            public bool Offline { get; set; }
            public string Build { get; set; }
            public string[] EquippedArtifactIds { get; set; }
            public long WallMs { get; set; }
            public double EstimatedCostUsd { get; set; }
            /// <summary>True when the call reported no usage (timeout or error) and was charged the worst case.</summary>
            public bool CostIsWorstCase { get; set; }
            public GuardianDecision Decision { get; set; }
        }

        public static async Task<int> RunAsync(Dictionary<string, string> options, Settings settings, string root, GeminiThinking thinking)
        {
            if (!Program.TryInt(options, "trials", 0, out var trials)) return 2;
            if (trials <= 0)
            {
                Console.Error.WriteLine("--trials N is required.");
                return 2;
            }
            if (!options.TryGetValue("budget-usd", out var budgetText)
                || !double.TryParse(budgetText, NumberStyles.Float, CultureInfo.InvariantCulture, out var budget) || budget <= 0)
            {
                Console.Error.WriteLine("--budget-usd X is required (a positive number of US dollars; spend is an estimate).");
                return 2;
            }

            var offline = options.TryGetValue("offline", out var offlineMode);
            if (offline && offlineMode != "true" && offlineMode != "timeout")
            {
                Console.Error.WriteLine("--offline takes no value, or 'timeout' for a stub that never answers.");
                return 2;
            }
            IGuardianModel model;
            string provider;
            if (offline)
            {
                model = new OfflineStubModel(hang: offlineMode == "timeout");
                provider = "offline";
            }
            else
            {
                model = await settings.CreateModelAsync(thinking);
                if (model == null)
                {
                    Console.Error.WriteLine($"No credential: {settings.CredentialProblem} Nothing was called.");
                    return 2;
                }
                provider = settings.Provider;
            }

            var outDir = options.TryGetValue("out", out var o) ? o : Path.Combine("docs", "live-eval");
            if (!Path.IsPathRooted(outDir)) outDir = Path.Combine(root, outDir);
            Directory.CreateDirectory(outDir);
            var started = DateTime.UtcNow;
            var stamp = started.ToString("yyyy-MM-dd'_'HHmmss'Z'", CultureInfo.InvariantCulture);
            var tracePath = Path.Combine(outDir, $"trials-{stamp}.jsonl");
            var summaryPath = Path.Combine(outDir, $"summary-{stamp}.md");

            Console.WriteLine($"Model {model.ModelId} via {provider}{(offline ? " (OFFLINE STUB, no API calls)" : $", {settings.CredentialSource}")}, thinking {thinking}");
            Console.WriteLine($"Up to {trials} trials, budget ${budget:0.####} (estimated). Writing {tracePath}");

            var records = new List<TrialRecord>();
            var spent = 0.0;
            long lastInput = CostEstimate.AssumedInputTokens;
            string stopNote = null;
            var cells = (from b in Builds from a in Attempts from g in Guardians select (b, a, g)).ToArray();
            var json = new JsonSerializerOptions { WriteIndented = false };

            using (var writer = new StreamWriter(tracePath, append: false, new UTF8Encoding(false)))
            {
                for (var i = 0; i < trials; i++)
                {
                    var next = CostEstimate.WorstCaseCall(Math.Max(lastInput, CostEstimate.AssumedInputTokens));
                    if (spent + next > budget)
                    {
                        stopNote = $"Stopped after {i} of {trials} trials: the next call (up to ${next:0.000000} estimated) would pass the ${budget:0.####} budget.";
                        Console.WriteLine(stopNote);
                        break;
                    }

                    var (build, attempts, guardian) = cells[i % cells.Length];
                    var timer = Stopwatch.StartNew();
                    var decision = await new GuardianService(model).DecideAsync(build.Artifacts, attempts, adaptive: true, guardian, build.Skills, build.Passive);
                    timer.Stop();

                    // A call without usage (timeout, error) is charged the worst case, so the budget holds (BUG-QA-01).
                    var cost = CostEstimate.ForDecision(decision, Math.Max(lastInput, CostEstimate.AssumedInputTokens));
                    spent += cost;
                    if (decision.InputTokens > 0) lastInput = decision.InputTokens;

                    var record = new TrialRecord
                    {
                        Trial = i + 1,
                        Timestamp = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                        Model = model.ModelId,
                        Provider = provider,
                        Thinking = thinking.ToString(),
                        Offline = offline,
                        Build = build.Name,
                        EquippedArtifactIds = build.Artifacts,
                        WallMs = timer.ElapsedMilliseconds,
                        EstimatedCostUsd = Math.Round(cost, 8),
                        CostIsWorstCase = decision.Model != null && decision.InputTokens == 0,
                        Decision = decision,
                    };
                    records.Add(record);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(record, json));
                    await writer.FlushAsync();
                    Console.WriteLine($"[{i + 1}/{trials}] {build.Name,-9} attempts={attempts} {guardian,-13} " +
                                      $"{(decision.UsedFallback ? "FALLBACK " + decision.FallbackReason : "valid")} " +
                                      $"{decision.StatTier}/{decision.StrategyId}/{string.Join(",", decision.SkillIds)} " +
                                      $"{decision.LatencyMs} ms in={decision.InputTokens} out={decision.OutputTokens} ${cost:0.000000}");
                }
            }

            var baseline = await new GuardianService(null).DecideAsync(Array.Empty<string>(), 0, adaptive: false);
            File.WriteAllText(summaryPath, Summary(records, model.ModelId, provider, thinking, offline, trials, budget, spent, stopNote,
                baseline, started, Path.GetFileName(tracePath)), new UTF8Encoding(false));
            Console.WriteLine($"Estimated spend ${spent:0.000000}. Summary: {summaryPath}");
            return 0;
        }

        static string Summary(List<TrialRecord> records, string modelId, string provider, GeminiThinking thinking, bool offline, int requested,
            double budget, double spent, string stopNote, GuardianDecision baseline, DateTime started, string traceFile)
        {
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            sb.AppendLine($"# Guardian live evaluation, {started.ToString("yyyy-MM-dd HH:mm 'UTC'", inv)}");
            sb.AppendLine();
            if (offline)
            {
                sb.AppendLine("> **OFFLINE STUB RUN.** No model was called; this checks the harness only and says nothing about Gemini. Costs are what the stub's token counts would cost.");
                sb.AppendLine();
            }
            sb.AppendLine($"- Model: `{modelId}` via `{provider}`, thinking `{thinking}`, max output {GeminiGuardianModel.MaxOutputTokens} tokens, no retries, 3 s deadline");
            sb.AppendLine($"- Trials: {records.Count} run of {requested} requested; budget ${budget.ToString("0.####", inv)} (estimated)");
            if (stopNote != null) sb.AppendLine($"- {stopNote}");
            sb.AppendLine($"- Matrix: builds {string.Join(", ", Builds.Select(b => $"`{b.Name}`"))} x attempts {string.Join(", ", Attempts)} x Guardians {string.Join(", ", Guardians.Select(g => $"`{g}`"))}, cycled in order");
            sb.AppendLine($"- Per-trial records: `{traceFile}`");
            sb.AppendLine();

            var valid = records.Count(r => !r.Decision.UsedFallback);
            sb.AppendLine("## Validity");
            sb.AppendLine();
            sb.AppendLine("| Outcome | Trials |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| Valid (model's setup used) | {valid} |");
            foreach (var g in records.Where(r => r.Decision.UsedFallback).GroupBy(r => r.Decision.FallbackReason).OrderBy(g => g.Key))
                sb.AppendLine($"| Fallback: {g.Key} | {g.Count()} |");
            var stops = records.GroupBy(r => r.Decision.StopReason ?? "(none)").Select(g => $"`{g.Key}` x{g.Count()}");
            sb.AppendLine();
            sb.AppendLine($"Stop reasons: {string.Join(", ", stops)}");
            sb.AppendLine();

            var latencies = records.Select(r => r.Decision.LatencyMs).OrderBy(x => x).ToArray();
            sb.AppendLine("## Latency, tokens, cost");
            sb.AppendLine();
            if (latencies.Length > 0)
            {
                sb.AppendLine($"- Latency (service, ms): p50 {Percentile(latencies, 0.50)}, p95 {Percentile(latencies, 0.95)}, max {latencies[^1]}; over the 3 s deadline: {latencies.Count(l => l > 3000)}");
                sb.AppendLine($"- Input tokens: total {records.Sum(r => r.Decision.InputTokens)}, mean {records.Average(r => (double)r.Decision.InputTokens).ToString("0", inv)}");
                sb.AppendLine($"- Output tokens (incl. thinking): total {records.Sum(r => r.Decision.OutputTokens)}, mean {records.Average(r => (double)r.Decision.OutputTokens).ToString("0.0", inv)}, max {records.Max(r => r.Decision.OutputTokens)}");
            }
            sb.AppendLine($"- Estimated cost: ${spent.ToString("0.000000", inv)} total, ${(records.Count == 0 ? 0 : spent / records.Count).ToString("0.0000000", inv)} per call ({CostEstimate.RatesNote})");
            var worst = records.Count(r => r.CostIsWorstCase);
            if (worst > 0)
                sb.AppendLine($"- {worst} call(s) reported no usage (timeout or error) and were charged the worst case (prompt + {GeminiGuardianModel.MaxOutputTokens} output tokens)");
            sb.AppendLine();

            sb.AppendLine("## Setups chosen per build");
            sb.AppendLine();
            sb.AppendLine($"Scripted baseline (every build, every attempt): `{Setup(baseline)}`");
            sb.AppendLine();
            sb.AppendLine("| Build | Gear score | Tier (set by the engine) | Setup used | Count | Of which fallback |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var build in Builds)
            {
                var rows = records.Where(r => r.Build == build.Name).ToList();
                if (rows.Count == 0) continue;
                var gear = PrototypeContent.Build(build.Artifacts).GearScore;
                var tiers = string.Join(",", PrototypeContent.AllowedSpaceFor(gear).StatTiers.OrderBy(t => t, StringComparer.Ordinal));
                foreach (var g in rows.GroupBy(r => Setup(r.Decision)).OrderByDescending(g => g.Count()))
                    sb.AppendLine($"| `{build.Name}` | {gear} | {tiers} | `{g.Key}` | {g.Count()} | {g.Count(r => r.Decision.UsedFallback)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## Setups chosen per Guardian and attempt (valid answers only)");
            sb.AppendLine();
            sb.AppendLine("| Build | Guardian | Attempts | Setups |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var g in records.Where(r => !r.Decision.UsedFallback)
                         .GroupBy(r => (r.Build, r.Decision.GuardianId, r.Decision.AttemptsOnThisGuardian))
                         .OrderBy(g => Array.FindIndex(Builds, b => b.Name == g.Key.Build)).ThenBy(g => g.Key.GuardianId).ThenBy(g => g.Key.AttemptsOnThisGuardian))
                sb.AppendLine($"| `{g.Key.Build}` | {g.Key.GuardianId} | {g.Key.AttemptsOnThisGuardian} | {string.Join("; ", g.Select(r => $"`{Setup(r.Decision)}`"))} |");
            sb.AppendLine();
            sb.AppendLine("Fallback trials fight the scripted baseline's setup. Rates and therefore costs are estimates; latencies are one machine on one day.");
            return sb.ToString();
        }

        static string Setup(GuardianDecision d) => $"{d.StatTier} / {d.StrategyId} / {string.Join(",", d.SkillIds ?? Array.Empty<string>())}";

        /// <summary>Nearest-rank percentile of a sorted array.</summary>
        static long Percentile(long[] sorted, double p)
        {
            var rank = (int)Math.Ceiling(p * sorted.Length);
            return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
        }
    }
}
