# Architecture

## Architectural style

Use a Modular Monolith first.

Suggested solution layout:

```text
TradingBot.sln

src/
  TradingBot.Domain/
  TradingBot.MarketData/
  TradingBot.Analysis/
  TradingBot.Strategy/
  TradingBot.Backtesting/
  TradingBot.Infrastructure/
  TradingBot.Worker/
  TradingBot.Api/

tests/
  TradingBot.UnitTests/
  TradingBot.IntegrationTests/
  TradingBot.BacktestTests/
```

Avoid premature microservices.


## Environment topology

### Local Development (Windows native)

```text
Hermes / IDE
  -> dotnet CLI
  -> local application processes
  -> PostgreSQL Windows Service
     |- trading_bot
     `- isolated tradingbot_test_<run-id> databases
```

Docker is intentionally absent from the local development/test path.

### Production

```text
Docker / Docker Compose (or later orchestrator)
  |- TradingBot.Api container
  |- TradingBot.Worker container
  `- PostgreSQL container OR external/managed PostgreSQL
```

Whether PostgreSQL itself is containerized in production is a deployment decision and does not affect domain/application code.

## Dependency direction

Recommended:

```text
Domain
  ↑
Analysis
  ↑
Strategy

Domain
  ↑
Backtesting

Domain
  ↑
Infrastructure (implements ports/interfaces)

Analysis
  ↑
Infrastructure (derived-result persistence adapters only)

Api / Worker
  -> composition root
  -> orchestrates modules
```

Domain should not depend on EF Core, exchange SDKs, ASP.NET Core, or PostgreSQL details.
Analysis remains pure and does not depend on Infrastructure. Infrastructure may
reference immutable Analysis outputs when implementing a persistence adapter;
EF entities and repositories must not leak back into Analysis.

## Module responsibilities

### TradingBot.Domain
Contains stable domain concepts:
- Candle
- Symbol
- Market
- Timeframe
- Swing
- Zone
- LiquidityLevel
- Gap
- Setup
- Decision
- TradePlan
- Order/Position domain states
- reason codes
- domain events/value objects

### TradingBot.MarketData
- provider interfaces
- candle ingestion
- data validation
- normalization
- timeframe aggregation/resampling
- provider timestamp semantics
- duplicate/missing detection

### TradingBot.Analysis
Pure/deterministic analytical logic:
- candle features
- ATR/volatility
- swings
- structure
- market regime
- liquidity
- supply/demand
- gap
- FTB/freshness
- spike/displacement
- rejection/acceptance
- approach/compression

### TradingBot.Strategy
- pure deterministic P12 setup generation from Analysis outputs
- immutable setup snapshots/events and canonical setup identity
- hard filters
- scoring
- ranking
- decision
- risk/reward gate
- reason codes

The initial Strategy implementation is analytical-only and depends on Domain and
Analysis. P12 owns deterministic setup lifecycles. P13 consumes provenance-safe
P9/P10 evidence and manifested point-in-time P11 context to apply a directional
hard gate, explicit three-family scoring, NoTrade reasons, and source-isolated
ranking. P14 consumes one exact P13 decision and constructs an immutable,
deterministic DecisionClose/zone-distal/FixedR trade plan with explicit risk-capital
and valuation inputs, an RR gate, and optional downward quantity-step rounding.
Strategy does not reference Infrastructure, EF Core, PostgreSQL, backtesting,
execution, account state, or portfolio state. Persistence remains a later explicit
contract.

### TradingBot.Backtesting
- sequential event engine
- replay
- simulated execution
- outcome calculation
- MFE/MAE
- metrics
- ambiguity policies
- research run orchestration

### TradingBot.Infrastructure
- PostgreSQL
- repositories
- migrations
- exchange/provider adapters
- serialization
- external APIs
- structured logging integration

### TradingBot.Worker
Long-running workloads:
- market ingestion
- analysis
- paper/shadow mode
- scheduled research tasks

### TradingBot.Api
- read-only/research API initially
- backtest management endpoints
- chart/debug data
- setup inspection
- health/metrics
- live execution control only in later approved phases

## Performance strategy

Do not micro-optimize early.

For backtests:
1. query the required candle range efficiently
2. stream or bulk-load into an in-memory sequential representation
3. execute the event loop in process
4. batch/write results

Never issue one SQL query per candle.

EF Core is preferred for domain persistence and normal CRUD.
Use Dapper/raw Npgsql for proven high-volume paths only after profiling.

## Event model

Important events may include:
- CandleClosed
- SwingConfirmed
- BosDetected
- ChochDetected
- ZoneCreated
- ZoneApproached
- ZoneTouched
- ZoneInvalidated
- LiquiditySwept
- GapCreated
- GapFilled
- SetupCreated
- SetupTriggered
- SetupRejected
- TradePlanned
- OrderSubmitted
- OrderFilled
- TradeClosed

The initial implementation does not require a distributed message bus.
In-process domain/application events are enough.

## Determinism

Given:
- same dataset version
- same strategy version
- same feature version
- same config
- same execution model seed/policy

the backtest must produce the same result.
