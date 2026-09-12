# Research Engine — Independent Workstream

## Scope and isolation

This document governs the `feature/research-engine` worktree only. The main development roadmap remains unchanged.

The Research Engine is a research-only modular boundary consisting of:

- `Research.Domain` — closed-candle, pivot, run, outcome, and metric values.
- `Research.Contracts` — local candle-source, result-store, clock, request, and result ports.
- `Research.Application` — deterministic JT-PIVOT-001 detection, sequential replay, metrics, and run orchestration.
- `Research.Infrastructure` — EF Core/Npgsql persistence and local PostgreSQL adapters.

The module has no dependency on Hermes Core, Live Execution, a broker adapter, or exchange SDKs. It creates no orders. Integration with a changing shared Core must be implemented later through adapters to the local contracts.

## JT-PIVOT-001/v1

- `StrategyCode`: `JT-PIVOT-001`
- `RulesetVersion`: `1`
- `LifecycleStatus`: `Research`
- `LiveEligible`: `false`

### Parameters

Every run persists all parameters as JSON:

| Parameter | Default | v1 constraint |
|---|---:|---|
| `LeftWindow` | 3 | 2 through 5 |
| `RightWindow` | 3 | 2 through 5 |
| `MinimumRetracement` | 0.38 | 0.30, 0.35, 0.38, 0.40, or 0.50 |
| `MacdFast` | 12 | positive and less than `MacdSlow` |
| `MacdSlow` | 26 | greater than `MacdFast` |
| `MacdSignal` | 9 | positive |
| `TiePolicy` | `RejectTies` | fixed in v1 |
| `OutsideBarPolicy` | `Reject` | fixed in v1 |

Changing either fixed policy requires a new ruleset version.

### Input validation

Input consists only of closed, UTC `ResearchCandle` values. A candle rejects invalid OHLC values, negative sequence/volume, non-UTC timestamps, and a close time that does not follow its open time. The detector additionally requires one symbol/timeframe and strictly increasing sequence and close time. Gap detection remains a dataset/market-data responsibility.

### Minor pivots

At candidate position `i`, a high is emitted only when its high is strictly greater than every high in the complete left/candidate/right window. A low is emitted only when its low is strictly less than every low in that complete window. Equality anywhere rejects that side. If both conditions hold for an outside bar, neither side is emitted.

The occurrence belongs to the candidate candle. The event is confirmed only on the closing candle at `i + RightWindow`. Candidates without complete left history are ineligible. Candidates without complete right history remain pending in a stream and emit nothing at end-of-data.

Pivot IDs are deterministic SHA-256-derived UUIDs over ruleset identity, symbol, timeframe, occurrence close time, kind, and level. Random UUID generation is not used for pivot identity.

### Major classification

A Major event is separate and immutable; it references its Minor event through `BasePivotId`.

The previous wave starts at the immediately preceding confirmed opposite Minor pivot. Major classification is unavailable without that pivot or a positive wave amplitude.

For a high, retracement is first observed when a later closed candle low is at or below:

`PivotHigh - MinimumRetracement * WaveAmplitude`

For a low, retracement is first observed when a later closed candle high is at or above:

`PivotLow + MinimumRetracement * WaveAmplitude`

MACD operates on closes. Each EMA is seeded by the SMA of its first `N` valid inputs and then uses `alpha = 2 / (N + 1)`. Signal EMA is seeded from the first `MacdSignal` valid MACD values. Zero histogram is neutral.

A high requires a positive histogram observation in its upward wave and the first later negative observation. A low requires a negative observation in its downward wave and the first later positive observation.

Major confirmation is the latest of Minor confirmation, retracement observation, and opposite MACD-sign observation. No Major event is emitted if either later condition never occurs.

## Sequential backtest semantics

Historical candles are loaded once for the requested range and replayed in memory. At a candle close, the kernel exposes only pivot events whose `ConfirmationTimeUtc` is less than or equal to that market clock. It never exposes a pivot at occurrence time merely because an offline detector can inspect the complete dataset. Replay accepts the exact persisted `PivotParameters`, re-derives the complete JT-PIVOT-001/v1 event sequence, and rejects missing, additional, reordered, fabricated, or candle-inconsistent events before producing frames.

JT-PIVOT-001 itself produces features only and never emits a trade intent. Research strategies can be injected through the local `ITradeIntentStrategy` contract. Such an adapter must declare its own non-detector strategy/ruleset identity; it cannot claim `JT-PIVOT-001`. The orchestrator invokes that contract once per confirmation-safe frame, attributes the run to the declared strategy while retaining detector identity in canonical configuration and pivot evidence, and rejects intents that do not identify the current run, candle sequence, and candle close. No broker or live-order path exists.

## Deterministic execution semantics — `deterministic-ohlc-v1`

