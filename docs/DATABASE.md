# PostgreSQL Design

PostgreSQL is the primary persistent store.

## Principles

- UTC timestamps
- raw market data separated from derived/research data
- immutable/reproducible raw history where possible
- explicit provider/source metadata
- unique constraints for idempotency
- version every derived definition and research run
- do not couple domain logic to EF entities
- migrations are generated/managed through the chosen .NET migration workflow

## Initial tables

### instruments
Suggested:
- id
- venue
- symbol
- base_asset
- quote_asset
- instrument_type
- price_tick
- quantity_step
- active

Unique:
(venue, symbol, instrument_type)

### candles
Suggested:
- instrument_id
- timeframe
- open_time_utc
- close_time_utc
- open
- high
- low
- close
- volume
- provider
- source_version
- ingested_at_utc

Primary/unique logical key:
(instrument_id, timeframe, open_time_utc, provider)

Indexes:
- (instrument_id, timeframe, open_time_utc)
- BRIN may be evaluated later for very large append-only datasets, only after measurement.

Do not add TimescaleDB initially unless benchmark/operations justify it.

## P4 derived zone tables

### supply_demand_zones

Mutable current snapshots of P3 candidates under P4 freshness analysis. The
natural identity includes instrument, timeframe, provider, type, pattern,
arrival/base/departure coordinates, bounds, creation/confirmation times,
P1/P3/P4 versions, and all effective P1/P3 detector options. Snapshot
fields include bounds, pattern timestamps, state, touch count, maximum typed
penetration, freshness, age, and invalidation time.

### zone_events

Append-only Activated, FirstTouch, Retested, GapThrough, and Invalidated events.
Identity is `(zone_id, kind, available_at_utc)`. EF rejects tracked mutation and
a PostgreSQL trigger rejects UPDATE or DELETE bypasses. Event availability is
the triggering candle close and includes touch/contact/penetration metadata.

P4 persistence bulk-loads existing identities per result and never queries once
per candle inside analysis. Replays update snapshots and insert only missing
events, providing restart-safe idempotency.

## Derived/research tables (later phases)

- swings
- additional swing/zone relationship persistence if later required
- gaps
- liquidity_levels
- liquidity_events
- market_states
- setups
- setup_feature_snapshots
- decisions
- trade_plans
- simulated_orders
- simulated_fills
- trades
- trade_outcomes
- backtest_runs
- backtest_metrics
- strategy_versions
- feature_versions
- dataset_versions
- audit_events

Do not create all tables in P0 if they are unused.

## Backtest run identity

Every backtest should eventually persist:
- RunId
- StrategyVersion
- FeatureVersion
- DatasetVersion
- Config/parameter snapshot
- Instruments
- Date range
- Timeframes
- Cost model
- Execution model
- Random seed if randomness exists
- Git commit/hash when available
- StartedAt/CompletedAt
- Status
- Metrics

## Access strategy

Use EF Core for:
- configuration/domain persistence
- metadata
- setup/trade/audit records
- ordinary CRUD

Use optimized Npgsql/Dapper paths for:
- large candle imports
- large historical reads
- batch writes
only where profiling supports it.

## Test policy

DB-dependent logic must run against the real native PostgreSQL service installed on the Windows development machine.

Integration tests must never use `trading_bot` or any production database. The test harness should create an isolated database (for example `tradingbot_test_<run-id>`), apply EF Core migrations, run the test scope, and drop the database afterward. A reusable reset mechanism may be added later if it preserves isolation.

Do not use Testcontainers or Docker for local tests. Do not claim PostgreSQL correctness from SQLite tests.


## Local database topology

Recommended native PostgreSQL databases:

- `trading_bot` — local manual/development application data
- `tradingbot_test_<run-id>` — short-lived integration-test database

Connection strings use standard .NET configuration. `appsettings.Development.json` defines the non-secret native-local `ConnectionStrings:TradingBotDb` fallback; IntegrationTests has a separate `ConnectionStrings:TestAdmin`. `ConnectionStrings__TradingBotDb`, other environment variables, and user-secrets may override JSON through normal .NET precedence. Do not commit passwords, and do not place the passwordless local administrator connection in Production appsettings.

A test-admin connection may point to the local PostgreSQL server/default admin database solely to create/drop isolated test databases. The harness must guard against destructive operations when the target name does not match the configured test naming convention.
