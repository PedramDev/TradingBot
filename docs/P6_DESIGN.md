# P6 Liquidity and Sweep Design

## Scope

P6 implements deterministic same-timeframe liquidity levels, equal-high/equal-low pools, complete-UTC-previous-day levels, and sweep-versus-break lifecycle analysis in `TradingBot.Analysis`.

P6 consumes immutable closed candles and P2 confirmed swings. It excludes sessions other than UTC calendar days, volume/order-book liquidity, round numbers, zones/gaps as liquidity, continuation/follow-through classification, approach scoring, setup generation, market regime, MTF alignment, persistence, backtesting, and execution.

Definition version: `P6.LIQUIDITY_SWEEP.V1`.

## Inputs and options

`LiquiditySweepAnalyzer` accepts one chronological contiguous candle stream and effective `LiquiditySweepOptions`:

- effective `SwingStructureOptions`; its configurable `StructureDegree` selects liquidity swings and defaults to Minor;
- nonnegative `PenetrationTolerance`, default zero;
- `IncludePreviousDayLevels`, default true.

P2 `EqualTolerance` exclusively controls EqualHigh/EqualLow labels. P6 does not independently reclassify swing equality. `PenetrationTolerance` applies to outer wick penetration and close break distance, not to the strict close-back condition.

The shared stream contract rejects mixed instruments, timeframes, providers, duplicates, missing bars, and out-of-order candles. Null is rejected. Empty/short input returns only what can be known from confirmed P2 swings or complete prior UTC days, normally none.

## Level kinds and geometry

P6 emits:

- `SwingHigh`: one zero-width high-side level for every selected-degree confirmed high swing;
- `SwingLow`: one zero-width low-side level for every selected-degree confirmed low swing;
- `EqualHighPool`: a high-side closed interval from a chain of selected-degree EqualHigh swings;
- `EqualLowPool`: a low-side closed interval from a chain of selected-degree EqualLow swings;
- `PreviousDayHigh`: one zero-width high-side level for a complete UTC day;
- `PreviousDayLow`: one zero-width low-side level for a complete UTC day.

Individual swing levels preserve their P2 source swing. Pool bounds are minimum and maximum member prices. Previous-day bounds equal the maximum High or minimum Low of the complete UTC day.

Level IDs are deterministic positive sequence values assigned by creation availability, kind, source occurrence, and bounds. All outputs preserve P2 and P6 versions and effective options.

## Availability and no-look-ahead

A swing level is created/available at its P2 `ConfirmedAtUtc`, never at occurrence.

When a newly confirmed selected-degree swing has P2 label EqualHigh/EqualLow relative to the immediately preceding same-side selected-degree swing:

- if an active compatible pool ends with that prior swing, extend the same pool and emit `Extended` at current confirmation;
- otherwise create a new two-member pool from prior and current swings;
- extension updates the final immutable snapshot only; event records retain event-time bounds/member count;
- a terminal pool never reopens; a later equal pair creates a new pool, even if one source also belonged to the old pool.

A previous-day level requires an exactly complete UTC calendar day in the supplied contiguous stream: first OpenTimeUtc at `00:00`, last CloseTimeUtc at next `00:00`, every interval contiguous, and timeframe duration dividing 24 hours exactly. It is created/available at next-day `00:00 UTC`. Partial first/last days emit no previous-day levels.

Lifecycle evaluation starts with the first candle whose open is at or after level availability and whose close is later than availability. The candle that confirms/creates/extends a level cannot sweep or break that level. No earlier candle is retroactively classified after delayed swing confirmation or pool extension.

## Sweep and break

For bounds `[Lower, Upper]` and nonnegative tolerance `T`, overflow-safe distance comparisons are required.

High-side level/pool:

- `Broken` iff `Close > Upper` and `Close - Upper > T`;
- `Swept` iff not Broken, `High > Upper`, `High - Upper > T`, and `Close < Lower`;
- close equality at Lower is not a sweep;
- wick/close equality at the tolerated outer boundary is not penetration/break.

Low-side level/pool:

- `Broken` iff `Close < Lower` and `Lower - Close > T`;
- `Swept` iff not Broken, `Low < Lower`, `Lower - Low > T`, and `Close > Upper`;
- close equality at Upper is not a sweep;
- wick/close equality at the tolerated outer boundary is not penetration/break.

Break is evaluated before sweep. The predicates are otherwise mutually exclusive because sweep requires a strict close back beyond the entire range. A wick beyond the outer bound with a close inside the pool range is neither. No continuation candle is used; the classification is available at the trigger candle close.

## Lifecycle and events

States:

- `Active`: created and eligible for later observation;
- `Swept`: terminal first qualifying sweep;
- `Broken`: terminal first qualifying accepted close break.

Events:

- `Created` at source availability with event-time bounds/member count;
- `Extended` for active pool extension;
- terminal `Swept` or `Broken` at trigger close.

Fully terminal levels emit no later lifecycle events or state changes. Individual levels and pools remain independent evidence; P6 does not consume or suppress overlapping sources. Events are immutable and globally ordered by `(AvailableAtUtc, LiquidityLevelId, Kind)`.

Appending future candles does not rewrite prior event records. Final snapshots may transition or active pools may extend only when new closed-candle information becomes available. The analyzer uses no wall clock, randomness, forming candle, or future follow-through.

## Previous-day boundary details

UTC calendar days are deliberate and are not exchange sessions. A candle spanning a UTC midnight prevents either adjacent day from qualifying as an exactly covered day. Non-divisor timeframes produce no previous-day levels. Daylight-saving time has no effect because all calculation is UTC.

If several candles share the daily high/low, the level remains one deterministic price. PreviousDayHigh and PreviousDayLow are separate even when equal on a zero-range day.

## Acceptance boundaries

Tests must cover:

- swing high/low creation only at P2 confirmation and selected degree;
- EqualHigh/EqualLow pool creation, extension, bounds, terminal non-reopening, and event-time snapshots;
- complete UTC day high/low and rejection of partial/non-aligned/non-divisor days;
- both sweep directions, both break directions, outer/return equality, tolerance equality, and wick-with-close-inside neutrality;
- creation/extension candle exclusion, break precedence, terminal behavior, and independent overlapping levels;
- deterministic ordering, prefix invariance, repeatability, read-only outputs, versions/options, invalid input, and decimal boundary safety.
