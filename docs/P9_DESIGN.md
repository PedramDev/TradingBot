# P9 Shadow / Rejection / Acceptance Design

## Scope

P9 analyzes only P3/P4 Supply/Demand-zone return episodes in pure `TradingBot.Analysis`. It consumes closed candles and reuses P4 FirstTouch/Retested events as authoritative interaction boundaries.

P9 excludes liquidity/gap-area reactions, P10 approach quality, MTF, setup decisions, scoring, persistence, backtesting, and execution.

Definition version: `P9.ZONE_REACTION.V1`.

## Inputs and options

The analyzer accepts one valid contiguous closed-candle stream and:

- effective P3 `SupplyDemandOptions`;
- `MinimumRejectionWickRange`, default `0.50`, in `[0,1]`;
- `MinimumRejectionCloseLocation`, default `0.75`, in `[0,1]`;
- `MinimumRejectionPenetrationFraction`, default `0`, in `[0,1]`;
- positive `AcceptanceConsecutiveCloses`, default `2`.

All arithmetic uses `decimal`. Empty input returns a versioned read-only result. Invalid options or streams fail explicitly.

P9 also exposes an additive provenance-safe overload that accepts the exact authoritative `ZoneFreshnessResult`. It validates that result against the complete canonical candle stream and complete effective P3/P1 option graph, retains the supplied P4 result, and does not rerun P3 or P4. The legacy overload remains behaviorally unchanged.

## Interaction episodes

Each P4 FirstTouch or Retested event creates exactly one interaction at that event's closed-candle timestamp. P4 Activated and GapThrough events do not create interactions. The interaction retains zone, touch ordinal, FTB flag, contact mode, and P4 penetration.

The next P4 touch for the same zone is the exclusive end boundary of the current episode. A still-Pending prior interaction becomes terminal Inconclusive at that next touch close. P4 invalidation before an outcome makes it terminal Invalidated at the invalidating close. Input ending first leaves it Pending; no result is backdated.

## Shadow metrics and rejection

Directional shadow is LowerWick/Range for Demand and UpperWick/Range for Supply. Directional close location is `(Close-Low)/Range` for Demand and `(High-Close)/Range` for Supply. Zero range yields typed ZeroDenominator and cannot reject.

An interaction is Rejected at its initiating touch close iff all are true:

- Demand closes strictly above zone UpperBound, or Supply strictly below LowerBound;
- directional shadow/range is available and at least its configured minimum;
- directional close location is available and at least its configured minimum;
- P4 penetration is Available and at least its configured minimum.

Threshold equality qualifies. Close equality at the favorable boundary is not close-back. Rejection is terminal. Wick size alone is never rejection.

## Acceptance

If the initiating touch does not reject, acceptance counts consecutive closes inside the closed zone interval `[LowerBound, UpperBound]`, beginning with the touch candle. Inclusive boundary closes count. Any close outside resets the streak to zero.

The interaction becomes Accepted at the first close whose streak reaches `AcceptanceConsecutiveCloses`. Acceptance is terminal and records the qualifying streak. Invalidation is evaluated before acceptance on each close. A subsequent P4 touch boundary is evaluated before adding that candle to the prior episode, so one candle cannot advance two interactions.

## Outputs and temporal guarantees

States are Pending, Rejected, Accepted, Inconclusive, and Invalidated. Created and terminal events are immutable and ordered by availability, zone ID, touch ordinal, then event kind. Snapshots retain terminal timestamp, observed inside-close streak, directional metrics, and P1/P3/P4/P9 versions plus effective options.

Each interaction additionally emits an immutable touch-time observation. It retains the exact P4 touch event, effective P9/P3/P1 options and versions, typed directional wick/range and close-location, typed P4 penetration, the inside-close streak observable on the touch candle only, immediate classification, and `AvailableAtUtc = touch.AvailableAtUtc`. The touch-time streak is always 0 or 1. Immediate classification is Rejected only if rejection already qualifies at touch, Accepted only if the acceptance count already qualifies at touch, and otherwise Pending. It never exposes later acceptance, invalidation, inconclusive state, terminal timestamp, or later streak accumulation. The enclosing P9 result—not the causal touch observation—retains the exact supplied P4 result object.

Appending future candles cannot alter prior emitted events. It may advance a Pending interaction only at the newly available close. P9 uses no forming candle, wall clock, random input, future confirmation, or future-derived metric.
