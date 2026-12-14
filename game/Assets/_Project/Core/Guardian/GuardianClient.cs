using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Guardian
{
    /// <summary>What the client sends before an attempt: artifact ids, the Guardian, and failed attempts on it.</summary>
    public sealed class GuardianCall
    {
        public string GuardianId { get; }
        public string[] EquippedArtifactIds { get; }
        public int AttemptsOnThisGuardian { get; }
        public bool Adaptive { get; }
        /// <summary>
        /// The skills on her buttons for this fight (ability names and artifact ids, as Progress.SkillKeys gives them),
        /// or null for the default layout; and her passive skill's name, or null. Sent since 2026-12-06 so the agent
        /// sees how she means to fight, not only what she wears.
        /// </summary>
        public string[] SkillIds { get; }
        public string PassiveSkill { get; }

        public GuardianCall(string guardianId, IEnumerable<string> equippedArtifactIds, int attemptsOnThisGuardian, bool adaptive,
            IEnumerable<string> skillIds = null, string passiveSkill = null)
        {
            SkillIds = skillIds?.Where(id => !string.IsNullOrEmpty(id)).ToArray();
            PassiveSkill = passiveSkill;
            GuardianId = guardianId ?? throw new ArgumentNullException(nameof(guardianId));
            EquippedArtifactIds = (equippedArtifactIds ?? Enumerable.Empty<string>()).ToArray();
            AttemptsOnThisGuardian = attemptsOnThisGuardian;
            Adaptive = adaptive;
        }
    }

    /// <summary>The server behind the Guardian (the Cloud Code module in the game). Throws on service errors.</summary>
    public interface IGuardianBackend
    {
        Task<GuardianDecision> ConfigureAsync(GuardianCall call, CancellationToken cancellationToken);
    }

    /// <summary>Where the fight's setup came from.</summary>
    public enum SetupSource
    {
        /// <summary>The scripted default, chosen without calling the server.</summary>
        Scripted,
        /// <summary>The server's answer (the model's setup, or the server's own fallback).</summary>
        Server,
        /// <summary>The client's local default, because the server failed, was late, or answered out of range.</summary>
        LocalFallback,
    }

    /// <summary>The setup one attempt fights, and what the HUD and trace need about it.</summary>
    public sealed class FightSetup
    {
        public GuardianSetup Setup { get; }
        public SetupSource Source { get; }
        /// <summary>The server's or the client's fallback reason; None when the model's setup is used.</summary>
        public string FallbackReason { get; }
        /// <summary>The Guardian's line at fight start, or null.</summary>
        public string Announcement { get; }
        public bool Eased { get; }
        public long LatencyMs { get; }

        public FightSetup(GuardianSetup setup, SetupSource source, string fallbackReason, string announcement, bool eased, long latencyMs)
        {
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            Source = source;
            FallbackReason = fallbackReason ?? nameof(Guardian.FallbackReason.None);
            Announcement = announcement;
            Eased = eased;
            LatencyMs = latencyMs;
        }
    }

    /// <summary>
    /// Client side of the Guardian call (Configuration Document 2.5, 2.8): one call before each attempt, a 3.5 s client
    /// timeout (the server's 3 s model deadline plus the round trip), no retries, and the local fallback Guardian
    /// (PrototypeContent.FallbackSetupFor: the tier of her gear score) on any failure. After the service is unavailable once, the session is
    /// flagged and later attempts use the fallback without calling it.
    /// </summary>
    public sealed class GuardianClient
    {
        public static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(3.5);

        readonly IGuardianBackend _backend;
        readonly TimeSpan _timeout;

        /// <param name="backend">The server, or null when it is not set up (every attempt uses the local default).</param>
        public GuardianClient(IGuardianBackend backend, TimeSpan? timeout = null)
        {
            _backend = backend;
            _timeout = timeout ?? ClientTimeout;
        }

        /// <summary>The service failed this session; every later attempt uses the default Guardian (Configuration Document 2.8).</summary>
        public bool SessionFlagged { get; private set; }

        public async Task<FightSetup> ConfigureAsync(GuardianCall call)
        {
            if (call == null) throw new ArgumentNullException(nameof(call));
            if (!call.Adaptive) return Scripted(call.GuardianId);
            if (_backend == null || SessionFlagged) return Local(call, FallbackReason.ServiceUnavailable, 0);

            var started = DateTime.UtcNow;
            GuardianDecision decision;
            using (var cts = new CancellationTokenSource())
            {
                try
                {
                    var request = _backend.ConfigureAsync(call, cts.Token);
                    if (await Task.WhenAny(request, Task.Delay(_timeout)).ConfigureAwait(false) != request)
                    {
                        cts.Cancel();
                        Observe(request);
                        return Local(call, FallbackReason.Timeout, Elapsed(started));
                    }
                    decision = await request.ConfigureAwait(false);
                }
                catch (Exception)
                {
                    SessionFlagged = true;
                    return Local(call, FallbackReason.ServiceUnavailable, Elapsed(started));
                }
            }

            var latency = Elapsed(started);
            if (decision == null) return Local(call, FallbackReason.Malformed, latency);
            if (decision.FallbackReason == nameof(FallbackReason.ServiceUnavailable)) SessionFlagged = true;

            // The server's own fallback is the fallback Guardian; use this client's copy of it.
            if (decision.UsedFallback)
                return new FightSetup(Fallback(call), SetupSource.Server, decision.FallbackReason, null, false, latency);

            // The server validated the model's setup already; check it again against the content this client ships with.
            var eased = PrototypeContent.IsEased(call.GuardianId, call.AttemptsOnThisGuardian);
            var space = PrototypeContent.AllowedSpaceFor(PrototypeContent.Build(call.EquippedArtifactIds).GearScore, eased, PrototypeContent.GuardianById(call.GuardianId));
            var setup = decision.ToSetup();
            var reason = GuardianSetupValidator.Check(setup, TimeSpan.Zero, space);
            if (reason != FallbackReason.None) return Local(call, reason, latency);

            return new FightSetup(setup, SetupSource.Server, nameof(FallbackReason.None), decision.Announcement, decision.Eased, latency);
        }

        // The Guardian's own scripted setup (PrototypeContent.DefaultSetupFor): its creature type's first three skills.
        static FightSetup Scripted(string guardianId) =>
            new FightSetup(PrototypeContent.DefaultSetupFor(guardianId), SetupSource.Scripted, nameof(FallbackReason.None), null, false, 0);

        static FightSetup Local(GuardianCall call, FallbackReason reason, long latencyMs) =>
            new FightSetup(Fallback(call), SetupSource.LocalFallback, reason.ToString(), null, false, latencyMs);

        // The fallback Guardian for this challenger: the tier of her gear score (one lower when eased), from this client's content.
        static GuardianSetup Fallback(GuardianCall call) =>
            PrototypeContent.FallbackSetupFor(call.GuardianId, PrototypeContent.Build(call.EquippedArtifactIds).GearScore,
                PrototypeContent.IsEased(call.GuardianId, call.AttemptsOnThisGuardian));

        static long Elapsed(DateTime started) => (long)(DateTime.UtcNow - started).TotalMilliseconds;

        /// <summary>A request abandoned at the timeout may still fail later; observe it so the error is not unobserved.</summary>
        static void Observe(Task task) => task.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
    }
}
