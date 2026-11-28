using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using TheArtifacts.Core.Guardian;

namespace GuardianModule
{
    /// <summary>How the request asks Gemini to limit thinking. The model decides which form it accepts.</summary>
    public enum GeminiThinking
    {
        /// <summary><c>thinkingBudget: 0</c>, as the midterm's provider sent it (thinking off).</summary>
        BudgetZero,
        /// <summary><c>thinkingLevel: "minimal"</c>, the Gemini 3 form, for a model that rejects a zero budget.</summary>
        Minimal,
        /// <summary>No thinking config: the model's default.</summary>
        Omit,
    }

    /// <summary>
    /// Gemini behind <see cref="IGuardianModel"/> (Configuration Document 2.7, student's decision 2026-11-28):
    /// one forced function call to <c>configure_guardian</c> with the per-request enums, thinking minimised,
    /// 300 output tokens, no retries, over plain HTTP. Two credentials, same request body:
    /// <list type="bullet">
    /// <item>Gemini API (<see cref="ProviderGeminiApi"/>): the key goes only in the <c>x-goog-api-key</c> header.</item>
    /// <item>Vertex AI (<see cref="ProviderVertex"/>, <see cref="ForVertex"/>): an OAuth access token from a caller-supplied
    /// source goes only in the <c>Authorization: Bearer</c> header.</item>
    /// </list>
    /// Neither credential is ever put in a URL, a log line, or an exception message.
    /// </summary>
    public sealed class GeminiGuardianModel : IGuardianModel
    {
        public const string DefaultModel = "gemini-3.5-flash-lite";
        public const int MaxOutputTokens = 300;
        public const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/";
        public const string ProviderGeminiApi = "gemini-api";
        public const string ProviderVertex = "vertex";

        /// <summary>One connection pool per process; the 10 s timeout is a backstop behind the service's 3 s deadline.</summary>
        static readonly HttpClient SharedHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        readonly HttpClient _http;
        readonly string _apiKey;
        readonly Func<CancellationToken, Task<string>> _accessToken;
        readonly string _url;

        /// <summary>The Gemini API with an API key (the Cloud Code function's path).</summary>
        public GeminiGuardianModel(string apiKey, string model = null, GeminiThinking thinking = GeminiThinking.BudgetZero,
            HttpClient http = null)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("A Gemini API key is required.", nameof(apiKey));
            _apiKey = apiKey.Trim();
            ModelId = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
            Thinking = thinking;
            Provider = ProviderGeminiApi;
            _url = Endpoint + Uri.EscapeDataString(ModelId) + ":generateContent";
            _http = http ?? SharedHttp;
        }

        GeminiGuardianModel(string url, string model, GeminiThinking thinking, Func<CancellationToken, Task<string>> accessToken,
            HttpClient http)
        {
            ModelId = model;
            Thinking = thinking;
            Provider = ProviderVertex;
            _url = url;
            _accessToken = accessToken;
            _http = http ?? SharedHttp;
        }

        /// <summary>
        /// Vertex AI: <c>https://{location}-aiplatform.googleapis.com/v1/projects/{project}/locations/{location}/publishers/google/models/{model}:generateContent</c>
        /// (host <c>aiplatform.googleapis.com</c> for location <c>global</c>). <paramref name="accessToken"/> returns an OAuth
        /// access token (e.g. from <c>gcloud auth print-access-token</c>); it is called once per request, so cache inside it.
        /// </summary>
        public static GeminiGuardianModel ForVertex(string project, string location, string model,
            Func<CancellationToken, Task<string>> accessToken, GeminiThinking thinking = GeminiThinking.BudgetZero, HttpClient http = null)
        {
            if (string.IsNullOrWhiteSpace(project)) throw new ArgumentException("A Google Cloud project is required.", nameof(project));
            if (accessToken == null) throw new ArgumentNullException(nameof(accessToken));
            location = string.IsNullOrWhiteSpace(location) ? "global" : location.Trim();
            model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
            return new GeminiGuardianModel(VertexUrl(project.Trim(), location, model), model, thinking, accessToken, http);
        }

        public static string VertexUrl(string project, string location, string model)
        {
            var host = location == "global" ? "aiplatform.googleapis.com" : $"{Uri.EscapeDataString(location)}-aiplatform.googleapis.com";
            return $"https://{host}/v1/projects/{Uri.EscapeDataString(project)}/locations/{Uri.EscapeDataString(location)}" +
                   $"/publishers/google/models/{Uri.EscapeDataString(model)}:generateContent";
        }

        public string ModelId { get; }
        public GeminiThinking Thinking { get; }

        /// <summary><see cref="ProviderGeminiApi"/> or <see cref="ProviderVertex"/>, for traces and evaluation records.</summary>
        public string Provider { get; }

