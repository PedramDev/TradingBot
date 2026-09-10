# Hermes Phase Command Template

Use this when starting a later phase.

```text
Read:
- .hermes.md
- docs/MASTER_SPEC.md
- docs/ARCHITECTURE.md
- docs/ROADMAP.md
- docs/DOMAIN_MODEL.md
- docs/STRATEGY_RULES.md
- docs/TESTING.md
- docs/RESEARCH.md
- docs/DEFINITION_OF_DONE.md
- docs/DECISIONS.md

We are implementing ONLY phase P__ — <PHASE NAME>.

Do not continue to later phases.

Before code:
1. State the precise scope.
2. Give deterministic/mathematical definitions for the concepts in this phase.
3. List configurable parameters.
4. Identify edge cases.
5. Identify look-ahead/data-leakage risks.
6. Define acceptance tests.

Then:
1. Implement the smallest correct solution.
2. Add unit tests.
3. Add PostgreSQL integration tests only where DB behavior matters, using the native local PostgreSQL service and an isolated test database. Do not use Docker/Testcontainers.
4. Run the full relevant test suite.
5. Fix regressions.
6. Update ROADMAP.md.
7. Update STRATEGY_RULES.md if definitions changed.
8. Append relevant decisions to DECISIONS.md.
9. Verify DEFINITION_OF_DONE.md.
10. Create a phase-specific Git commit only when done.

Report:
- definitions chosen
- files changed
- tests/results
- assumptions
- known limitations
- any hypothesis that remains unvalidated

C#/.NET 10/PostgreSQL only.
No Python.
No Docker/Testcontainers for local development or tests. Docker is production/deployment-only.
Do not silently convert heuristic scores into probabilities.
Do not use future information.
Do not automatically start the next phase.
```
