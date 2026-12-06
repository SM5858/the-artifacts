using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GuardianModule;

namespace LiveEval
{
    /// <summary>
    /// A localhost-only stand-in for the ConfigureGuardian Cloud Code function, for playing in the Editor before the
    /// module is deployed. <c>POST /configure</c> with <c>{equippedArtifactIds, attemptsOnThisGuardian, adaptive,
    /// guardianId}</c> returns the GuardianDecision as JSON (PascalCase, as Cloud Code returns it). Without a key every
    /// adaptive call returns the default Guardian marked ServiceUnavailable, exactly like the deployed function.
    /// </summary>
    static class Serve
    {
        const int MaxBodyBytes = 64 * 1024;

        sealed class ConfigureBody
        {
            public string[] EquippedArtifactIds { get; set; }
            public int AttemptsOnThisGuardian { get; set; }
            public bool Adaptive { get; set; }
            public string GuardianId { get; set; }
            public string[] SkillIds { get; set; }
            public string PassiveSkill { get; set; }
        }

        static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        public static async Task<int> RunAsync(Dictionary<string, string> options, Settings settings, GeminiThinking thinking)
        {
            if (!Program.TryInt(options, "port", 8787, out var port)) return 2;
            var model = await settings.CreateModelAsync(thinking);

            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");  // loopback only
            try
            {
                listener.Start();
            }
            catch (HttpListenerException e)
            {
                Console.Error.WriteLine($"Could not listen on 127.0.0.1:{port}: {e.Message}");
                return 1;
            }

            Console.WriteLine($"Guardian stand-in listening on http://127.0.0.1:{port}/configure (Ctrl+C to stop)");
            Console.WriteLine(model == null
                ? $"No credential ({settings.CredentialProblem}) Every adaptive call returns the default Guardian (ServiceUnavailable)."
                : $"Model {model.ModelId} via {settings.Provider}, thinking {thinking}, {settings.CredentialSource}.");

            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                stop.Cancel();
                listener.Stop();
            };

            while (!stop.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (Exception) when (stop.IsCancellationRequested || !listener.IsListening)
                {
                    break;
                }
                _ = Task.Run(() => HandleAsync(context, model));
            }
            Console.WriteLine("Stopped.");
            return 0;
        }

        static async Task HandleAsync(HttpListenerContext context, IGuardianModel model)
        {
            var request = context.Request;
            var response = context.Response;
            try
            {
                if (request.Url?.AbsolutePath == "/health" && request.HttpMethod == "GET")
                {
                    await Write(response, 200, "{\"ok\":true}");
                    return;
                }
                if (request.Url?.AbsolutePath != "/configure")
                {
                    await Write(response, 404, Error("POST /configure"));
                    return;
                }
                if (request.HttpMethod != "POST")
                {
                    await Write(response, 405, Error("POST only"));
                    return;
                }
                // Requiring JSON makes a browser send a CORS preflight (which this server never approves), so a web
                // page cannot spend model calls through it.
                if (request.ContentType == null || !request.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                {
                    await Write(response, 415, Error("Content-Type must be application/json"));
                    return;
                }
                if (request.ContentLength64 > MaxBodyBytes)
                {
                    await Write(response, 413, Error("body too large"));
                    return;
                }

                // Read at most MaxBodyBytes + 1, so a chunked body (no Content-Length) cannot make us buffer it all.
                var buffer = new byte[MaxBodyBytes + 1];
                var length = 0;
                int read;
                while (length < buffer.Length && (read = await request.InputStream.ReadAsync(buffer.AsMemory(length))) > 0)
                    length += read;
                if (length > MaxBodyBytes)
                {
                    await Write(response, 413, Error("body too large"));
                    return;
                }
                var text = Encoding.UTF8.GetString(buffer, 0, length);

                ConfigureBody body;
                try
                {
                    body = JsonSerializer.Deserialize<ConfigureBody>(text, ReadOptions);
                }
                catch (JsonException)
                {
                    body = null;
                }
                if (body == null)
                {
                    await Write(response, 400, Error("expected {equippedArtifactIds, attemptsOnThisGuardian, adaptive, guardianId}"));
                    return;
                }

                // The Unity client always sends a Guardian and a non-negative count; anything else is a malformed request.
                if (string.IsNullOrWhiteSpace(body.GuardianId))
                {
                    await Write(response, 400, Error("guardianId is required"));
                    return;
                }
                if (body.AttemptsOnThisGuardian < 0)
                {
                    await Write(response, 400, Error("attemptsOnThisGuardian must be 0 or more"));
                    return;
                }

                var decision = await GuardianService.DecideOrUnavailableAsync(model, body.EquippedArtifactIds,
                    body.AttemptsOnThisGuardian, body.Adaptive, body.GuardianId, body.SkillIds, body.PassiveSkill);
                Console.WriteLine($"{DateTime.UtcNow:o} {Trace.Line(decision, "local")}");
                await Write(response, 200, JsonSerializer.Serialize(decision));
            }
            catch (ArgumentException e)
            {
                // Unknown artifact or Guardian, or two artifacts in one slot: the client sent something content forbids.
                // JSON-encoded, so a client-supplied id with a newline cannot forge a second log line (BUG-QA-03).
                Console.WriteLine($"{DateTime.UtcNow:o} guardian_request_rejected {JsonSerializer.Serialize(e.Message)}");
                await Write(response, 400, Error(e.Message));
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"{DateTime.UtcNow:o} guardian_error {e.GetType().Name}: {JsonSerializer.Serialize(e.Message)}");
                try { await Write(response, 500, Error("internal error")); } catch (Exception) { /* client gone */ }
            }
        }

        static string Error(string message) => JsonSerializer.Serialize(new { error = message });

        static async Task Write(HttpListenerResponse response, int status, string json)
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            response.StatusCode = status;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes);
            response.OutputStream.Close();
        }
    }
}
