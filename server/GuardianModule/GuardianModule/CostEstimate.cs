using TheArtifacts.Core.Guardian;

namespace GuardianModule
{
    /// <summary>
    /// Estimated spend of one Guardian decision at the Gemini rates (Configuration Document 2.7). The rates are an
    /// ESTIMATE (third-party directories, 2026-10-26; not confirmed on Google's pricing page).
    /// </summary>
    public static class CostEstimate
    {
        public const double InputUsdPerMillion = 0.30;
        public const double OutputUsdPerMillion = 2.50;
        public const string RatesNote = "estimate: $0.30 / $2.50 per 1M input / output tokens (gemini-3.5-flash-lite, third-party directories 2026-10-26, not confirmed on Google's pricing page)";

        /// <summary>Assumed prompt size before a call has measured one (the 2,500-token input cap in 2.7).</summary>
        public const long AssumedInputTokens = 2500;

        public static double Usd(long inputTokens, long outputTokens) =>
            inputTokens * InputUsdPerMillion / 1_000_000.0 + outputTokens * OutputUsdPerMillion / 1_000_000.0;

        /// <summary>The most one call can cost: the prompt plus the full output cap.</summary>
        public static double WorstCaseCall(long promptTokens) => Usd(promptTokens, GeminiGuardianModel.MaxOutputTokens);

        /// <summary>
        /// What a decision counts toward a budget. No model call (scripted or no credential) costs nothing. A call with
        /// usage reported costs its tokens. A call without usage (timed out, failed, or abandoned; Google may still bill
        /// it) is charged the worst case, so a budget holds even if every call times out.
        /// </summary>
        public static double ForDecision(GuardianDecision decision, long promptTokens)
        {
            if (decision == null || decision.Model == null) return 0;
            if (decision.InputTokens > 0) return Usd(decision.InputTokens, decision.OutputTokens);
            return WorstCaseCall(promptTokens > 0 ? promptTokens : AssumedInputTokens);
        }
    }
}