        public async Task<ModelAnswer> ProposeAsync(GuardianRequest request, CancellationToken cancellationToken)
        {
            var body = BuildRequestBody(request, Thinking);
            using var message = new HttpRequestMessage(HttpMethod.Post, _url)
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            if (_accessToken != null)
            {
                var token = await _accessToken(cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("No Vertex AI access token.");
                message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Trim());
            }
            else
            {
                message.Headers.Add("x-goog-api-key", _apiKey);
            }

            using var response = await _http.SendAsync(message, cancellationToken).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                // A service error, like the Anthropic SDK's exceptions: GuardianService records ServiceUnavailable.
                throw new HttpRequestException($"Gemini ({Provider}) returned {(int)response.StatusCode}: {Truncate(text, 300)}");
            }
            return ParseResponse(text);
        }

        /// <summary>The generateContent body: system prompt, user message, one function, forced call, small output.</summary>
        public static JsonObject BuildRequestBody(GuardianRequest request, GeminiThinking thinking)
        {
            var generation = new JsonObject { ["maxOutputTokens"] = MaxOutputTokens };
            switch (thinking)
            {
                case GeminiThinking.BudgetZero:
                    generation["thinkingConfig"] = new JsonObject { ["thinkingBudget"] = 0 };
                    break;
                case GeminiThinking.Minimal:
                    generation["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "minimal" };
                    break;
            }

            return new JsonObject
            {
                ["systemInstruction"] = new JsonObject
                {
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemPrompt }),
                },
                ["contents"] = new JsonArray(new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = request.UserMessage }),
                }),
                ["tools"] = new JsonArray(new JsonObject
                {
                    ["functionDeclarations"] = new JsonArray(new JsonObject
                    {
                        ["name"] = GuardianRequest.ToolName,
                        ["description"] = request.ToolDescription,
                        ["parameters"] = ToGeminiSchema(request.ToolInputSchema),
                    }),
                }),
                ["toolConfig"] = new JsonObject
                {
                    ["functionCallingConfig"] = new JsonObject
                    {
                        ["mode"] = "ANY",
                        ["allowedFunctionNames"] = new JsonArray(GuardianRequest.ToolName),
                    },
                },
                ["generationConfig"] = generation,
            };
        }

        /// <summary>Schema keys Gemini's OpenAPI-subset <c>Schema</c> accepts; everything else is dropped.</summary>
        static readonly HashSet<string> AllowedSchemaKeys = new HashSet<string>
        {
            "type", "description", "enum", "items", "properties", "required", "minItems", "maxItems", "nullable", "format",
        };

        /// <summary>
        /// Converts the tool's JSON Schema to Gemini's schema: keeps type (upper-cased), description, enum, items,
        /// properties, required and the item bounds; drops keys Gemini rejects (additionalProperties, strict, $schema,
        /// x-*). The enums the engine filled for this challenger are kept, so the model can only name allowed ids.
        /// </summary>
        public static JsonObject ToGeminiSchema(JsonObject schema)
        {
            var result = new JsonObject();
            foreach (var pair in schema)
            {
                if (!AllowedSchemaKeys.Contains(pair.Key) || pair.Value == null) continue;
                switch (pair.Key)
                {
                    case "type":
                        result["type"] = pair.Value.GetValue<string>().ToUpperInvariant();
                        break;
                    case "items":
                        result["items"] = ToGeminiSchema(pair.Value.AsObject());
                        break;
                    case "properties":
                        var props = new JsonObject();
                        foreach (var prop in pair.Value.AsObject())
                            props[prop.Key] = ToGeminiSchema(prop.Value!.AsObject());
                        result["properties"] = props;
                        break;
                    default:
                        result[pair.Key] = pair.Value.DeepClone();
                        break;
                }
            }
            return result;
        }

        /// <summary>
        /// Reads a generateContent response. No candidate, no <c>configure_guardian</c> call, or a body that is not
        /// JSON gives a proposal of nulls, so the validator reports Malformed (as for Claude without a tool call).
        /// </summary>
        public static ModelAnswer ParseResponse(string json)
        {
            var answer = new ModelAnswer { Proposal = new GuardianSetup(null, null, null) };
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json);
            }
            catch (JsonException)
            {
                answer.StopReason = "unparseable_response";
                return answer;
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return answer;

                if (root.TryGetProperty("usageMetadata", out var usage) && usage.ValueKind == JsonValueKind.Object)
                {
                    answer.InputTokens = Long(usage, "promptTokenCount");
                    // Thinking tokens are billed as output, so they count toward the output total.
                    answer.OutputTokens = Long(usage, "candidatesTokenCount") + Long(usage, "thoughtsTokenCount");
                }

                if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array
                    || candidates.GetArrayLength() == 0)
                {
                    answer.StopReason = root.TryGetProperty("promptFeedback", out var feedback)
                                        && feedback.ValueKind == JsonValueKind.Object
                                        && feedback.TryGetProperty("blockReason", out var block)
                        ? "blocked:" + block.ToString()
                        : "no_candidate";
                    return answer;
                }

                var candidate = candidates[0];
                if (candidate.ValueKind != JsonValueKind.Object) return answer;
                if (candidate.TryGetProperty("finishReason", out var finish) && finish.ValueKind == JsonValueKind.String)
                    answer.StopReason = finish.GetString();

                if (candidate.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object
                    && content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                {
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.ValueKind != JsonValueKind.Object
                            || !part.TryGetProperty("functionCall", out var call) || call.ValueKind != JsonValueKind.Object)
                            continue;
                        if (!call.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String
                            || name.GetString() != GuardianRequest.ToolName)
                            continue;

                        var input = new Dictionary<string, JsonElement>();
                        if (call.TryGetProperty("args", out var args) && args.ValueKind == JsonValueKind.Object)
                            foreach (var arg in args.EnumerateObject())
                                input[arg.Name] = arg.Value.Clone();
                        answer.Proposal = ClaudeGuardianModel.Parse(input);
                        break;
                    }
                }
            }
            return answer;
        }

        static long Long(JsonElement obj, string name) =>
            obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : 0;

        static string Truncate(string s, int max) =>
            string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s.Substring(0, max) + "...";
    }
}
