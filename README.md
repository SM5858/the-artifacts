# The Artifacts

A location-based RPG for travelers: visit real-world landmarks to unlock themed PC dungeons, then use your build to outplay Guardians, living statues tuned by an AI agent, and earn powerful artifacts.

Status: **G2 Prototype / G3 Production** (first playable; scope lock proposed).

## Where things live

- **The game:** `game/` (Unity 6.3 LTS, URP). Engine-free rules in `game/Assets/_Project/Core`, the PC client in `game/Assets/_Project/PC`. Open `PC/Scenes/CombatSandbox.unity` and press Play; the setup is in [docs/unity-setup.md](docs/unity-setup.md).
- **The in-game agent (the Guardian):** prompt, schema, and manifest in `agents/guardian/`; the server module in `server/GuardianModule/`; the client call in `game/Assets/_Project/Core/Guardian/`. Game agent position: **in the game**.
- **Update GDD:** [docs/gdd.md](docs/gdd.md), with "Changes since G1" at the top. Combat rules and numbers: [docs/combat-spec.md](docs/combat-spec.md).
- **Configuration Document:** [docs/configuration.md](docs/configuration.md), with "Changes since G1" at the top.
- **Agent team:** `agent-team/` (role files in `agent-team/roles/`), coverage map in [agent-team/coverage-map.md](agent-team/coverage-map.md), handoffs and origin notes in `agent-team/handoffs/`.
- **Initial Playtest Log:** [docs/playtest-log.md](docs/playtest-log.md).
- **Live evaluation:** [docs/live-evaluation.md](docs/live-evaluation.md) (trials, outcomes, latency, cost, failures).
- **Tracker, scope-lock plan, PPP, and Risk Register:** [docs/project-plan.md](docs/project-plan.md).
- **Deterministic tests in CI:** `.github/workflows/final.yml` (agent team, Core rule tests, Guardian module tests with a fake model).
- **Slides:** the G1 pitch deck and the G2/G3 review deck (`deck/The Artifacts - G2G3.pptx`, speaker notes hold the narration) in `deck/`.

## Your agent team

The team tool is in `team/` (guide: [team/README.md](team/README.md)). After each edit to `agent-team/`, run `python3 -m team render` and commit everything it writes.

## Handing in

The last push to `main` before each recording deadline is what the course reviews.
