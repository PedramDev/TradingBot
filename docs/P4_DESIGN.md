# P4 FTB and Freshness Design

## Scope

P4 implements deterministic zone-return lifecycle analysis and restart-safe PostgreSQL persistence:

- favorable-side arming and distinct return episodes;
- inclusive wick/body touch semantics;
- FTB/FirstTouch and Retested states;
- touch count, penetration, freshness, and age;
- gap-through events;
- P3 invalidation integration;
- idempotent zone snapshots and append-only zone events.

P4 excludes Gap/FVG detection from P5, liquidity, regime, spike/displacement, rejection/acceptance interpretation, approach, MTF, setup/scoring, risk, backtesting, and execution.

Definition version: `P4.FTB_FRESHNESS.V1`.

## Inputs and architecture

`ZoneFreshnessAnalyzer` accepts one valid closed-candle stream plus effective P3/P1 options and invokes the pure P3 analyzer. It remains deterministic and infrastructure-independent. Persistence maps immutable analysis output in `TradingBot.Infrastructure`; Analysis never references EF Core or PostgreSQL.

All timestamps are UTC candle-close timestamps. Empty input returns empty output. Invalid streams are rejected by the shared stream contract.

## Arming and return episodes

A zone is armed at confirmation because a valid P3 departure has closed on its favorable side. Evaluation begins with the candle after confirmation; arrival, base, and departure candles never count as touch.

Favorable side:

- Demand: close strictly above UpperBound (Proximal side).
- Supply: close strictly below LowerBound (Proximal side).

A valid touch disarms the zone. Consecutive/interior candles cannot create another touch. A disarmed zone re-arms only when a later candle closes strictly on the favorable side. The re-arming candle itself is not a new return even if its range crossed the zone. This creates distinct return episodes instead of one count per overlapping candle.

## Touch and contact mode

For an armed, non-invalidating, non-gap-through candle, inclusive range intersection is a touch:

`Candle.High >= Zone.LowerBound && Candle.Low <= Zone.UpperBound`.

Exact Proximal or Distal equality counts as touch. Contact mode is:

- Body when inclusive `[min(Open,Close), max(Open,Close)]` intersects the zone;
- WickOnly otherwise.

Both modes are valid touches; P9 owns rejection/acceptance interpretation.

The first valid touch is `FirstTouch`, is explicitly `IsFtb = true`, increments TouchCount to 1, and changes freshness to false. Later armed episodes are `Retested` with `IsFtb = false` and increasing ordinals. No weighted freshness score is produced.

## Invalidation and ambiguous same-candle traversal

P3 invalidation remains authoritative:

- Demand: strict `Close < Distal`;
- Supply: strict `Close > Distal`.

A candle that invalidates at close never counts as touch/FTB, even if its OHLC range intersects the zone. Equality does not invalidate. This conservative rule avoids inventing intrabar ordering.

## Gap-through

Gap-through is evaluated from the prior close and current open:

- Demand: prior close above UpperBound and current Open strictly below LowerBound/Distal;
- Supply: prior close below LowerBound and current Open strictly above UpperBound/Distal.

It emits `GapThrough` but never a touch, even if the later range of the same candle intersects the zone. If that candle also closes beyond Distal, emit GapThrough then Invalidated at the same close. After a non-invalidating gap-through, re-arm for the next candle only if the gap candle closes on the favorable side.

P4 does not infer a P5 price gap/imbalance object.

## Penetration

For zone Width `W = UpperBound - LowerBound`:

- Demand absolute depth = clamp(`UpperBound - Candle.Low`, `0`, `W`);
- Supply absolute depth = clamp(`Candle.High - LowerBound`, `0`, `W`);
- fraction = depth / W.

The fraction is therefore in `[0,1]`; overshoot wicks are clamped. A zero-width zone may be touched but its fraction has `ZeroDenominator`. Before any touch, maximum penetration has `NotObserved`. Max penetration is the maximum available fraction over valid touch episodes only.

## Age and output lifecycle

`AgeBars` is the number of closed stream candles after confirmation: confirmation has age 0, first subsequent close age 1. A zone summary reports age at invalidation if invalidated, otherwise at the final input candle.

Chronological immutable events are:

1. `Activated` at confirmation;
2. zero or more `FirstTouch`, `Retested`, and `GapThrough` events;
3. optional `Invalidated`.

Each event records ZoneId, trigger candle, age, state, touch ordinal where applicable, contact mode, penetration status/value, FTB flag, and availability at trigger close. Summary state is Active, FirstTouch, Retested, or Invalidated. `IsFresh` means TouchCount is zero, including a zone invalidated before any touch. No automatic expiry exists in P4.

Appending future candles does not rewrite prior events. Final summaries are snapshots and may advance with later input; event history remains prefix invariant.

## Multi-timeframe behavior

P4 analyzes only the zone's own candle stream. No higher/lower timeframe touch is inferred. MTF availability and interaction remain P11.

## PostgreSQL persistence

P4 adds:

- `supply_demand_zones`: current restart snapshot plus immutable identity/provenance, bounds, metrics, detector/feature versions, effective parameters, touch count, max penetration, freshness, state, age, and invalidation data;
- `zone_events`: append-only lifecycle events with event timestamp, trigger candle time, age, touch/contact/penetration metadata, and P4 version.

A database identity key is used internally. Zone natural identity is unique across instrument, timeframe, provider, type, pattern, arrival/base/departure coordinates, bounds, creation/confirmation times, P1/P3/P4 versions, and every effective P1/P3 detector option. Event natural identity is unique across zone, event kind, and event availability time; touch ordinal remains audited event metadata rather than a nullable key component.

Persistence receives an existing canonical InstrumentId and validates domain identity. It bulk-loads relevant existing zones/events, upserts snapshots, and inserts only missing events; it never queries once per candle. Reprocessing an identical result is idempotent. Persisting a prefix and later a full-stream result updates the same zone and appends only new events, preserving restart correctness.

`zone_events` rejects update/delete at PostgreSQL trigger level. Zone identity/provenance fields are not rewritten by the adapter; only lifecycle snapshot fields advance. Persistence uses cancellation tokens and no wall-clock market logic. Database-generated audit timestamps are operational metadata only.

## Migration and integration testing

A P4 migration creates both tables, constraints, indexes, unique keys, foreign keys, and append-only trigger. Integration tests run only against the native PostgreSQL isolated temporary database harness, apply migrations, verify schema/constraints, persist prefix then full results, re-run idempotently, read back UTC/state/count/version fields, and prove event update/delete rejection. No Docker/Testcontainers/SQLite is used.
