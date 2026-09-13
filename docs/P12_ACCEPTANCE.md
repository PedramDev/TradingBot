# P12 Setup Detection Acceptance Criteria

## Contract

- [x] Exactly `DemandFtb` -> Buy and `SupplyFtb` -> Sell are supported.
- [x] Every canonical P3 raw zone creates one setup at `ConfirmedAtUtc` on one explicit configured timeframe.
- [x] Created and Watching are separate immutable events at the same timestamp and in deterministic order.
- [x] P4 FirstTouch for the exact zone triggers once; Retested never creates or retriggers an FTB setup.
- [x] P4/P3 invalidation before FirstTouch rejects the setup without independent invalidation inference.
- [x] Triggered, Rejected, and Expired are terminal within P12.
- [x] Expiry uses exactly N later closed configured-timeframe candles, excluding confirmation.
- [x] FirstTouch on candle N wins over expiry; current P4 invalidation-before-touch semantics remain authoritative.
- [x] SetupId and lifecycle identities are deterministic, canonical, version/config-sensitive, and provenance-based.
- [x] P12 is analytical-only and contains no P11/confluence veto, scoring, NO_TRADE, risk, persistence, backtest, or execution behavior.
- [x] P3 retains the complete immutable canonical source sequence, including zero-zone and empty results, and P4 references that originating P3 result.

## Implementation

- [x] `TradingBot.Strategy` depends only on approved lower layers and contains pure deterministic setup detection.
- [x] Options require a positive timeframe and positive `MaxWatchingBars` and expose a canonical fingerprint.
- [x] Input stream and P3/P4 source identity, timeframe, membership, availability, and lifecycle coherence are validated.
- [x] P12 compares the complete supplied stream with retained P3 provenance and never reruns P3/P4.
- [x] Outputs are immutable/read-only and retain P1/P3/P4/P12 versions, effective options, source identity, availability, and frozen transition evidence.
- [x] No timeframe is hardcoded and P12 performs no resampling.
- [x] No schema or EF migration is added.

## Required tests

- [x] DemandFtb creation and Buy direction.
- [x] SupplyFtb creation and Sell direction.
- [x] Deterministic SetupId and configuration/version-sensitive identity.
- [x] Created/Watching same-timestamp lifecycle without collapsing creation.
- [x] FirstTouch trigger and at-most-once terminal behavior.
- [x] Retested does not create or retrigger.
- [x] Invalidation before touch produces Rejected.
- [x] Expiry occurs after exactly `MaxWatchingBars`; confirmation candle is excluded.
- [x] FirstTouch on the final allowed bar produces Triggered, not Expired.
- [x] Authoritative P4 same-candle invalidation/touch precedence is preserved.
- [x] Replay emits no duplicate setup or lifecycle event.
- [x] Missing/future P4 events cannot affect current state.
- [x] Historical reconstruction and prefix invariance hold.
- [x] Arbitrary configured timeframe works without hardcoding or resampling.
- [x] P11/confluence cannot veto, override, or change direction.
- [x] Historical evidence remains immutable after future input is appended.
- [x] Invalid/null/incoherent inputs and configuration fail explicitly.
- [x] Outputs, collections, versions, options, ordering, and decimal/UTC boundaries are tested.
- [x] Repository contains no P12 persistence or schema migration.
- [x] Exact, empty, zero-zone, mismatched identity/value/order, and unrelated-empty P3/P4 source provenance are tested.

## Verification and closure

- [x] Focused P12 tests pass.
- [x] Full unit and native isolated-PostgreSQL integration regressions pass.
- [x] Release build has zero warnings and errors.
- [x] Formatting, EF migration drift, vulnerability, security, artifact, and scope checks pass.
- [x] Independent review finds no lifecycle, temporal, identity, architecture, security, or P13+ blocker.
- [x] ROADMAP, STRATEGY_RULES, DOMAIN_MODEL, DECISIONS, and architecture documentation reflect actual behavior.
- [x] One P12 phase-specific commit is created and the working tree is clean.
