# P5 Gap and Imbalance Acceptance Criteria

## Design

- [x] Three-candle detection, direction, equality, bounds, size, and timestamps are exact.
- [x] ATR normalization, threshold, warmup, and zero-ATR behavior are explicit.
- [x] Fill, state thresholds, invalidation, terminal behavior, and event ordering are exact.
- [x] Opening gaps, displacement, MTF, persistence, and P6+ concepts are explicitly excluded.

## Implementation

- [x] Pure Analysis types/options/results expose P5 version and effective P1 options.
- [x] Strict Bullish/Bearish FVGs are detected only at third candle close.
- [x] Raw size and typed SizeAtr use third-candle ATR without future data.
- [x] Fill is wick-based, clamped, monotonic, and starts after formation.
- [x] Untouched, PartiallyFilled, HalfFilled, FullyFilled, and Invalidated match boundaries.
- [x] Created, FillIncreased, and Invalidated events are immutable and chronological.

## Tests

- [x] Both directions, equality rejection, bounds, size, and confirmation timing are tested.
- [x] ATR availability/zero and minimum threshold equality/below are tested.
- [x] Formation exclusion, near/far equality, partial/half/full fill, and clamp are tested.
- [x] Strict invalidation, same-close ordering, terminal behavior, and monotonicity are tested.
- [x] Consecutive gaps, global ordering, invalid streams, prefix invariance, and repeatability are tested.
- [x] Outputs are read-only and P1/P5 versions/options are retained.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P6+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Commit gate is ready for exactly one P5 phase-specific commit and clean-tree check.
