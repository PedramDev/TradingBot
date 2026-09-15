# Research Engine Progress

## Current checkpoint

- Branch: `feature/research-engine`
- Worktree: `C:/Projects/TradingBot/hermes-research`
- Last updated: 2026-09-14
- Active milestone: R5 — First End-to-End Experiment
- Overall status: COMPLETE — first approved detector-only real-data experiment executed and replayed
- Main Hermes roadmap status: unchanged

## Milestone ledger

| Milestone | Status | Completion date | Evidence | Blocker |
|---|---|---:|---|---|
| R1 — Research Foundation | COMPLETE | 2026-09-11 | `d34427d`, `2d2b87c`; 79 Release tests; native PostgreSQL migration, upgrade, immutability, graph, and concurrency checks. | — |
| R2 — Deterministic Backtest Kernel | COMPLETE | 2026-09-11 | `80985b0`, `10474e3`; 108 Release tests; native PostgreSQL migration and runtime schema verification; final independent review passed. | — |
| R3 — JT-PIVOT-001/v1 | COMPLETE | 2026-09-12 | `3fd2293`, `9693b0b`; 120 Release tests; persisted parameter/pivot readback and exact replay; native PostgreSQL graph enforcement; final independent review passed. | — |
| R4 — Metrics Engine | COMPLETE | 2026-09-12 | `b288847`; 132 Release tests; complete `r4-v1` metrics and deterministic breakdowns; native PostgreSQL migration and direct target verification; final independent review passed. | — |
| R5 — First End-to-End Experiment | COMPLETE | 2026-09-14 | Approved detector-presence question executed on immutable XAUTUSDT M15 data; persisted evidence replayed exactly; reports reproduced byte-for-byte on retry. | — |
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

## Completed R3 evidence

- Kept `JT-PIVOT-001/v1` detector-only and reserved its identity against order-generating strategy
  adapters; injected intent strategies now carry their own persisted strategy/ruleset attribution.
- Added parameter-aware exact replay that re-derives the complete event sequence and rejects missing,
  additional, reordered, fabricated, non-UTC, candle-inconsistent, or invalid graph evidence.
- Added completed-run evidence readback that reconstructs validated `PivotParameters` and every persisted
  Minor/Major pivot field for deterministic replay.
- Mapped both run-scoped pivot self-references in EF and added migration
  `20260912064544_R3PivotReplayIntegrity` with supporting indexes and legacy-safe graph enforcement.
- Verified generated Minor/Major persistence/readback/replay, direct invalid graph insertion, referenced
  Minor update rejection, and preservation of legacy `NOT VALID` reference constraints on native PostgreSQL.
- Applied the R3 migration to native PostgreSQL database `trading_bot`; directly verified the current
  migration, graph indexes, trigger, foreign keys, and `research`/`public` schema isolation without
  exposing connection credentials.
- Final independent R3 review passed with no security concerns or logic blockers.
- Final Release verification: Domain 27, Application 69, Infrastructure 24; 120 total passed,
  0 failed, 0 skipped. Build had 0 warnings and 0 errors. Format, EF migration/model consistency,
  `git diff --check`, credential scan, and NuGet vulnerability scan passed.

## Completed R4 evidence

- Added versioned `r4-v1` metrics over auditable trades: TradeCount, GrossPnL, NetPnL, WinRate,
  PayoffRatio, ProfitFactor, Expectancy, MaxDrawdown, AverageR, MedianR, MAE, MFE, and all four
  explicit cost totals.
- Defined and tested Net-PnL outcome classification, R-based payoff/expectancy, Net-PnL drawdown,
  deterministic tie ordering, scale-12 canonicalization, empty/all-win/all-loss behavior, and explicit
  null representation for undefined loss-dependent ratios.
- Added deterministic, independent Overall, Symbol, Timeframe, Session, Regime, and CalendarYear
  projections with stable row identities, explicit `Unknown` buckets, and UTC exit-year assignment.
- Wired the production research orchestrator to emit the complete projection and made persistence reject
  incomplete, reordered, modified, negative-cost, or unreconciled metric evidence before database access.
- Added migration `20260912103514_R4DeterministicMetrics`; preserved overlapping legacy metric rows,
  made undefined values nullable, and added concurrent natural-identity uniqueness for `r4-v1` rows.
