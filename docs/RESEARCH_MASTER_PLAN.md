# Research Engine Master Plan

## Authority and scope

This plan governs the independent Research Engine workstream on `feature/research-engine`. It is an explicitly authorized exception to the sequencing in the main `docs/ROADMAP.md`; it does not change that roadmap's statuses or authorize changes to Hermes Core, Live Execution, or broker adapters.

The Research Engine remains research-only. A detector, experiment, or favorable result cannot place orders or become live-eligible. Promotion beyond research requires a separate explicit decision and the progression documented in `MASTER_SPEC.md`.

## Permanent invariants

- Process only closed candles and use UTC internally.
- Advance a sequential market clock; expose no event or higher-timeframe fact before it is knowable.
- Make every rule, parameter, cost assumption, dataset, version, and random seed auditable.
- Produce deterministic results for identical versioned inputs and seed.
- Treat discretionary or unsupported market claims as hypotheses, not encoded truths.
- Keep Research code isolated from Live Execution.
- Use PostgreSQL database `trading_bot`, named connection string `TradingBotDb`, and schema `research` without changing the shared connection string search path.
- Keep native PostgreSQL integration tests isolated in guarded `tradingbot_test_<id>` databases.
- Never commit credentials.

## Milestones

| Milestone | Scope | Deterministic gate | Status |
|---|---|---|---|
| R1 — Research Foundation | Provenance, claims, strategy definitions and immutable versions, dataset definitions, experiments, run/trade/metric/validation records, repositories, lifecycle, failure handling, idempotency, and deterministic configuration hashing. | Release build and all tests pass; native PostgreSQL migration/persistence and EF model consistency pass. | ACTIVE |
| R2 — Deterministic Backtest Kernel | Event-driven closed-candle replay, future-data boundary, seeded execution model, bid/ask, spread, commission, slippage, swap, MAE/MFE, cancellation, reproducible metadata. | Replay, identity, look-ahead, and cost-model tests pass. | NOT STARTED |
| R3 — JT-PIVOT-001/v1 | Authorized deterministic Minor/Major pivot detector with confirmation semantics, retracement, and MACD. | Detector is deterministic, persisted, replayable, and test-complete. | NOT STARTED (substantial baseline already exists; gate is re-evaluated after R2) |
| R4 — Metrics Engine | Reusable trade/PnL/R/cost metrics and deterministic symbol, timeframe, session, regime, and calendar-year breakdowns. | Metrics are deterministic and independently tested. | NOT STARTED (partial baseline exists) |
| R5 — First End-to-End Experiment | Execute one approved real-dataset JT-PIVOT research question with complete provenance and machine/human reports. | One complete reproducible question executes end to end. | BLOCKED until R1–R4 pass and an approved dataset is available |
| R6 — JT-SR-001 | Shared-pivot-based support/resistance clustering, ATR-normalized zones, touches, breaks, retests, age, strength, and role reversal as versioned hypotheses. | Deterministic detector and executable experiments. | NOT STARTED |
| R7 — Range Research | JT-RANGE-MR-001, then JT-RANGE-BO-001, using shared Pivot/SR/ATR/structure primitives and testing rather than hard-coding empirical claims. | Range hypotheses can be quantitatively accepted or rejected. | NOT STARTED |
| R8 — Pullback Research | Pullback research milestone named by the authorization. Detailed scope beyond the supplied truncated instruction must come from an unambiguous repository definition or later owner input. | To be defined before implementation; no discretionary rule will be invented. | BLOCKED BY DEFINITION |

## R1 acceptance contract

R1 is complete only when all named records are strongly typed and persisted:

- `ResearchSource`
- `ResearchClaim`
- `StrategyDefinition`
- `StrategyVersion`
- `DatasetDefinition`
- `Experiment`
- `BacktestRun`
- `BacktestTrade`
- `BacktestMetric`
- `ValidationResult`

The implementation must additionally prove cancellation propagation, durable failure state, retry-safe idempotency, canonical SHA-256 configuration hashes, immutable used strategy versions, immutable completed runs and their evidence, legal lifecycle transitions, and native PostgreSQL schema behavior.

## R2 acceptance contract

The execution model is independent from strategy detection. Orders are simulated research artifacts only. Prices and costs must be derived from explicit bid/ask, spread, commission, slippage, and swap policies. Any stochastic policy requires an explicit persisted seed. Ambiguous OHLC execution must use a named deterministic policy.

## R3 acceptance contract

`JT-PIVOT-001/v1` remains a detector, never an order generator. Defaults are LeftWindow 3, RightWindow 3, RejectTies, MinimumRetracement 0.38, and MACD 12/26/9. Occurrence and confirmation remain separate; no Major event exists until every condition is knowable.

## R4 acceptance contract

Metrics include TradeCount, GrossPnL, NetPnL, WinRate, PayoffRatio, ProfitFactor, Expectancy, MaxDrawdown, AverageR, MedianR, MAE, MFE, SpreadCost, CommissionCost, SlippageCost, and SwapCost. Breakdowns must be reproducible by symbol, timeframe, session, regime, and calendar year.

## R5 data and evidence policy

A real experiment requires an approved dataset with stable identity, source provenance, UTC semantics, coverage, immutable checksum/manifest, and documented quality checks. No profitability or predictive-value conclusion may be reported from synthetic fixtures. Reports must identify the claim, strategy/config hash, dataset, run, validation method, metrics, limitations, and code version.

## Later-strategy policy

R6 and later may reuse only gate-complete shared primitives. Article statements and common trading lore remain hypotheses. Undefined break, retest, range, structure, and pullback semantics must be represented as explicit research variants or treated as blockers; they must not be silently selected.

## Promotion safety

Research evidence can classify a hypothesis as rejected, inconclusive, or promising. It cannot authorize paper, shadow, or live execution. Live integration remains prohibited in this workstream unless separately and explicitly authorized.
