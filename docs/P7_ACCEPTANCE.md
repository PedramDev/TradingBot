# P7 Market Regime Acceptance Criteria

## Design

- [x] Trend and volatility are orthogonal, deterministic, and timestamped.
- [x] Structural evidence, Range, Transition, and insufficient-history rules are exact.
- [x] Trend confirmation and remembered-state hysteresis are exact.
- [x] ATR-percentile volatility enter/exit rules and equality boundaries are exact.
- [x] Confidence, persistence, MTF, scoring, and P8+ concepts are excluded.

## Implementation

- [x] Pure Analysis options/types/results expose P1/P2/P7 versions and effective options.
- [x] Every input closed candle produces one immutable regime point.
- [x] Structural candidates use only P2 swings available at that close.
- [x] Stable trend switching requires configured consecutive closes.
- [x] Volatility uses same-close prior-only ATR percentile with threshold hysteresis.
- [x] Invalid options and invalid streams fail explicitly.

## Tests

- [x] Structural warmup, Bull, Bear, Range, mixed Transition, and confirmation timing are tested.
- [x] Initial/switch confirmation, pending reset, remembered return, and one-bar boundary are tested.
- [x] Volatility warmup without forward-fill, Normal/High/Low, and hold/exit equalities are tested.
- [x] Invalid thresholds/options/streams and decimal threshold boundaries are tested.
- [x] Prefix invariance, repeatability, read-only outputs, versions, and options are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P8+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P7 phase-specific commit is created and clean tree is confirmed.
