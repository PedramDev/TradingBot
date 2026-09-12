# P4 FTB and Freshness Acceptance Criteria

## Design

- [x] Arming, episode, touch, contact, gap-through, invalidation, penetration, age, and freshness semantics are exact.
- [x] Same-candle ambiguity, zero-width, equality, warmup, and MTF boundaries are explicit.
- [x] Analysis/persistence separation and restart idempotency are documented.

## Analysis implementation

- [x] Departure/creation candles cannot touch their zone.
- [x] Inclusive wick/body touches occur only in armed return episodes.
- [x] First valid touch is FTB/FirstTouch; later re-armed touches are Retested.
- [x] Invalidating candles do not count as touches.
- [x] Gap-through is distinct and ordered before same-close invalidation.
- [x] Penetration, max penetration, touch count, freshness, state, and AgeBars match definitions.
- [x] Results/events are immutable, read-only, versioned, and preserve P1/P3/P4 provenance.

## Persistence

- [x] EF model/migration creates `supply_demand_zones` and append-only `zone_events` only.
- [x] Natural keys and constraints enforce zone/event idempotency.
- [x] Prefix then full persistence updates a snapshot and appends missing events without duplicates.
- [x] Replaying identical output is idempotent.
- [x] PostgreSQL rejects zone-event update/delete bypasses.
- [x] UTC, versions, options, bounds, state, counts, penetration, and invalidation round-trip.
- [x] Integration tests use only isolated native PostgreSQL temporary databases.

## Temporal and edge tests

- [x] Exact Proximal/Distal boundaries, wick/body modes, consecutive candles, re-arm, and both zone directions are tested.
- [x] Invalidating intersection, gap-through with/without invalidation, zero width, clamp, and no-touch state are tested.
- [x] Invalidation before first return, prefix invariance, repeatability, invalid streams, and option/version metadata are tested.
- [x] No query-per-candle persistence path is introduced.

## Verification and scope

- [x] Release build, all unit/integration tests, formatting, EF drift/migration validation, vulnerability, and diff checks pass.
- [x] Independent review finds no temporal, persistence, architecture, security, or P5+ blocker.
- [x] No P5 gap objects, P9 rejection semantics, P11 MTF, setup/scoring/risk/backtest/execution behavior is introduced.
- [x] Strategy rules, database/domain docs, decisions, and roadmap reflect actual behavior.
- [x] Commit gate is ready: all P4 files belong in exactly one phase-specific commit, followed by a clean-tree check.
