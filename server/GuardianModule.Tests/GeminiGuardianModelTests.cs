using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;
using TheArtifacts.LocalServer;

namespace GuardianModule.Tests
{
    /// <summary>Answers every request with a fixed status and body and records what was sent. No network.</summary>
    sealed class StubHandler : HttpMessageHandler
    {
        readonly HttpStatusCode _status;
        readonly string _body;
        public HttpRequestMessage LastRequest;
        public string LastBody;
        public int Calls;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            LastRequest = request;
            LastBody = request.Content == null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        }
    }

    public class GeminiGuardianModelTests
    {
        const string FakeKey = "test-key-not-real";

        static string FunctionCallResponse(string args) => @"{
          ""candidates"": [{
            ""content"": { ""role"": ""model"", ""parts"": [{ ""functionCall"": { ""name"": ""configure_guardian"", ""args"": " + args + @" } }] },
            ""finishReason"": ""STOP""
          }],
          ""usageMetadata"": { ""promptTokenCount"": 1234, ""candidatesTokenCount"": 21, ""thoughtsTokenCount"": 4, ""totalTokenCount"": 1259 },
          ""modelVersion"": ""gemini-3.5-flash-lite""
        }";

        static (GeminiGuardianModel model, StubHandler handler) Model(HttpStatusCode status, string body)
        {
            var handler = new StubHandler(status, body);
            return (new GeminiGuardianModel(FakeKey, null, GeminiThinking.BudgetZero, new HttpClient(handler)), handler);
        }

        static GuardianRequest StarterRequest()
        {
            var build = PrototypeContent.Build(Array.Empty<string>());
            return GuardianRequest.Build(GuardianRequest.Snapshot(build, false), PrototypeContent.AllowedSpaceFor(build.GearScore));
        }

        [Test]
        public async Task ValidFunctionCall_IsUsed_WithTokensFromUsageMetadata()
        {
            var (model, handler) = Model(HttpStatusCode.OK,
                FunctionCallResponse(@"{""skill_ids"":[""maul"",""cleave"",""charge"",""shrapnel""],""strategy_id"":""reactive""}"));

            var d = await new GuardianService(model).DecideAsync(new string[0], 2, adaptive: true);

            Assert.That(handler.Calls, Is.EqualTo(1), "one call, no retries");
            Assert.That(d.UsedFallback, Is.False);
            Assert.That((d.StatTier, d.StrategyId), Is.EqualTo(("T1", "reactive")));
            Assert.That(d.SkillIds, Is.EqualTo(new[] { "maul", "cleave", "charge", "shrapnel" }));
            Assert.That(d.InputTokens, Is.EqualTo(1234));
            Assert.That(d.OutputTokens, Is.EqualTo(25), "thinking tokens are billed as output");
            Assert.That(d.StopReason, Is.EqualTo("STOP"));
            Assert.That(d.Model, Is.EqualTo(GeminiGuardianModel.DefaultModel));
        }

        [Test]
        public async Task Request_SendsKeyOnlyInTheHeader_AndForcesTheFunctionCall()
        {
            var (model, handler) = Model(HttpStatusCode.OK,
                FunctionCallResponse(@"{""stat_tier"":""T1"",""skill_ids"":[""maul""],""strategy_id"":""reactive""}"));

            await model.ProposeAsync(StarterRequest(), CancellationToken.None);

            var uri = handler.LastRequest.RequestUri!.ToString();
            Assert.That(uri, Is.EqualTo(GeminiGuardianModel.Endpoint + "gemini-3.5-flash-lite:generateContent"));
            Assert.That(uri, Does.Not.Contain(FakeKey));
            Assert.That(handler.LastRequest.Headers.GetValues("x-goog-api-key").Single(), Is.EqualTo(FakeKey));
            Assert.That(handler.LastBody, Does.Not.Contain(FakeKey));

            var body = JsonNode.Parse(handler.LastBody)!;
            Assert.That(body["toolConfig"]!["functionCallingConfig"]!["mode"]!.GetValue<string>(), Is.EqualTo("ANY"));
            Assert.That(body["toolConfig"]!["functionCallingConfig"]!["allowedFunctionNames"]![0]!.GetValue<string>(),
                Is.EqualTo("configure_guardian"));
            Assert.That(body["generationConfig"]!["maxOutputTokens"]!.GetValue<int>(), Is.EqualTo(300));
            Assert.That(body["generationConfig"]!["thinkingConfig"]!["thinkingBudget"]!.GetValue<int>(), Is.Zero);
            Assert.That(body["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>(), Does.Contain("configure_guardian"));
        }

        [TestCase(@"{""candidates"":[{""content"":{""parts"":[{""text"":""I choose T1.""}]},""finishReason"":""STOP""}],""usageMetadata"":{""promptTokenCount"":900,""candidatesTokenCount"":5}}", "STOP", TestName = "TextInsteadOfFunctionCall")]
        [TestCase(@"{""candidates"":[{""content"":{""parts"":[{""functionCall"":{""name"":""other_tool"",""args"":{""stat_tier"":""T1""}}}]},""finishReason"":""STOP""}]}", "STOP", TestName = "WrongFunctionName")]
        [TestCase(@"{""candidates"":[{""content"":{""parts"":[{""functionCall"":{""name"":""configure_guardian""}}]},""finishReason"":""MAX_TOKENS""}]}", "MAX_TOKENS", TestName = "FunctionCallWithoutArgs")]
        [TestCase(@"{""candidates"":[],""promptFeedback"":{""blockReason"":""SAFETY""}}", "blocked:SAFETY", TestName = "NoCandidate")]
        [TestCase(@"not json at all {", "unparseable_response", TestName = "BadJson")]
        [TestCase(@"[1,2,3]", null, TestName = "JsonButNotAnObject")]
        public async Task MissingOrMalformedAnswer_IsMalformed(string responseBody, string stopReason)
        {
            var (model, _) = Model(HttpStatusCode.OK, responseBody);

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(d.UsedFallback, Is.True);
            Assert.That(d.FallbackReason, Is.EqualTo("Malformed"));
            Assert.That(d.StatTier, Is.EqualTo(PrototypeContent.TierFor(d.GearScore, d.Eased)), "the fallback Guardian: the tier of her gear score (2026-12-14)");
            Assert.That(d.StopReason, Is.EqualTo(stopReason));
        }

        [Test]
        public async Task WrongArgumentTypes_AreMalformed()
        {
            var (model, _) = Model(HttpStatusCode.OK, FunctionCallResponse(@"{""stat_tier"":3,""skill_ids"":""maul"",""strategy_id"":null}"));

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(d.FallbackReason, Is.EqualTo("Malformed"));
        }

        [Test]
        public async Task OutOfRangeStrategy_FallsBack()
        {
            var (model, _) = Model(HttpStatusCode.OK,
                FunctionCallResponse(@"{""skill_ids"":[""maul"",""cleave"",""charge"",""shrapnel""],""strategy_id"":""combo""}"));

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(d.FallbackReason, Is.EqualTo("StrategyOutOfRange"), "a starter's Guardian is Steady");
        }

        [TestCase(HttpStatusCode.BadRequest)]
        [TestCase(HttpStatusCode.TooManyRequests)]
        [TestCase(HttpStatusCode.InternalServerError)]
        public async Task HttpError_IsServiceUnavailable_WithOneCall(HttpStatusCode status)
        {
            var (model, handler) = Model(status, @"{""error"":{""code"":400,""message"":""bad""}}");

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(handler.Calls, Is.EqualTo(1), "no retries");
            Assert.That(d.FallbackReason, Is.EqualTo("ServiceUnavailable"));
            Assert.That(d.StatTier, Is.EqualTo(PrototypeContent.TierFor(d.GearScore, d.Eased)), "the fallback Guardian: the tier of her gear score (2026-12-14)");
        }

        [Test]
        public void HttpErrorMessage_DoesNotContainTheKey()
        {
            var (model, _) = Model(HttpStatusCode.Forbidden, @"{""error"":{""message"":""API key not valid""}}");

            var e = Assert.ThrowsAsync<HttpRequestException>(() => model.ProposeAsync(StarterRequest(), CancellationToken.None));

            Assert.That(e!.Message, Does.Not.Contain(FakeKey));
        }

        [Test]
        public void SchemaConversion_DropsForbiddenKeys_AndKeepsTheChallengersEnums()
        {
            var build = PrototypeContent.GearedBuild;
            var request = GuardianRequest.Build(GuardianRequest.Snapshot(build, false), PrototypeContent.AllowedSpaceFor(build.GearScore));

            var schema = GeminiGuardianModel.ToGeminiSchema(request.ToolInputSchema);
            var text = schema.ToJsonString();

            foreach (var forbidden in new[] { "additionalProperties", "strict", "$schema", "x-notes", "$ALLOWED" })
                Assert.That(text, Does.Not.Contain(forbidden), forbidden);

            Assert.That(schema["type"]!.GetValue<string>(), Is.EqualTo("OBJECT"));
            var props = schema["properties"]!.AsObject();
            Assert.That(props.ContainsKey("stat_tier"), Is.False);
            Assert.That(props["strategy_id"]!["type"]!.GetValue<string>(), Is.EqualTo("STRING"));
            Assert.That(props["skill_ids"]!["type"]!.GetValue<string>(), Is.EqualTo("ARRAY"));
            Assert.That(props["skill_ids"]!["items"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EquivalentTo(request.Space.SkillPool));
            Assert.That(props["strategy_id"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EquivalentTo(request.Space.Strategies));
            Assert.That(schema["required"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EquivalentTo(new[] { "skill_ids", "strategy_id" }));

            // The request's own schema is untouched (the Claude model still needs additionalProperties: false).
            Assert.That(request.ToolInputSchema["additionalProperties"]!.GetValue<bool>(), Is.False);
        }

        [TestCase(GeminiThinking.Minimal, "thinkingLevel")]
        [TestCase(GeminiThinking.Omit, null)]
        public void ThinkingSettings_AreSentAsConfigured(GeminiThinking thinking, string key)
        {
            var body = GeminiGuardianModel.BuildRequestBody(StarterRequest(), thinking);
            var config = body["generationConfig"]!["thinkingConfig"];

            if (key == null) Assert.That(config, Is.Null);
            else Assert.That(config![key], Is.Not.Null);
        }

        // ---------- Vertex AI ----------

        const string FakeToken = "ya29.fake-token-not-real";

        static (GeminiGuardianModel model, StubHandler handler) VertexModel(HttpStatusCode status, string body, string location = "us-central1")
        {
            var handler = new StubHandler(status, body);
            var model = GeminiGuardianModel.ForVertex("demo-project", location, null,
                _ => Task.FromResult(FakeToken), GeminiThinking.BudgetZero, new HttpClient(handler));
            return (model, handler);
        }

        [Test]
        public async Task Vertex_PostsToTheVertexUrl_WithTheBearerToken()
        {
            var (model, handler) = VertexModel(HttpStatusCode.OK,
                FunctionCallResponse(@"{""skill_ids"":[""maul"",""cleave"",""charge"",""shrapnel""],""strategy_id"":""reactive""}"));

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(model.Provider, Is.EqualTo("vertex"));
            Assert.That(d.UsedFallback, Is.False);
            Assert.That(d.StatTier, Is.EqualTo("T1"));
            var uri = handler.LastRequest.RequestUri!.ToString();
            Assert.That(uri, Is.EqualTo("https://us-central1-aiplatform.googleapis.com/v1/projects/demo-project/locations/us-central1" +
                                        "/publishers/google/models/gemini-3.5-flash-lite:generateContent"));
            Assert.That(handler.LastRequest.Headers.Authorization!.Scheme, Is.EqualTo("Bearer"));
            Assert.That(handler.LastRequest.Headers.Authorization.Parameter, Is.EqualTo(FakeToken));
            Assert.That(handler.LastRequest.Headers.Contains("x-goog-api-key"), Is.False);
            Assert.That(uri, Does.Not.Contain(FakeToken));
            Assert.That(handler.LastBody, Does.Not.Contain(FakeToken));
            Assert.That(JsonNode.Parse(handler.LastBody)!["toolConfig"]!["functionCallingConfig"]!["mode"]!.GetValue<string>(), Is.EqualTo("ANY"));
        }

        [Test]
        public void Vertex_GlobalLocation_UsesTheGlobalHost()
        {
            Assert.That(GeminiGuardianModel.VertexUrl("p", "global", "m"),
                Is.EqualTo("https://aiplatform.googleapis.com/v1/projects/p/locations/global/publishers/google/models/m:generateContent"));
            var (model, _) = VertexModel(HttpStatusCode.OK, "{}", location: null);
            Assert.That(model.ModelId, Is.EqualTo(GeminiGuardianModel.DefaultModel));
        }

        [Test]
        public async Task Vertex_HttpError_IsServiceUnavailable_AndTheMessageHasNoToken()
        {
            var (model, handler) = VertexModel(HttpStatusCode.Unauthorized, @"{""error"":{""code"":401,""message"":""Request had invalid authentication credentials.""}}");

            var e = Assert.ThrowsAsync<HttpRequestException>(() => model.ProposeAsync(StarterRequest(), CancellationToken.None));
            Assert.That(e!.Message, Does.Not.Contain(FakeToken));
            Assert.That(e.Message, Does.Contain("vertex"));

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);
            Assert.That(d.FallbackReason, Is.EqualTo("ServiceUnavailable"));
            Assert.That(handler.Calls, Is.EqualTo(2), "one call per decision, no retries");
        }

        [Test]
        public async Task Vertex_TokenSourceFailure_IsServiceUnavailable_WithoutAnyRequest()
        {
            var handler = new StubHandler(HttpStatusCode.OK, "{}");
            var model = GeminiGuardianModel.ForVertex("demo-project", "global", null,
                _ => Task.FromException<string>(new InvalidOperationException("gcloud failed")), GeminiThinking.BudgetZero, new HttpClient(handler));

            var d = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);

            Assert.That(d.FallbackReason, Is.EqualTo("ServiceUnavailable"));
            Assert.That(handler.Calls, Is.Zero);
        }

        // ---------- Spend estimate (BUG-QA-01) ----------

        [Test]
        public async Task CostEstimate_ChargesATimedOutCallTheWorstCase()
        {
            var hanging = new FakeModel(async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return null;
            });
            var d = await new GuardianService(hanging).DecideAsync(new string[0], 0, adaptive: true);
            Assert.That(d.FallbackReason, Is.EqualTo("Timeout"));
            Assert.That((d.InputTokens, d.OutputTokens), Is.EqualTo((0L, 0L)));

            var cost = CostEstimate.ForDecision(d, 2000);

            Assert.That(cost, Is.EqualTo(2000 * 0.30 / 1e6 + 300 * 2.50 / 1e6).Within(1e-12));
            Assert.That(cost, Is.EqualTo(CostEstimate.WorstCaseCall(2000)));

            // A budget of 10 worst-case calls stops after 10 timeouts, not never.
            var budget = 10 * CostEstimate.WorstCaseCall(2000);
            var spent = 0.0;
            var calls = 0;
            while (spent + CostEstimate.WorstCaseCall(2000) <= budget + 1e-12 && calls < 1000)
            {
                spent += CostEstimate.ForDecision(d, 2000);
                calls++;
            }
            Assert.That(calls, Is.EqualTo(10));
        }

        [Test]
        public async Task CostEstimate_UsesReportedUsage_AndChargesNothingWithoutACall()
        {
            var (model, _) = Model(HttpStatusCode.OK,
                FunctionCallResponse(@"{""skill_ids"":[""maul"",""cleave"",""charge"",""shrapnel""],""strategy_id"":""reactive""}"));
            var answered = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: true);
            Assert.That(CostEstimate.ForDecision(answered, 2000), Is.EqualTo(CostEstimate.Usd(1234, 25)).Within(1e-12));

            var failed = await new GuardianService(Model(HttpStatusCode.InternalServerError, "{}").model).DecideAsync(new string[0], 0, adaptive: true);
            Assert.That(CostEstimate.ForDecision(failed, 2000), Is.EqualTo(CostEstimate.WorstCaseCall(2000)), "an error may still be billed");

            var scripted = await new GuardianService(model).DecideAsync(new string[0], 0, adaptive: false);
            var noKey = await GuardianService.DecideOrUnavailableAsync(null, new string[0], 0, adaptive: true);
            Assert.That(CostEstimate.ForDecision(scripted, 2000), Is.Zero);
            Assert.That(CostEstimate.ForDecision(noKey, 2000), Is.Zero);
        }

        [Test]
        public void MissingKey_IsRejected()
        {
            Assert.Throws<ArgumentException>(() => new GeminiGuardianModel("  "));
        }

        // ---------- The local stand-in server's JSON, read by the Unity client's parser ----------

        [Test]
        public async Task ClientParser_ReadsTheServersDecisionJson()
        {
            var (model, _) = Model(HttpStatusCode.OK,
                // Alma Mater's own pool: Undead, Mage, and her Staff's skill.
                FunctionCallResponse(@"{""skill_ids"":[""frost"",""bone_spikes"",""bind"",""embers"",""steel_bind""],""strategy_id"":""combo""}"));
            var decision = await new GuardianService(model).DecideAsync(
                new[] { "wreath_of_alma_mater", "columbia_lions_fang", "columbia_blue_robe" }, 1, adaptive: true, "alma_mater");

            var json = JsonSerializer.Serialize(decision);  // what tools/LiveEval serve writes
            var read = GuardianDecisionJson.ReadDecision(json);

            Assert.That(JsonSerializer.Serialize(read), Is.EqualTo(json));
            Assert.That(read.Announcement, Does.Contain("worthy challenger"));
        }

        [Test]
        public async Task ClientParser_ReadsAnUnavailableDecision_WithNulls()
        {
            var decision = await GuardianService.DecideOrUnavailableAsync(null, new string[0], 0, adaptive: true, "book_keeper");
            var read = GuardianDecisionJson.ReadDecision(JsonSerializer.Serialize(decision));

            Assert.That(read.UsedFallback, Is.True);
            Assert.That(read.FallbackReason, Is.EqualTo("ServiceUnavailable"));
            Assert.That(read.Announcement, Is.Null);
            Assert.That(read.SkillIds, Is.EqualTo(new[] { "slam", "stomp", "crushing_blow", "rubble_throw" }), "the Book Keeper's fallback setup: a Construct's four");
        }

        [TestCase("")]
        [TestCase("<html>502</html>")]
        [TestCase("{\"StatTier\":\"T1\"")]
        [TestCase("[]")]
        public void ClientParser_RejectsNonObjects(string text)
        {
            Assert.Throws<FormatException>(() => GuardianDecisionJson.ReadDecision(text));
        }

        [Test]
        public void ClientCallJson_UsesTheServersPropertyNames()
        {
            var call = new GuardianCall("columbia_lion", new[] { "columbia_lions_fang", "a\"b" }, 3, true);

            using var doc = JsonDocument.Parse(GuardianDecisionJson.WriteCall(call));
            var root = doc.RootElement;

            Assert.That(root.GetProperty("guardianId").GetString(), Is.EqualTo("columbia_lion"));
            Assert.That(root.GetProperty("attemptsOnThisGuardian").GetInt32(), Is.EqualTo(3));
            Assert.That(root.GetProperty("adaptive").GetBoolean(), Is.True);
            Assert.That(root.GetProperty("equippedArtifactIds").EnumerateArray().Select(e => e.GetString()),
                Is.EqualTo(new[] { "columbia_lions_fang", "a\"b" }));
        }
    }
}
