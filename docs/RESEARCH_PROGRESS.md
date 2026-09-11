# Research Engine Progress

## Current checkpoint

- Branch: `feature/research-engine`
- Worktree: `C:/Projects/TradingBot/hermes-research`
- Last updated: 2026-09-11
- Active milestone: R1 — Research Foundation
- Overall status: ACTIVE
- Main Hermes roadmap status: unchanged

## Milestone ledger

| Milestone | Status | Completion date | Evidence | Blocker |
|---|---|---:|---|---|
| R1 — Research Foundation | ACTIVE | — | Existing Research projects, PostgreSQL schema, pivot/kernel/metric baseline; R1 audit found missing provenance/version/experiment/lifecycle records. | — |
| R2 — Deterministic Backtest Kernel | NOT STARTED | — | Existing sequential replay is a partial precursor only. | R1 gate |
| R3 — JT-PIVOT-001/v1 | NOT STARTED | — | Existing detector and temporal tests are a substantial precursor; full milestone is revalidated after R2. | R2 gate |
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

This baseline validates the existing isolated engine, JT-PIVOT detector, replay, preliminary metrics, and persistence. It does not satisfy the expanded R1 record/lifecycle requirements.

## Active R1 gaps

- Add ResearchSource and ResearchClaim provenance.
- Add StrategyDefinition and immutable StrategyVersion.
- Add immutable DatasetDefinition manifest/checksum.
- Add Experiment and ValidationResult.
- Expand run identity/lifecycle with deterministic configuration hash, failure state, and idempotency.
- Add complete BacktestTrade and extensible BacktestMetric records.
- Add repositories, EF mappings, migration constraints, and PostgreSQL immutability enforcement.
- Prove cancellation and retry behavior.

## Current non-scope

- No R2 cost/execution expansion before R1 passes.
- No JT-SR-001, range, or pullback implementation.
- No parameter optimization.
- No paper, shadow, broker, or live execution integration.

## Research findings

None. Existing fixtures establish software behavior only and are not empirical market evidence.
