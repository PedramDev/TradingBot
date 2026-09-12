# Research Engine Progress

## Current checkpoint

- Branch: `feature/research-engine`
- Worktree: `C:/Projects/TradingBot/hermes-research`
- Last updated: 2026-09-11
- Active milestone: R3 — JT-PIVOT-001/v1
- Overall status: ACTIVE
- Main Hermes roadmap status: unchanged

## Milestone ledger

| Milestone | Status | Completion date | Evidence | Blocker |
|---|---|---:|---|---|
| R1 — Research Foundation | COMPLETE | 2026-09-11 | `d34427d`, `2d2b87c`; 79 Release tests; native PostgreSQL migration, upgrade, immutability, graph, and concurrency checks. | — |
| R2 — Deterministic Backtest Kernel | COMPLETE | 2026-09-11 | `80985b0`, `10474e3`; 108 Release tests; native PostgreSQL migration and runtime schema verification; final independent review passed. | — |
| R3 — JT-PIVOT-001/v1 | ACTIVE | — | Existing detector and temporal tests are a substantial precursor; full milestone is now being revalidated. | — |
| R4 — Metrics Engine | NOT STARTED | — | Existing R-based calculator is partial and lacks required PnL/cost/breakdown metrics. | R3 gate |
| R5 — First End-to-End Experiment | BLOCKED | — | — | R1–R4 plus approved real dataset |
| R6 — JT-SR-001 | NOT STARTED | — | — | R5 gate and deterministic SR variants |
| R7 — Range Research | NOT STARTED | — | — | R6 gate and deterministic range variants |
| R8 — Pullback Research | BLOCKED | — | — | Full deterministic R8 definition was not present in the supplied instruction |

## Verified baseline before R1 expansion

At commit `e44139c`:

- Release build: passed with 0 warnings and 0 errors.
- Tests: 56 passed, 0 failed, 0 skipped.
- Native PostgreSQL isolated migration/persistence test: passed.
- Runtime database: `trading_bot`.
- Research tables and migration history: verified under schema `research`.
- Research table names were absent from `public`.
- EF model/migration consistency: no pending changes.
- NuGet vulnerability scan: no known vulnerable packages.

This baseline validated the pre-R1 isolated engine, JT-PIVOT detector, replay, preliminary metrics, and persistence. It did not by itself satisfy the expanded R1 record/lifecycle requirements.

## Completed R1 evidence

- Added validated ResearchSource, ResearchClaim, StrategyDefinition, StrategyVersion, DatasetDefinition,
  Experiment, BacktestTrade, BacktestMetric, and ValidationResult records.
- Added deterministic canonical configuration hashing and persisted version/experiment/dataset identity.
- Added cancellation/failure recording while preserving original exception semantics if terminal persistence fails.
- Added transaction-scoped advisory locks and retry-safe idempotency for runs, foundation graphs, and validations.
- Added upgrade-safe R1 migration `20260911084105_R1ResearchFoundation`.
- Enforced legal run lifecycle transitions, terminal-run/evidence immutability, used StrategyVersion immutability,
  experiment/run/validation graph consistency, and run-scoped pivot references at the PostgreSQL boundary.
- Verified migration of a pre-R1 run without destructive backfill.
- Verified runtime state in `trading_bot`: 15 expected tables under `research`, zero Research tables under
  `public`, four R1 constraints, nine R1 triggers, and the expected latest migration.
- Final independent review: passed with no security concerns, logic errors, or suggestions.
- Final Release verification: Domain 18, Application 42, Infrastructure 19; 79 total passed, 0 failed,
  0 skipped. Build had 0 warnings and 0 errors. Format, migration/model consistency, diff checks,
  credential scan, and package vulnerability scan passed.

## Completed R2 evidence

- Added the `deterministic-ohlc-v1` execution model and confirmation-safe `ITradeIntentStrategy` port.
- Wired generated intents through the production research orchestration path to auditable trades,
  R outcomes, aggregate metrics, and transactional persistence. JT-PIVOT-001 remains feature-only.
- Enforced next-candle market entry, expiring limit orders, favorable marketable-open fills, conservative
  intrabar limit timing, deterministic end-of-data closure, and explicit same-bar stop/target policy.
- Added deterministic spread, slippage, commission, and swap attribution with reconciled gross/net PnL.
- Persisted signal/entry/exit sequences and UTC timestamps, order details, requested limit/expiry,
  reference and adjusted prices, exit/ambiguity decisions, holding bars, costs, R, MFE/MAE,
  session, and regime.
- Added run-scoped composite outcome identity and a database FK from outcomes to auditable trades.
  The FK is `NOT VALID` for non-destructive legacy upgrade while still enforcing new rows.
- Verified a pre-R1 orphan outcome survives the migration and the transition FK remains unvalidated.
- Applied migration `20260911202154_R2ExecutionTradeEvidence` to native PostgreSQL database
  `trading_bot`; verified the expected migration, columns, constraints, run-scoped identity, and
  `research`/`public` schema isolation without exposing connection credentials.
- Final independent R2 review passed with no security concerns or logic blockers.
- Final Release verification: Domain 27, Application 61, Infrastructure 20; 108 total passed,
  0 failed, 0 skipped. Build had 0 warnings and 0 errors. Format, EF migration/model consistency,
  `git diff --check`, credential scan, and NuGet vulnerability scan passed.

## Next authorized milestone

R3 — JT-PIVOT-001/v1. Revalidate the existing detector against the approved pivot specification,
complete any remaining strategy-version/evidence integration, and close the R3 gate without adding
JT-SR-001, optimization, broker integration, or live execution behavior.

## Current non-scope

- No JT-SR-001, range, or pullback implementation.
- No parameter optimization.
- No paper, shadow, broker, or live execution integration.

## Research findings

None. Existing fixtures establish software behavior only and are not empirical market evidence.
