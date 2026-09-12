# P6 Liquidity and Sweep Acceptance Criteria

## Design

- [x] Level kinds, source geometry, pool chaining, and timestamps are exact.
- [x] Complete UTC previous-day coverage and insufficient-day behavior are exact.
- [x] Sweep, break, tolerance, equality, precedence, and terminal lifecycle are exact.
- [x] Follow-through, sessions, MTF, scoring, persistence, and P7+ concepts are excluded.

## Implementation

- [x] Pure Analysis types/options/results expose P2/P6 versions and effective options.
- [x] Selected-degree confirmed swings create individual levels only at confirmation.
- [x] P2 EqualHigh/EqualLow chains create or extend immutable pool snapshots causally.
- [x] Exactly complete UTC days create PreviousDayHigh/Low at next midnight.
- [x] Strict sweep and close-break predicates use overflow-safe comparisons.
- [x] Active, Swept, and Broken states and Created/Extended/terminal events are deterministic.

## Tests

- [x] Swing sides, degree filtering, occurrence/confirmation separation, and creation exclusion are tested.
- [x] Pool creation/extension/range, chain reset, terminal non-reopening, and event snapshots are tested.
- [x] Complete/partial/misaligned/non-divisor UTC day behavior and daily equality are tested.
- [x] Sweep/break directions, boundaries, tolerance equality, neutrality, and precedence are tested.
- [x] Terminal behavior, overlap independence, ordering, prefix invariance, and repeatability are tested.
- [x] Invalid streams/options, decimal extremes, read-only outputs, versions, and options are tested.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no mathematical, temporal, architecture, security, or P7+ blocker.
- [x] Strategy/domain/decision/roadmap documents reflect actual behavior.
- [x] Exactly one P6 phase-specific commit is ready for creation and clean-tree confirmation.
