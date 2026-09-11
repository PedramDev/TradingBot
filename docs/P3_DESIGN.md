# P3 Supply and Demand Zone Design

## Scope

P3 implements deterministic closed-candle Supply/Demand zone analysis:

- maximal base-run detection;
- RBR, DBR, DBD, and RBD candidates;
- demand/supply proximal and distal bounds;
- raw departure-quality metrics;
- Active and Invalidated lifecycle events;
- non-destructive overlap merge snapshots;
- same-type nesting relationships.

P3 excludes touch counting, FTB/freshness, gap/imbalance, liquidity, regime, spike/displacement concepts from P8, rejection/acceptance, approach, setup/scoring, risk, backtesting, execution, and persistence.

Definition version: `P3.SUPPLY_DEMAND.V1`.

## Inputs and stream contract

Input is one chronological, contiguous stream of immutable closed P0 candles. P1 candle features are calculated using the effective feature options supplied to P3. Mixed, duplicate, missing, or out-of-order streams are rejected. Empty input returns no zones or events.

Every input used for a decision is available at or before the output timestamp. Decimal arithmetic and UTC close timestamps are used; no wall clock, future repair, or forming-candle mode exists.

## Configuration

Defaults approved for P3 are:

- maximum base candles: `3` (positive configurable count);
- base maximum `Range / ATR`: `1.0`, inclusive;
- base maximum `Body / Range`: `0.5`, inclusive;
- leg minimum `Body / ATR`: `0.5`, inclusive;
- P1 feature options: default P1 options unless explicitly supplied.

Thresholds are deterministic research hypotheses, not validated universal truths. Thresholds are non-negative; the body/range maximum cannot exceed `1`.

## Base candle and maximal run

A candle is a base candle only when all are true at its close:

1. ATR is available and greater than zero;
2. `Range / ATR` is available and `<= BaseMaxRangeAtr`;
3. candle Range is greater than zero;
4. `Body / Range <= BaseMaxBodyRange`.

An unavailable/zero ATR or zero-range candle cannot qualify as a P3 base because a required normalization is undefined.

A base run is a maximal contiguous run of base candles. Only maximal runs containing `1..MaximumBaseCandles` qualify. A run longer than the maximum is rejected as a whole; no sliding sub-run is synthesized. A run at the stream boundary without both an immediately adjacent arrival and departure candle is insufficient and emits no zone.

Base classification has precedence over leg classification. A candle satisfying both inclusive base and leg thresholds belongs to the maximal base run and cannot simultaneously serve as arrival or departure. Consequently, valid adjacent legs are evaluated only after maximal bases are fixed and necessarily fail the base predicate. This resolves exact-threshold overlap without discretionary pattern partitioning.

## Arrival and departure legs

Arrival is exactly the candle immediately before a qualifying maximal base run. Departure is exactly the candle immediately after it.

A leg is valid when:

- ATR and `Body / ATR` are available;
- `Body / ATR >= LegMinBodyAtr`;
- `Close > Open` defines Rally;
- `Close < Open` defines Drop;
- `Close == Open` is a doji and invalid.

Because base classification takes precedence and the run is maximal, adjacent leg candles do not meet the base predicate. No multi-candle legs or later P8 displacement semantics are inferred.

For the base envelope:

- `BaseHigh = max(base High)`;
- `BaseLow = min(base Low)`.

A bullish departure additionally requires `Departure.Close > BaseHigh`. A bearish departure requires `Departure.Close < BaseLow`. Equality is not a valid departure. The candidate becomes available only at departure close.

Families are determined by arrival/departure direction:

- Rally + Rally = RBR demand;
- Drop + Rally = DBR demand;
- Drop + Drop = DBD supply;
- Rally + Drop = RBD supply.

## Bounds and timestamps

For demand:

- Distal = minimum base Low;
- Proximal = maximum of each base candle's `max(Open, Close)`;
- normalized interval is `[Distal, Proximal]`.

For supply:

- Proximal = minimum of each base candle's `min(Open, Close)`;
- Distal = maximum base High;
- normalized interval is `[Proximal, Distal]`.

Bounds are inclusive for overlap/touch relationships. Width is `UpperBound - LowerBound`; `ZoneWidthAtr` divides width by departure ATR.

`CreatedAtUtc` is the final base candle close (pattern occurrence). `ConfirmedAtUtc` and `AvailableAtUtc` are departure candle close. A deterministic 1-based ZoneId is assigned in confirmation order. Provenance includes arrival, all base candles, departure, P1 definition version/options, and P3 definition version/options.

## Departure quality

P3 stores raw, separate metrics rather than a correlated weighted score:

- departure `Body / ATR`;
- departure `Range / ATR`;
- close distance beyond the base envelope divided by departure ATR.

The third metric is `(Close - BaseHigh) / ATR` for demand and `(BaseLow - Close) / ATR` for supply. All are positive/available for a confirmed candidate. P13 may later decide how to score evidence; P3 does not double-count these metrics as independent votes.

## Lifecycle and invalidation

Lifecycle is represented as immutable chronological events, not by rewriting historical zone objects:

- `Active` at confirmation close;
- `Invalidated` at the first later candle close strictly beyond distal.

Demand invalidation: `Close < Distal`. Supply invalidation: `Close > Distal`. Equality remains active. Wicks alone do not invalidate. The departure candle cannot also invalidate its newly confirmed zone. Invalidation is available only at the invalidating candle close. P3 defines no touch, approach, retest, freshness, weakening, expiry, or break state.

At each candle close, existing zones are invalidated before zones newly confirmed at that same close are activated. This prevents a new zone from merging with a zone invalidated by the same close.

## Non-destructive merge snapshots

Raw zones are never deleted or rewritten. When a new zone activates, consider currently Active zones of the same type, including the new zone. Intervals overlap or touch iff `a.LowerBound <= b.UpperBound && b.LowerBound <= a.UpperBound`.

If the new zone belongs to an overlap-connected component containing at least two zones, emit a merge snapshot at that confirmation close:

- deterministic 1-based MergeId in event order;
- all connected active member ZoneIds, ordered ascending;
- lower bound = minimum member lower bound;
- upper bound = maximum member upper bound;
- type = common zone type;
- available timestamp = new zone confirmation close.

Connectivity is transitive, allowing a new zone to bridge prior components. Merge snapshots do not create tradeable replacement zones and are not retroactively changed by later invalidation.

## Nested zones

At new-zone activation, compare it pairwise with existing Active same-type zones. A zone is properly nested when its inclusive interval is contained by the other's and at least one bound is strictly inside. Emit an immutable relationship with outer/inner ZoneIds and availability at the new zone confirmation close. Equal intervals are overlap but not nesting. Relationships are historical facts and are not rewritten after invalidation.

## Temporal guarantees

- No candidate exists before departure close.
- P1 ATR/features used at an index use no future candle.
- Existing-zone invalidation uses only the current closed candle.
- Merge and nested relations use only zones Active at that close.
- Appending future candles does not rewrite zones or prior lifecycle/relationship events.
- Output ordering is confirmation close, then deterministic detection/event order.

## Persistence

P3 adds no persistence or migration. `DATABASE.md` reserves derived tables for later phases and P4 explicitly owns persistence/restart correctness for zone touches/lifecycle. A future persistence implementation must retain detector/feature versions, options, timestamps, provenance, and immutable event history.
