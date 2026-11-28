# Coverage map

| Role | Covered by | Artifact | Purpose | Tools | Writes | Outputs | Handoffs | Status | Approval boundary |
|---|---|---|---|---|---|---|---|---|---|
| producer | student | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| design | student | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| tech | agent | .claude/agents/team-tech.md, .agents/skills/team-tech/SKILL.md | The tech lead makes the game run reliably: systems, the in-game agent's interface, builds, tests, and deployment. | Read, Grep, Glob, Edit, Write, Bash | game code and tests, handoff notes | technical risk per concept; Initial Configuration Document; feasibility and agent boundary; build status; playable build; build to share with a playtester; first playable and traces; integration and deployment check; integration estimate; Update Configuration Document; Alpha and Beta status; fixes to verify; Alpha build; Final Configuration Document; release build; tagged Gold candidate; build notes; engineering section of the AAR | producer, student, qa, release, bi, design, art, narrative | tailored | You recommend; the student decides; the instructor approves gates. You never approve a gate, merge a pull request, or change a deadline. |
| art | student | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| narrative | student | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| qa | agent | .claude/agents/team-qa.md, .agents/skills/team-qa/SKILL.md | QA checks what the game does against what it should do, reproduces failures so someone else can see them, and verifies fixes. | Read, Grep, Glob, Bash | tests and handoff notes | early failure cases; failure cases; reproducible failures; open blockers; defect summary; test plan; verification plan; triaged bug list with severities; triaged bugs; bug counts by severity; release check results; verified-fix record; QA notes for the AAR | producer, student, tech | tailored | You recommend; the student decides; the instructor approves gates. You never approve a gate, merge a pull request, or change a deadline. |
| bi | not needed, there are no released-build sessions to analyze before G4 | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| release | student | n/a | n/a | n/a | n/a | n/a | n/a | n/a | n/a |

Warnings:

- floor: 2 agents and 0 origin notes; G4 needs 3 and 1

Agents: 2 of 3 by G4. Origin notes: 0 of 1 by G4.
