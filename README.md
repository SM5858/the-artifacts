# The Artifacts

A location-based RPG for travelers: visit real-world landmarks to unlock themed PC dungeons, then use your build to outplay Guardians, living statues tuned by an AI agent, and earn powerful artifacts.

Status: **G5 final** (2026-12-18). The release is the commit tagged `gold` on `main` (`34da271`), unchanged since G4; there is no corrective release. No G4 decision has been posted as of 2026-12-18 ([archive checklist](docs/archive-checklist.md)), so the tag stands where Gold was proposed. For G5: the [After Action Review](docs/aar.md), the [Final Playtest Log](docs/playtest-log.md) and the [archive checklist](docs/archive-checklist.md).

## Play it

**There is no browser build.** Two reasons: the game is a 3D Unity 6.3 (URP) desktop game played with keyboard and mouse and was never built for WebGL, and its in-game agent is called through a server that holds a Google credential, which is not hosted (Project Plan, accepted defect D1). Classmates review it from the recording; the steps below let another person run it locally.

### Release instructions (macOS or Windows)

1. Install **Unity Hub** and the editor **Unity 6.3 LTS (6000.3.28f1)**, and **Git LFS** (`git lfs install`) before cloning. Clone this repository and check out the tag `gold`.
2. In Unity Hub choose **Add project from disk** and pick the `game/` folder. Open `Assets/_Project/PC/Scenes/CombatSandbox.unity` and press **Play**. Create an account on the first screen (it is kept on this computer).
3. The game now plays in full **without the agent**: each Guardian is the fallback Guardian, at the tier of your gear score with its first skills (Configuration Document 2.5).
4. **For the live agent** (optional; needs the .NET 8 SDK and a Google Cloud project with Vertex AI, or a Gemini API key): put `GOOGLE_CLOUD_PROJECT=<your project>` (after `gcloud auth login`) or `GOOGLE_API_KEY=<your key>` in a file named `.env` at the repository root (git ignores it), then, before pressing Play:
   ```bash
   dotnet run --project tools/LiveEval -- serve --port 8787
   ```
   **Check it before a session** (one model call, about $0.0015):
   ```bash
   curl -s -X POST -H 'Content-Type: application/json' -d '{"equippedArtifactIds":[],"attemptsOnThisGuardian":0,"adaptive":true,"guardianId":"columbia_lion"}' http://127.0.0.1:8787/configure
   ```
   `"UsedFallback":false` means the agent answered; `"UsedFallback":true` with `"FallbackReason":"ServiceUnavailable"` means the credential is missing or has expired. The game itself does not say which (accepted defect D2).
5. **To force the fallback on purpose:** stop the server (Ctrl+C) and start a fight; the client waits at most 3.5 s and uses its local fallback Guardian.
6. Tests, no Unity needed: `dotnet test tools/CoreTests` and `dotnet test server/GuardianModule.Tests`.

A clone does not contain the bought asset packs (their licences forbid redistribution; `game/Assets/ThirdParty/` is git-ignored). Without them the game uses effects, sounds and motion made in code, so it looks and sounds plainer than the recording; the rules and the agent are the same (accepted defect D3; this has not been checked on a clean clone).

### How to play

- **On the campus:** arrow keys walk; right-drag turns the camera. A new account is offered a **training fight** first. **Tab** lists the Guardians: **Simulate visit** stands in for travelling to the landmark and opens its dungeon. Walk to the pillar of light and press **Enter** to challenge the Guardian. **I** equipment, **K** skills, **S** stats, **M** map, **H** help.
- **In a fight:** arrow keys move. **Red on the floor** is where the Guardian's skill will land: walk out of it, or **W** Evade through it. Your skills are on **Q W E R T F**, your items' skills on **1 2 3 4**; **A** turns auto-attack on or off. After its skill the Guardian glows green: it is open, and the blade's ultimate works only then.
- **The agent:** before each attempt it reads what you wear and the skills on your buttons and chooses the Guardian's skills and strategy against them. When its choice is fought, the fight opens with a line that says how the Guardian means to fight and names its skills; a fallback Guardian shows no such line. Change your build and it changes its plan.
- **The ending:** beat the three Guardians (a win drops one of its artifacts; wear it) to open the boss, the Origin Sage.

## Where things live

- **The game:** `game/` (Unity 6.3 LTS, URP). Engine-free rules in `game/Assets/_Project/Core`, the PC client in `game/Assets/_Project/PC`. Editor setup details: [docs/unity-setup.md](docs/unity-setup.md).
- **The in-game agent (the Guardian), the agent extension artifact:** `agents/guardian/` holds its **manifest** (`manifest.json`), system prompt and tool schema; the server module is `server/GuardianModule/`; the client call and the validator are in `game/Assets/_Project/Core/Guardian/`. Game agent position: **in the game**.
- **Final GDD:** [docs/gdd.md](docs/gdd.md), with "Changes since G2/G3" at the top. Combat rules and numbers: [docs/combat-spec.md](docs/combat-spec.md).
- **Final Configuration Document:** [docs/configuration.md](docs/configuration.md), with "Changes since G2/G3" at the top: model and settings, timeout, retries, spending limits, the fallback, world state against agent knowledge, the production agents, and which handoff led to revising an agent.
- **Agent team:** role files in `agent-team/roles/` (Design Lead, Tech Lead, QA); **coverage map** [agent-team/coverage-map.md](agent-team/coverage-map.md); **handoffs and the origin note** in `agent-team/handoffs/` (the G4 chain is the three notes dated 2026-12-14; the origin note is `2026-12-14-student-to-design.md`).
- **After Action Review:** [docs/aar.md](docs/aar.md): the six parts of GDF reader 5.7, the agent team, and the decisions kept as Executive Producer and Creative Director, each with its handoff or commit.
- **Final Playtest Log:** [docs/playtest-log.md](docs/playtest-log.md): hypotheses, sessions p1 and p2 with consent, versions, changes and verification, three sessions on the Gold build (p3 to p5) with their triage, the showcase feedback on the Gold recording, and recommendations.
- **Archive checklist:** [docs/archive-checklist.md](docs/archive-checklist.md): what the archive holds, what is left out and why, and what was not checked.
- **Evaluation:** deterministic tests in CI, `.github/workflows/final.yml` (agent team, Core rule tests, Guardian module tests with a fake model); the **live evaluation record**, [docs/live-evaluation.md](docs/live-evaluation.md) with the raw trials in `docs/live-eval/` (model and configuration, trials, outcomes, latency, cost, and the failed and unavailable runs).
- **Tracker:** [docs/project-plan.md](docs/project-plan.md): tasks, the scope lock and its changes, weekly PPP, the **Risk Register** (Section 6), the **accepted defects** (Section 8) and the decision requested at G4 (Section 9).
- **Slides:** the G1 pitch deck and the G2/G3 review deck in `deck/`.

## Your agent team

The team tool is in `team/` (guide: [team/README.md](team/README.md)). After each edit to `agent-team/`, run `python3 -m team render` and commit everything it writes.

## Handing in

The last push to `main` before each recording deadline is what the course reviews.
