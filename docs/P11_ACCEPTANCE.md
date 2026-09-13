# P11 Multi-Timeframe Context Acceptance Criteria

## Contract

- [x] Configured timeframes are explicit, unique, strictly increasing, and carry no precedence.
- [x] Every source selection uses authoritative `AvailableAtUtc <= T`.
- [x] P11 consumes canonical closed candles and P2/P6/P7 outputs without resampling or inference.
- [x] Missing is distinct from Neutral and remains explicit.
- [x] Aggregate relationship exactly implements AlignedBullish, AlignedBearish, Mixed, Neutral, and InsufficientData without voting.
- [x] Provenance is sufficient for deterministic historical reconstruction.
- [x] P12+, strategy interpretation, scoring, persistence, backtesting, and execution are excluded.

## Implementation

- [x] One immutable slice is emitted per configured timeframe in configured order.
- [x] Latest closed candle, P7 state, selected-degree P2 state/events, and event-time-safe P6 events are selected as of T.
- [x] Still-open candles and future-confirmed events are excluded.
- [x] Input configuration/source identity and UTC boundaries are validated.
- [x] Outputs retain versions, effective options, as-of/source availability, and read-only canonical references.

## Tests

- [x] Aligned bullish and aligned bearish are tested.
- [x] Bullish/bearish Mixed conflict is tested.
- [x] Neutral plus directional states do not create conflict.
- [x] Missing timeframe data yields InsufficientData.
- [x] Still-open higher-timeframe candle is invisible.
- [x] State available exactly at T is visible.
- [x] Historical reconstruction/no-lookahead and prefix invariance are tested.
- [x] No majority voting and no higher-timeframe precedence are tested.
- [x] P2 confirmation and P6 event-time provenance boundaries are tested.
- [x] Invalid configuration/sources, repeatability, versions, and read-only outputs are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P12+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P11 phase-specific commit is created and clean tree is confirmed.
