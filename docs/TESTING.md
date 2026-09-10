# Testing Strategy

## Test layers

### Unit tests
For deterministic:
- candle validation
- ATR/features
- swing detection
- structure
- zone logic
- FTB
- liquidity
- scoring
- risk math
- state transitions

### Integration tests
Use the native PostgreSQL Windows service. Docker/Testcontainers are intentionally not part of local tests.

Each integration-test run must use an isolated database such as `tradingbot_test_<run-id>` and must never target `tradingbot_dev` or production.

Recommended lifecycle:
1. Connect using a local test-admin connection supplied through user-secrets/environment.
2. Generate a safe unique database name with an enforced `tradingbot_test_` prefix.
3. Create the database.
4. Apply EF Core migrations.
5. Run integration tests.
6. Drop the database in teardown/finally.

Test:
- repositories
- uniqueness/idempotency
- migrations
- timestamp behavior
- transaction behavior
- high-volume persistence paths where relevant

### Backtest regression tests
Small deterministic candle sequences with known expected outcomes.

### Golden scenario tests
Curated chart/candle examples with agreed expected annotations.

## Required temporal tests

For every rule that requires confirmation:
- assert it is NOT visible before confirmation
- assert it becomes visible exactly when enough data exists
- assert backtest does not rewrite history

Important targets:
- swing confirmation
- BOS/CHoCH
- gap fill
- zone first touch
- multi-timeframe alignment

## Determinism

Same inputs/config/version must return byte/logically equivalent outcomes where practical.

If randomized slippage/Monte Carlo is used:
- seed must be explicit
- seed stored in run metadata

## Edge cases

Include:
- zero-range candle
- gaps in timestamps
- duplicate candles
- out-of-order data
- equal prices
- decimal boundary cases
- insufficient warm-up
- daylight-saving boundaries at display layer
- provider timestamp conventions
- zone touched exactly at boundary
- simultaneous stop/target within OHLC bar

## Test naming

Prefer behavior-oriented names:

`CalculateAtr_WhenHistoryIsInsufficient_ReturnsNotReady`
`SwingDetector_DoesNotExposePivotBeforeConfirmation`
`Zone_FirstValidReturn_TransitionsToFirstTouch`
`Backtest_WhenStopAndTargetHitSameBar_UsesConfiguredAmbiguityPolicy`

## Definition of test completion

A phase is not complete because a few happy-path tests pass.
All documented acceptance criteria and edge cases must be covered.


## Local Docker policy

Do not add Testcontainers, Docker-based test fixtures, or docker-compose dependencies to local unit/integration tests. Docker is reserved for production/deployment work.
