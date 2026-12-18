# The Artifacts — Project archive checklist (G5)

Written 2026-12-18. What the archive holds, where, and what was checked. "Checked" says how; an item not checked says so.

## The release

| Item | Where | Checked |
|---|---|---|
| The Gold build | Tag `gold` on `main`, commit `34da271` (the merge of pull request 5). Not moved since it was pushed on 2026-12-14 | `git ls-remote --tags` shows `gold` at `34da271` |
| G4 decision | **No G4 decision has been posted** as of 2026-12-18: the "Gate decisions" issue has no comment from course staff, and the course thread under my G4 post holds classmates' comments only. *My reading:* the game cannot be played in a browser (accepted defect D1), so reviewers had the recording alone to go on. The tag therefore stands where I proposed Gold on 2026-12-14, and it has not been moved | The issue and the thread, read on 2026-12-18 |
| Corrective release | **None.** No change has been made to the game since the tag | `git diff gold main -- game server agents tools` is empty |
| Archived release | The GitHub release of the tag `gold` in this repository (source archive of the tagged commit) | See "Not checked" |
| Replay instructions | `README.md`, "Release instructions" and "How to play": Unity 6.3 LTS (6000.3.28f1), Git LFS, the scene to open, the optional agent server and the one-line check of it, how to force the fallback, the tests | Followed on my own machine; see "Not checked" |
| Build and configuration versions | Game: `34da271`. Guardian agent: model `gemini-3.5-flash-lite` on Vertex AI, prompt 0.9.0, one call per attempt, 3 s deadline, no retry (`docs/configuration.md`; `agents/guardian/manifest.json`) | Read against the manifest |

## The in-game agent and its fallback

| Item | Where | Checked |
|---|---|---|
| The agent takes part in play | `agents/guardian/` (manifest, prompt, tool schema); `server/GuardianModule/`; client call and validator in `game/Assets/_Project/Core/Guardian/`. The G4 recording shows a fight opened by the agent's plan | Recording; one live request on 2026-12-14 answered `UsedFallback: false` |
| How it is deployed | On the player's machine: `tools/LiveEval serve`, bound to 127.0.0.1, with the player's own Google credential. **Not hosted** (accepted defect D1) | README, step 4 |
| Deterministic fallback | `PrototypeContent.FallbackSetupFor`: the tier of the challenger's gear score, the first skills of the Guardian's pool, Reactive. Used when the model is unavailable, late (3 s) or invalid | Tests `WithoutTheAgent_AGuardianIsFoughtAtTheTierOfHerGearScore_WithTheFirstSkillsOfItsPool` and the server's fallback tests, in CI; the recording's last fight, with the server stopped |
| CI evidence | `.github/workflows/final.yml`: agent team checks, 238 rule tests, 54 server tests with a fake model; the run on `34da271` passed | The Actions tab, the run for the merge of pull request 5 |
| Live evaluation | `docs/live-evaluation.md`, raw trials in `docs/live-eval/`: three rounds; round 3 on the release configuration, 72 calls, 42 valid, 30 timeouts answered by the fallback | Summary read against the trial files by QA on 2026-12-14 |

## Documents

| Item | Where |
|---|---|
| After Action Review, six parts, the agent team and the decisions I kept | `docs/aar.md` |
| Final Playtest Log: hypotheses, consent, observations, versions, changes, verification, recommendations, three sessions on the Gold build, the showcase feedback | `docs/playtest-log.md` |
| Final GDD, Combat Spec, Configuration Document | `docs/gdd.md`, `docs/combat-spec.md`, `docs/configuration.md` |
| Tracker: tasks, scope lock, weekly PPP, Risk Register, accepted defects | `docs/project-plan.md` |
| Agent team: roles, coverage map, handoffs, origin note | `agent-team/` |
| Decks | `deck/` |

## Not in the archive, and why

- **The bought asset packs** (effects, sounds, animation, models): their licences forbid redistribution; `game/Assets/ThirdParty/` is git-ignored. A clone plays with stand-ins made in code (accepted defect D3).
- **Credentials:** none. `.env` is git-ignored.
- **A built player or a browser build:** the game runs from the Unity Editor (accepted defect D1).

## Not checked

- **The replay instructions on a clean machine by another person.** I followed them on the machine the game was made on. This was a Hold condition I named at G4 and it is still open.
- **A clone without the asset packs, played end to end.**
