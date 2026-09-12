# P9 Shadow / Rejection / Acceptance Acceptance Criteria

## Design

- [x] P3/P4 zone-touch episodes are the only interaction source.
- [x] Directional shadow, close-back, penetration, and equality rules are exact.
- [x] Acceptance streak, reset, next-touch boundary, and invalidation precedence are exact.
- [x] Pending/Inconclusive/Rejected/Accepted/Invalidated availability is causal.
- [x] P10+, liquidity/gap reactions, persistence, setup, scoring, MTF, and execution are excluded.

## Implementation

- [x] Pure Analysis contracts retain P1/P3/P4/P9 versions and effective options.
- [x] P4 touch provenance and typed metrics remain explicit.
- [x] Rejection uses only the initiating touch close.
- [x] Acceptance never uses the next interaction candle for the prior interaction.
- [x] Outputs/events are read-only and deterministically ordered.

## Tests

- [x] Demand and Supply rejection normal/equality/non-qualifying cases are tested.
- [x] Zero-range/zero-width typed behavior and wick-only insufficiency are tested.
- [x] Acceptance normal, boundary, reset, and configurable streak cases are tested.
- [x] Invalidation, next-touch Inconclusive, GapThrough exclusion, and pending prefixes are tested.
- [x] Invalid input/options, repeatability, prefix invariance, decimal safety, versions, and read-only outputs are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P10+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P9 phase-specific commit is created and clean tree is confirmed.
