# P2 Swing Structure Acceptance Criteria

## Design

- [x] Exact swing, degree, equality, state, break, BOS, CHoCH, and false-break rules are documented.
- [x] Occurrence and confirmation timestamps are distinct and causal.
- [x] Configuration, defaults, boundary behavior, and version are explicit.

## Implementation

- [x] Strict swing highs/lows support Micro, Minor, and Major windows.
- [x] HH/HL/LH/LL/EH/EL classification uses confirmed same-side swings only.
- [x] Bull/Bear/Indeterminate state follows the documented pair rules.
- [x] Close breaks, BOS, CHoCH, unclassified breaks, and wick-only candidates match documented boundaries.
- [x] Outputs are immutable, versioned, and preserve provenance.
- [x] No P2 persistence is added.

## Temporal correctness

- [x] A pivot is absent before all right bars close and appears exactly at confirmation close.
- [x] No structure consumer can use occurrence-time information before confirmation.
- [x] Appending future candles does not rewrite confirmed outputs.
- [x] Break events use only swings confirmed by the triggering close.

## Tests and scope

- [x] Normal, tie, outside-bar, tolerance, warmup, invalid-input, and deterministic tests pass.
- [x] Duplicate, missing, out-of-order, and mixed streams are rejected.
- [x] Full Release build, unit tests, native PostgreSQL integration regressions, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no temporal, mathematical, architecture, security, or P3+ scope blocker.
- [x] No Supply/Demand or later-phase behavior is introduced.

## Closure

- [x] Strategy rules, decisions, roadmap, and affected docs reflect actual behavior.
- [x] One phase-specific P2 commit is created after all checks pass.
- [x] Working tree is clean; P3 is not started before P2 closure.