- Applied the R4 migration to native PostgreSQL database `trading_bot`; directly verified the expected
  migration, nullable metric values, partial expression index, and `research`/`public` schema isolation
  without exposing connection credentials.
- Final independent R4 review passed with no security concerns or logic blockers.
- Final Release verification: Domain 27, Application 77, Infrastructure 28; 132 total passed,
  0 failed, 0 skipped. Build had 0 warnings and 0 errors. Format, EF migration/model consistency,
  `git diff --check`, credential scan, and NuGet vulnerability scan passed.

## R5 first experiment

The R5 real-dataset gate is satisfied. The approved Binance Spot XAUTUSDT M15 dataset covers
`[2026-06-01T00:00:00Z, 2026-09-01T00:00:00Z)` with 8,832 closed candles. It is persisted under
dataset definition `de0166dd-a807-5ac6-bb96-836c156ced3e`, version
`binance-spot-xautusdt-15m-20260601-20260901-v1`, with SHA-256 content hash
`74926f08e8ccdc906c1d23ce5c53c86cea2a99b66468b3b1f4482e5faf1da0bc`.

The first explicitly configured R5 experiment is complete. It used `R5.EXPERIMENT.V1` in
`DETECTOR_ONLY` mode with `JT-PIVOT-001/v1`, feature version `JT-PIVOT-001-FEATURES-V1`,
`PivotParameters.Default`, no parameter search, no comparator, no random seed, and no injected
`ITradeIntentStrategy`. The full dataset was loaded for warm-up; confirmed events were assigned by
`ConfirmationTimeUtc` to training `[2026-06-01, 2026-08-01)` and untouched validation
`[2026-08-01, 2026-09-01)`.

Run `bd8d21b6-c9c5-4b28-88b7-26dc9bd05de9` persisted 2,543 pivots: 1,705 training and 838
validation confirmations. Dataset identity, canonical configuration, replay, and causality gates passed.
The validation decision is `Passed` and claim `bcbe3aa5-94e0-473f-a018-7c81e9bf580c` is `Supported`.
Trade count, gross/net PnL, and all costs are zero by construction because the detector emits no trade
intents. This is not profitability evidence. See `docs/R5_FIRST_EXPERIMENT.md`.

No next Research milestone has been started or implicitly authorized.

## Completed R5 dataset-ingestion checkpoint

- Imported the approved June, July, and August 2026 Binance Spot public archive objects without
  fabricating, interpolating, or changing provider candles.
- Verified every published archive SHA-256 before parsing and retained each object path and checksum
  in deterministic source provenance and the canonical dataset manifest.
- Persisted exactly 8,832 XAUTUSDT M15 candles with zero-based contiguous sequence, exact 15-minute
  spacing, UTC half-open intervals, decimal OHLCV values, and one immutable dataset version.
- Verified exact first/last opens, zero duplicates, zero gaps, zero invalid OHLC rows, zero invalid
  intervals, zero null required values, and independent reproduction of the dataset content hash.
- Verified retry-safe import from a freshly rebuilt equivalent dataset, retaining the originally
  persisted acceptance timestamps without duplicating or mutating accepted content.
- Added migration `20260914111500_R5AcceptedDatasetImmutability` for unique open-time identity and
  PostgreSQL rejection of accepted candle, dataset-definition, and source-provenance mutation.
- Applied the migration and imported the dataset into native PostgreSQL database `trading_bot` under
  the `research` schema; no Research migrations remain pending and the EF model matches the snapshot.
- Final Release verification: Domain 27, Application 82, Infrastructure 31; no failures or skips.
  Format, migration/model consistency, `git diff --check`, archive checksums, idempotency, and runtime
  immutability checks passed.

## Current non-scope

- No JT-SR-001, range, or pullback implementation.
- No parameter optimization.
- No paper, shadow, broker, or live execution integration.

## Research findings

- On the approved immutable XAUTUSDT M15 dataset, fixed `JT-PIVOT-001/v1` generated 838 causally
  confirmed pivots in the untouched August 2026 holdout. This supports only the approved
  detector-presence claim.
- The experiment generated no trade intents or trades and provides no evidence about profitability,
  expectancy, edge, execution quality, or live-trading suitability.
