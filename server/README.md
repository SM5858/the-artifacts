# Server: Guardian Cloud Code module

The adaptive Guardian runs here, in a Unity Gaming Services (UGS) Cloud Code C# module. The game calls it once before each attempt; it never runs during combat.

```
server/
├── GuardianModule/
│   ├── GuardianModule.sln          the solution UGS deploys (main project only)
│   └── GuardianModule/             module "GuardianModule"
│       ├── GuardianFunctions.cs    [CloudCodeFunction("ConfigureGuardian")] + UGS setup
│       ├── GuardianService.cs      one call, 3 s deadline, validate, fall back, trace (returns Core's GuardianDecision)
│       ├── GuardianRequest.cs      allowed snapshot + allowed options → model input
│       ├── GeminiGuardianModel.cs  Gemini (COURSE_MODEL) over HTTP, forced function call, thinking budget 0 (the model since 2026-11-28)
│       └── ClaudeGuardianModel.cs  Claude Haiku 5.5, thinking off, forced strict tool call (the alternative)
└── GuardianModule.Tests/           fake-model and stub-HTTP tests; not in the .sln, never deployed

tools/LiveEval/                     budgeted live trials (eval) and a localhost stand-in for the function (serve); not in CI
```

**Model choice.** `ConfigureGuardian` uses Gemini when a `GOOGLE_API_KEY` secret exists (model from a `COURSE_MODEL` secret, default `gemini-3.5-flash-lite`), else Claude with `ANTHROPIC_API_KEY`, else the default Guardian marked `ServiceUnavailable`. Gemini replaced Claude on 2026-11-28 (the student's decision, the API used in the midterm); Claude stays as the alternative.

The module compiles the engine-free Core from `game/Assets/_Project/Core` and embeds `agents/guardian/system_prompt.md` and `configure_guardian.schema.json`, so the server, the game, and the tests share one copy of the rules and the prompt.

## The function

`ConfigureGuardian(equippedArtifactIds, attemptsOnThisGuardian, adaptive, guardianId)` returns a `GuardianDecision` (in Core, shared with the client): the setup to fight plus its trace (proposed setup, fallback and reason, latency, tokens, snapshot hash). The client sends only artifact ids and the attempt count; stats are recomputed on the server from content. With `adaptive = false` it returns the scripted default without calling the model (the human override in Configuration Document 2.10).

## Tests

```bash
dotnet test server/GuardianModule.Tests
```

They use a fake model or a stub HTTP handler and make no API calls: valid proposal, forced timeout, forced out-of-range, malformed answer, service error, unknown artifact, no blocked fields in the request, enums limited to the challenger's range, and tool-call parsing; for Gemini, parsing a function call, no call / wrong call / bad JSON (Malformed), HTTP errors (ServiceUnavailable, one call, no key in the message), the key only in the header, and the schema conversion (no `additionalProperties`/`strict`, enums kept). They also check that the Unity client's parser for the local server (`Shared/LocalServer/GuardianDecisionJson.cs`) reads the server's JSON. CI runs them on every push.

## Live evaluation and the local stand-in (tools/LiveEval)

Both commands call Gemini through **Vertex AI** (the student's credential, as in the midterm) or the **Gemini API**. Settings come from the environment, or from a `.env` file at the repository root, which git ignores.

**Vertex AI** (used whenever `GOOGLE_CLOUD_PROJECT` is set):

```bash
gcloud auth login                      # once; LiveEval runs `gcloud auth print-access-token` itself
```

```
GOOGLE_CLOUD_PROJECT=your-project-id
GOOGLE_CLOUD_LOCATION=global           # optional, default global
COURSE_MODEL=gemini-3.5-flash-lite     # optional, this is the default
```

The access token is fetched from `gcloud` (on `PATH`, else `/opt/homebrew/bin/gcloud`), cached for 50 minutes, and sent only in the `Authorization: Bearer` header. If `gcloud` fails (not installed, not signed in), `eval` exits 2 without calling anything and `serve` answers every adaptive call with the default Guardian (`ServiceUnavailable`).

**Gemini API** (used when `GOOGLE_CLOUD_PROJECT` is not set): `GOOGLE_API_KEY=your-key`, sent only in the `x-goog-api-key` header. The deployed Cloud Code function uses only this path (it has no `gcloud`).

Keys and tokens are never printed or logged. Each trial line and the summary record the provider (`vertex` or `gemini-api`).

**Live trials** (spends money; set a budget alert on the project first, open item C4). A 3-trial smoke test, then the full matrix:

```bash
dotnet run --project tools/LiveEval -- eval --trials 3 --budget-usd 0.01 --out docs/live-eval
dotnet run --project tools/LiveEval -- eval --trials 36 --budget-usd 0.10 --out docs/live-eval
```

It cycles through builds (`starter`, `geared` = wreath + fang + robe, `bookstore`, `mythic`) x attempts 0, 2, 5 x the Guardians `alma_mater`, `columbia_lion`, `book_keeper` (36 cells), through the real `GuardianService` and `GeminiGuardianModel`, and stops before the estimated spend would pass the budget. It writes `trials-<date>_<time>Z.jsonl` (one line per trial: the full `GuardianDecision`, timestamp, model, estimated cost) and `summary-<date>_<time>Z.md` (valid vs fallback with reasons, latency p50/p95/max, tokens, estimated cost, setups per build, the scripted baseline). Costs use $0.30 / $2.50 per 1M input / output tokens, an **estimate** from the midterm's `pricing.json`, not confirmed on Google's pricing page. A call that reports no usage (timeout or error) is charged the worst case (prompt + 300 output tokens), so the budget holds even if every call times out. `--offline` runs the same harness against a stub model with no calls (`--offline timeout`: a stub that never answers); `--thinking minimal` (or `omit`) changes the thinking setting if the model rejects `thinkingBudget: 0`.

**Local stand-in** for playing in the Editor before the Cloud Code module is deployed:

```bash
dotnet run --project tools/LiveEval -- serve --port 8787
```

It listens on `127.0.0.1` only. `POST /configure` with `{"equippedArtifactIds":[...],"attemptsOnThisGuardian":0,"adaptive":true,"guardianId":"alma_mater"}` and `Content-Type: application/json` returns the `GuardianDecision` JSON (a missing `guardianId`, a negative attempt count, an unknown artifact, or a body over 64 KB is refused with 4xx) (the same PascalCase names Cloud Code returns) and prints one `guardian_trace` line, as `GuardianFunctions` logs. Without a key every adaptive call returns the default Guardian marked `ServiceUnavailable`. In the Editor and development builds the game's `LocalGuardianBackend` (`game/Assets/_Project/Shared/LocalServer/`, no UGS package needed) calls it whenever Cloud Code is not installed. Start the server before pressing Play: if the first call fails, `GuardianClient` flags the session and uses the default Guardian until Play is restarted.

## One-time setup (needs you)

These steps need your Unity account, the Unity Cloud dashboard, and your Anthropic API key, so they can't be done from here.

1. **Create the Unity Cloud project.** In the Unity Cloud dashboard, create a project, then in the Unity Editor link it under **Edit → Project Settings → Services**. Use the `production` environment or create a `dev` environment for testing.
2. **Install packages** in the Unity project (Package Manager → Unity Registry): **Cloud Code** (`com.unity.services.cloudcode`, 3.0.0 or later), **Authentication**, **Cloud Save** (`com.unity.services.cloudsave`, 3.0.0 or later, for online accounts), and **Deployment** (`com.unity.services.deployment`). In the dashboard, enable **Username & Password** under Authentication → Identity providers.
3. **Set the .NET path** for Cloud Code: **Unity → Settings → Cloud Code → .NET path**. Unity 6.3 has no system `dotnet`; install the .NET 8 SDK (`brew install --cask dotnet-sdk`) and point this at it.
4. **Add the API key as a secret.** In the Unity Cloud dashboard, open **Secret Manager** for the project and environment and add a secret named **`GOOGLE_API_KEY`** with your Gemini API key, and optionally **`COURSE_MODEL`** (default `gemini-3.5-flash-lite`). To use Claude instead, leave those out and add **`ANTHROPIC_API_KEY`**. Never put a key in the repository or the game.
5. **Link the module.** In the Project window, **Create → Services → Cloud Code C# Module Reference**, save it as `Assets/_Project/Shared/CloudCode/GuardianModule.ccmr`, and in its Inspector set **Solution Path** to `server/GuardianModule/GuardianModule.sln`. (Unity 6.3 uses this module-reference workflow; in-editor module authoring needs Unity 6.7+.)
6. **Deploy.** **Services → Deployment**, select `GuardianModule.ccmr`, **Deploy Selected**. The module is named `GuardianModule` after the main project.

Live calls are billed to your Google account: about $0.00135 per attempt at the estimated Gemini rates (2,000 input + 300 output tokens; Configuration Document 2.7), or about $0.00035 with Claude. Set a spending limit on the key before playtests (open item C4).

## Still to verify after the first deploy

- Real latency against the 3 s deadline (C8), and the cold start after 15 idle minutes.
- That Cloud Code's 15 s execution limit and outbound HTTP behave as documented with the Gemini API (and the Claude API, if used).
- That `COURSE_MODEL` accepts `thinkingBudget: 0` with a forced function call; `tools/LiveEval eval` shows it within the first trial (an HTTP 400 is recorded as `ServiceUnavailable`).
- Where the `guardian_trace` log lines appear in the dashboard, and whether to also store traces in Cloud Save for BI.

## The client

- `Core/Guardian/GuardianClient.cs` (tested in CI): one call per attempt, 3.5 s client timeout, re-validation against the client's content, local default on any failure, and the session flagged after a call error.
- `game/Assets/_Project/Shared/CloudCode/` (assembly `TheArtifacts.Services`): signs in anonymously at startup and calls `GuardianModule/ConfigureGuardian` with `CallModuleEndpointAsync`. It compiles **only when the Cloud Code package is installed** (step 2), so the game runs without it and uses the default Guardian.
- The combat sandbox uses it in **Adaptive** mode. After deploying, play once and check the info line: `adaptive, server N ms` means the live call worked; `server not used: ServiceUnavailable` means sign-in or the call failed (the Console has a warning with the reason).

## Accounts

`game/Assets/_Project/Shared/CloudSave/` (assembly `TheArtifacts.Services.Accounts`, compiled only with the Cloud Save package) signs in with a username and password and keeps the profile under the Cloud Save player key `profile`. The Guardian call then runs as that player.

## Not done yet

- The client writes its own profile, so a modified client could grant itself unlocks or artifacts. Before release, move check-in, win rewards, and equipping into Cloud Code functions that use `Core/Account/Progress.cs`, and have `ConfigureGuardian` read equipped artifacts and failed attempts from Cloud Save instead of the client.

- Not yet run against the deployed module (needs the one-time setup above).
