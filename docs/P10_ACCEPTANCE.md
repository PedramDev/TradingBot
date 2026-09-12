# P10 Approach Quality Acceptance Criteria

## Design

- [x] Fixed pre-touch window and post-confirmation eligibility are exact.
- [x] Demand/Supply direction and every raw metric formula are explicit.
- [x] ATR warmup/zero, zero range, equality, negative values, and one-bar behavior are typed.
- [x] Correlated metrics remain separate and no composite score/quality label is emitted.
- [x] P11+, persistence, setup, scoring, backtesting, and execution are excluded.

## Implementation

- [x] One observation is emitted per P4 FirstTouch/Retested event.
- [x] Touch candle and all future candles are excluded from metrics.
- [x] P1/P3/P4/P10 versions, effective options, window, and provenance are retained.
- [x] Outputs are immutable/read-only and deterministically ordered.
- [x] Invalid streams/options fail explicitly; empty input is versioned/read-only.

## Tests

- [x] Demand/Supply formulas, exact window, touch exclusion, and signed values are tested.
- [x] Directional fraction, average Range/ATR, range ratio, and contraction are tested.
- [x] Insufficient post-confirmation history, ATR warmup/zero, zero range, and N=1 are tested.
- [x] Repeated touches, ordering, repeatability, prefix invariance, and decimal safety are tested.
- [x] Invalid input/options, versions/effective options, and read-only outputs are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P11+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P10 phase-specific commit is created and clean tree is confirmed.
