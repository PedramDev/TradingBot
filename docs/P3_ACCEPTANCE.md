# P3 Supply and Demand Acceptance Criteria

## Design

- [x] Base, leg, family, bounds, departure metrics, lifecycle, merge, and nesting semantics are exact.
- [x] Insufficient-history, zero denominator, equality, maximal-run, and timestamp behavior are explicit.
- [x] P3 and effective P1 versions/options are retained.

## Implementation

- [x] RBR, DBR, DBD, and RBD candidates match approved rules.
- [x] Demand and supply proximal/distal bounds preserve provenance.
- [x] Departure-quality metrics remain separate rather than becoming an unvalidated score.
- [x] Active/invalidation events are immutable and strict-close based.
- [x] Same-type overlap components produce non-destructive merge snapshots.
- [x] Proper containment produces deterministic nested relations.
- [x] No P3 persistence is added.

## Temporal correctness

- [x] Zones are absent before departure close.
- [x] Invalidation is absent before the invalidating close and never uses wicks alone.
- [x] Same-close invalidation precedes activation/merge processing.
- [x] Future append does not rewrite previously available zones/events/relations.

## Tests and scope

- [x] All four families, 1/3/too-long bases, thresholds, doji, zero ATR/range, bounds, and raw metrics are tested.
- [x] Demand/supply invalidation equality and wick boundaries are tested.
- [x] overlap/touch/disjoint/transitive merge and nesting/equal interval cases are tested.
- [x] invalid streams, repeatability, read-only results, default/custom options, and decimal boundaries are tested.
- [x] Release build, all unit and native PostgreSQL integration regressions, formatting, EF drift, vulnerability, and diff checks pass.
- [x] Independent review finds no temporal, mathematical, architecture, security, or P4+ scope blocker.
- [x] No FTB/freshness or later-phase behavior is introduced.

## Closure

- [x] Strategy rules, decisions, roadmap, and affected docs reflect actual behavior.
- [x] One phase-specific P3 commit is created only after every gate passes.
- [x] Working tree is clean; P4 is not started before P3 closure.
