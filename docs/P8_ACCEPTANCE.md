# P8 Spike / Displacement Acceptance Criteria

## Design

- [x] Spike shape/magnitude and Displacement effectiveness are separate exact concepts.
- [x] Direction, normalized metrics, speed, breakout, and equality boundaries are exact.
- [x] Follow-through Pending/Confirmed/Failed and ExhaustionCandidate semantics are causal.
- [x] P2 BOS/CHoCH and P5 gap are independent metadata, not hard gates.
- [x] P9+, persistence, scoring, setup, MTF, and execution are excluded.

## Implementation

- [x] Pure Analysis contracts retain P1/P2/P5/P8 versions and effective options.
- [x] Spike and candidate creation use only information available at source close.
- [x] Source ATR/midpoint are frozen for later lifecycle evaluation.
- [x] Terminal lifecycle is immutable and event ordering deterministic.
- [x] Invalid options and streams fail explicitly; empty input is versioned/read-only.

## Tests

- [x] Bullish, bearish, doji, thresholds, warmup, and zero-denominator Spike behavior are tested.
- [x] Speed lookback, strict breakout/equality, and Spike-not-Displacement are tested.
- [x] BOS/CHoCH/gap metadata and non-gating behavior are tested.
- [x] Early/equality confirmation, horizon failure, strict exhaustion, and pending prefix are tested.
- [x] Invalid options/streams, decimal safety, repeatability, prefix invariance, versions/options, and read-only outputs are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P9+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P8 phase-specific commit is created and clean tree is confirmed.
