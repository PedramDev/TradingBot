# P0 Acceptance Criteria

P0 is the only active phase at project start.

Verification complete: the Release build, unit tests, and native PostgreSQL integration tests pass. Integration tests use standard .NET configuration with a user-scoped `ConnectionStrings__TestAdmin` override for the local server's SCRAM authentication policy.

## Build
- [x] Solution restores successfully.
- [x] Solution builds successfully.
- [x] Nullable reference types enabled.
- [x] Test projects run from CLI.

## Domain
- [x] Candle model exists with documented UTC semantics.
- [x] Symbol/instrument identity is unambiguous.
- [x] Timeframe representation supports at least M15, H1, H4.
- [x] Invalid OHLC data is rejected or explicitly classified.

## Market Data
- [x] Provider abstraction exists without coupling domain to an exchange SDK.
- [x] Duplicate candle detection implemented.
- [x] Out-of-order candle handling documented/tested.
- [x] Missing interval detection implemented.
- [x] Resampling/aggregation semantics documented/tested.
- [x] Incomplete higher-timeframe candle policy explicit.

## PostgreSQL
- [x] Native PostgreSQL is installed/running as a Windows service or an existing native local instance is reachable.
- [x] Initial migration/schema exists only for P0 requirements.
- [x] Test DB harness cannot target the development/production database and enforces a safe test DB naming convention.
- [x] Integration-test DB is created/applied/dropped deterministically.
- [x] Candle uniqueness/idempotency enforced.
- [x] Required query index exists.
- [x] Integration tests run against an isolated database on native local PostgreSQL.

## Temporal correctness
- [x] UTC only inside core logic.
- [x] No server-local DateTime.Now in market logic.
- [x] Resampling cannot leak a future HTF close to earlier LTF candles.
- [x] Tests prove temporal behavior.

## Quality
- [x] No Python dependency.
- [x] No Testcontainers dependency.
- [x] No Docker dependency in the local build/test workflow.
- [x] No strategy logic beyond data infrastructure.
- [x] No per-candle DB query architecture.
- [x] Structured logs do not contain secrets.
- [x] Existing tests all pass.
- [x] ROADMAP updated.
- [x] DECISIONS updated if needed.