- Market intents emitted at a closed signal candle enter only at the next candle open. A final-candle signal therefore cannot enter.
- Limit intents become active on the next candle for exactly `EntryExpiryBars` candles. If the limit is marketable at a candle open, it fills at that open, including deterministic favorable gap improvement. Otherwise, an OHLC touch fills at the requested limit.
- OHLC data cannot reveal whether a stop or target happened before or after an intrabar limit fill. Consequently, an intrabar fill becomes effective at that candle's close and stop/target, excursion, exposure, and holding-bar evaluation begins on the following candle. An intrabar touch on the final candle produces no executable trade. A marketable-at-open limit fill uses the open timestamp and can evaluate its entry candle because the open precedes that candle's range.
- When stop and target are both touched on an eligible candle, the persisted `IntrabarAmbiguityPolicy` deterministically selects `StopFirst` or `TargetFirst`; unknown enum values are rejected.
- An open position at the end of the dataset closes at the final completed candle close with `ExitReason = EndOfData`.
- Input candles and trade intents are strictly validated and processed in sequence order. Strategy implementations receive one frame at a time, and the execution kernel accepts only signals tied to a closed candle.
- `SpreadPerUnit` is charged once per round trip. Slippage and commission are charged per side, and swap is charged per held bar. `GrossPnl` is computed from unadjusted reference fills; `NetPnl` subtracts every separately persisted cost. `EntryPrice` and `ExitPrice` include the adverse spread and slippage adjustments for auditability.
- Every persisted trade includes run/trade identity, signal/entry/exit sequence and UTC time, requested order behavior, reference and adjusted prices, quantity, stop, target, gross/net PnL, cost decomposition, R result, MFE/MAE, holding bars, ambiguity decision, session, and regime.

The execution-model version, canonical cost model, ambiguity policy, execution strategy/ruleset version, detector code/ruleset version, dataset version, feature version, parameters, and optional seed participate in the run configuration identity and are persisted with the run or its pivot evidence.

## Baseline metric definitions

Metrics are deterministic over realized `TradeOutcome` values expressed in R:

- `TradeCount`: number of outcomes.
- `WinRate`: positive-R outcomes divided by all outcomes; break-even trades remain in the denominator.
- `AverageWinR`: mean of positive outcomes, or zero when absent.
- `AverageLossR`: signed mean of negative outcomes, or zero when absent.
- `ExpectancyR`: arithmetic mean of all outcomes.
- `ProfitFactor`: gross positive R divided by absolute gross negative R; null when there is no gross loss.
- `MaximumDrawdownR`: largest peak-to-subsequent-trough decline in cumulative realized R, with initial equity and peak equal to zero.
- `LongestLosingStreak`: longest consecutive sequence of negative outcomes; zero/break-even resets the streak.
- `Exposure`: union of trade-open time intervals divided by the explicit observation interval, so overlapping trades are not double-counted.
- `RecoveryFactor`: net realized R divided by maximum drawdown R; null when drawdown is zero.
- `AverageMfeR` / `AverageMaeR`: means of non-negative favorable/adverse R magnitudes.
- `AverageTimeInTrade`: mean exit-minus-entry duration.

An empty outcome set returns zero-valued count/rate/averages/drawdown/exposure and null profit/recovery factors. Sharpe and Sortino are intentionally excluded until a return sampling convention is approved.

## PostgreSQL persistence

EF Core and Npgsql map a dedicated `research` schema with:

- `candles`
- `backtest_runs`
- `pivot_events`
- `trade_outcomes`
- `backtest_metrics`
- `research_sources`, `research_claims`, `strategy_definitions`, and `strategy_versions`
- `dataset_definitions`, `experiments`, and `validation_results`
- `backtest_trades` and `metric_values`

Candle dataset/symbol/timeframe/sequence and dataset/symbol/timeframe/close-time keys are unique. Historical reads are ordered bulk range queries rather than per-candle queries. Each run stores dataset/feature/ruleset identity, exact parameter JSON, UTC range and timestamps, lifecycle/live eligibility, and optional seed. Result writes are transactional. `IBacktestEvidenceReader` reconstructs completed-run detector parameters and every persisted pivot field for deterministic replay. EF maps both run-scoped pivot self-references; PostgreSQL additionally checks new Minor/Major graph rows while legacy constraints remain non-destructive and unvalidated.

The migration is managed with the repository-local `dotnet-ef` tool.

## Verification commands

```bash
dotnet tool restore
dotnet build ResearchEngine.slnx
dotnet test ResearchEngine.slnx
```

PostgreSQL integration tests require a native local PostgreSQL admin connection in `RESEARCH_TEST_ADMIN_CONNECTION`. The harness accepts only `localhost`, `127.0.0.1`, or `::1`, creates a unique `tradingbot_test_<suffix>` database, applies migrations, and drops it in cleanup. Without that secret, database-dependent tests are reported as skipped; model and safety tests still run. Docker, Testcontainers, SQLite, development databases, and production hosts are not used.
