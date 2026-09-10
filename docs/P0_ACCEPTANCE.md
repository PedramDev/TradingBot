# P0 Acceptance Criteria

P0 is the only active phase at project start.

## Build
- [ ] Solution restores successfully.
- [ ] Solution builds successfully.
- [ ] Nullable reference types enabled.
- [ ] Test projects run from CLI.

## Domain
- [ ] Candle model exists with documented UTC semantics.
- [ ] Symbol/instrument identity is unambiguous.
- [ ] Timeframe representation supports at least M15, H1, H4.
- [ ] Invalid OHLC data is rejected or explicitly classified.

## Market Data
- [ ] Provider abstraction exists without coupling domain to an exchange SDK.
- [ ] Duplicate candle detection implemented.
- [ ] Out-of-order candle handling documented/tested.
- [ ] Missing interval detection implemented.
- [ ] Resampling/aggregation semantics documented/tested.
- [ ] Incomplete higher-timeframe candle policy explicit.

## PostgreSQL
- [ ] Native PostgreSQL is installed/running as a Windows service or an existing native local instance is reachable.
- [ ] Initial migration/schema exists only for P0 requirements.
- [ ] Test DB harness cannot target the development/production database and enforces a safe test DB naming convention.
- [ ] Integration-test DB is created/applied/dropped deterministically.
- [ ] Candle uniqueness/idempotency enforced.
- [ ] Required query index exists.
- [ ] Integration tests run against an isolated database on native local PostgreSQL.

## Temporal correctness
- [ ] UTC only inside core logic.
- [ ] No server-local DateTime.Now in market logic.
- [ ] Resampling cannot leak a future HTF close to earlier LTF candles.
- [ ] Tests prove temporal behavior.

## Quality
- [ ] No Python dependency.
- [ ] No Testcontainers dependency.
- [ ] No Docker dependency in the local build/test workflow.
- [ ] No strategy logic beyond data infrastructure.
- [ ] No per-candle DB query architecture.
- [ ] Structured logs do not contain secrets.
- [ ] Existing tests all pass.
- [ ] ROADMAP updated.
- [ ] DECISIONS updated if needed.
