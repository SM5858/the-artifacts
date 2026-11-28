using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GuardianModule;

namespace LiveEval
{
    /// <summary>
    /// Which Gemini credential to use, from the environment, filled in from the repo-root .env when missing.
    /// GOOGLE_CLOUD_PROJECT set: Vertex AI with a gcloud access token. Otherwise: the Gemini API with GOOGLE_API_KEY.
    /// </summary>
    sealed class Settings
    {
        public string GoogleApiKey { get; private set; }
        public string Project { get; private set; }
        public string Location { get; private set; }
        public string Model { get; private set; }

        /// <summary><see cref="GeminiGuardianModel.ProviderVertex"/> or <see cref="GeminiGuardianModel.ProviderGeminiApi"/>.</summary>
        public string Provider => string.IsNullOrWhiteSpace(Project) ? GeminiGuardianModel.ProviderGeminiApi : GeminiGuardianModel.ProviderVertex;

        /// <summary>Where the credential came from, for the console (never the value itself).</summary>
        public string CredentialSource { get; private set; }

        /// <summary>Why <see cref="CreateModelAsync"/> returned null.</summary>
        public string CredentialProblem { get; private set; }

        string _keySource;
        string _projectSource;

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

            var settings = new Settings
            {
                GoogleApiKey = Get("GOOGLE_API_KEY", out var keySource),
                Project = Get("GOOGLE_CLOUD_PROJECT", out var projectSource),
                Location = Get("GOOGLE_CLOUD_LOCATION", out _) ?? "global",
                Model = Get("COURSE_MODEL", out _) ?? GeminiGuardianModel.DefaultModel,
            };
            settings._keySource = keySource;
            settings._projectSource = projectSource;
            return settings;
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

        /// <summary>
        /// The Gemini model for the selected provider, or null with <see cref="CredentialProblem"/> set. For Vertex the
        /// first token is fetched here, so a missing or signed-out gcloud is found before any trial or request.
        /// </summary>
        public async Task<IGuardianModel> CreateModelAsync(GeminiThinking thinking)
        {
            if (Provider == GeminiGuardianModel.ProviderVertex)
            {
                var tokens = new GcloudTokenSource();
                try
                {
                    await tokens.GetAsync(CancellationToken.None);
                }
                catch (Exception e)
                {
                    CredentialProblem = $"GOOGLE_CLOUD_PROJECT is set but no Vertex AI access token: {e.Message} Run `gcloud auth login`.";
                    return null;
                }
                CredentialSource = $"project from {_projectSource}, location {Location}, token from gcloud";
                return GeminiGuardianModel.ForVertex(Project, Location, Model, tokens.GetAsync, thinking);
            }

            if (string.IsNullOrWhiteSpace(GoogleApiKey))
            {
                CredentialProblem = "set GOOGLE_CLOUD_PROJECT (Vertex AI, with gcloud) or GOOGLE_API_KEY (Gemini API), in the environment or the repo-root .env.";
                return null;
            }
            CredentialSource = $"key from {_keySource}";
            return new GeminiGuardianModel(GoogleApiKey, Model, thinking);
        }
    }

    /// <summary>
    /// Access tokens from <c>gcloud auth print-access-token</c>, cached for 50 minutes (they last about 60). The token is
    /// never printed or logged; errors carry gcloud's exit code and the first line of its stderr only.
    /// </summary>
    sealed class GcloudTokenSource
    {
        static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(50);
        static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(20);

        readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
        string _token;
        DateTime _expires;

        public async Task<string> GetAsync(CancellationToken cancellationToken)
        {
            if (_token != null && DateTime.UtcNow < _expires) return _token;
            await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_token != null && DateTime.UtcNow < _expires) return _token;
                var token = await RunGcloudAsync().ConfigureAwait(false);
                _token = token;
                _expires = DateTime.UtcNow + Lifetime;
                return token;
            }
            finally
            {
                _lock.Release();
            }
        }

        static string FindGcloud()
        {
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                var candidate = Path.Combine(dir, "gcloud");
                if (File.Exists(candidate)) return candidate;
            }
            const string homebrew = "/opt/homebrew/bin/gcloud";
            if (File.Exists(homebrew)) return homebrew;
            throw new InvalidOperationException("gcloud not found on PATH or at /opt/homebrew/bin/gcloud.");
        }

        static async Task<string> RunGcloudAsync()
        {
            var start = new ProcessStartInfo(FindGcloud(), "auth print-access-token")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using var process = Process.Start(start) ?? throw new InvalidOperationException("could not start gcloud.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(CommandTimeout);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception) { /* already gone */ }
                throw new InvalidOperationException($"gcloud did not answer within {CommandTimeout.TotalSeconds:0} s.");
            }

            var token = (await stdout.ConfigureAwait(false)).Trim();
            var error = (await stderr.ConfigureAwait(false)).Trim();
            if (process.ExitCode != 0 || token.Length == 0 || token.Contains(' ') || token.Contains('\n'))
            {
                var firstLine = error.Split('\n')[0].Trim();
                throw new InvalidOperationException($"gcloud auth print-access-token failed (exit {process.ExitCode}){(firstLine.Length > 0 ? ": " + firstLine : ".")}");
            }
            return token;
        }
    }
}
