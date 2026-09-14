# Domain Model

This file is a starting model, not a license to create every type immediately.

## Value Objects

### Symbol
Do not rely on arbitrary strings across the domain without normalization.
May contain:
- BaseAsset
- QuoteAsset
- Venue
- InstrumentType

### Timeframe
Prefer a value object over a closed enum if arbitrary intervals may later be needed.

Required initial values:
- M15
- H1
- H4

### Price / Quantity / Money
Use decimal where exchange/account precision matters.
Avoid floating-point equality assumptions.

## Candle

Fields:
- Symbol
- Timeframe
- OpenTimeUtc
- CloseTimeUtc
- Open
- High
- Low
- Close
- Volume
- Provider
- SourceVersion (optional)

Invariants:
- High >= Open/Close/Low
- Low <= Open/Close/High
- CloseTime > OpenTime
- timeframe duration consistent where applicable
- timestamp UTC
- no NaN concept for decimal
- invalid values rejected, not silently corrected

## Swing

Fields:
- Id
- Symbol
- Timeframe
- OccurredAt
- ConfirmedAt
- Price
- Side: High/Low
- Degree: Micro/Minor/Major
- State
- DetectorVersion

Critical:
OccurredAt != ConfirmedAt may be valid.
Strategy may only use the swing from ConfirmedAt onward.

P2 uses strict configurable left/right fractal windows. `OccurredAt` is the pivot
candle close and `ConfirmedAt` is the final right-window candle close. Swing
classification and structure events are immutable analytical outputs; P2 does
not persist them.

## SupplyDemandZone

Fields:
- ZoneId
- Symbol
- Timeframe
- Type: Supply/Demand
- Proximal
- Distal
- CreatedAt
- ConfirmedAt
- BaseStart/End
- BaseCandleCount
- DepartureScore
- ZoneWidthAtr
- TouchCount
- AgeBars
- MaxPenetration
- IsFresh
- State
- InvalidatedAt
- InvalidationReason
- DetectorVersion

State:
Created
Active
Approaching
FirstTouch
Retested
Weakened
Broken
Invalidated
Expired

P3 represents zone lifecycle as immutable events and implements Active and
Invalidated. P4 adds Active, FirstTouch, Retested, and Invalidated freshness
snapshots plus append-only Activated, FirstTouch, Retested, GapThrough, and
Invalidated events. Touches are distinct armed return episodes, not intersecting
candle counts. Raw zone candidates are never destructively merged; overlap
components and nesting remain separate analytical relationships. P4 persists
zone snapshots and events with full detector provenance. `SupplyDemandResult`
also retains an immutable read-only snapshot of every canonical source candle,
including empty and zero-zone inputs; P4 references that originating P3 result.

## Gap

Fields:
- GapId
- Symbol
- Timeframe
- Direction
- Lower
- Upper
- CreatedAt
- Size
- SizeAtr
- FilledPercent
- State
- DetectorVersion

P5 defines Gap as a strict three-candle wick FVG, available only at the third
candle close. It retains the three source candles, direction, bounds, raw and
ATR-normalized size, monotonic fill fraction/percent, terminal event timestamp, and
immutable Created/FillIncreased/Invalidated events. P5 outputs are analytical
and are not persisted; persistence may be added only when a later phase requires
restart or research storage for gaps.

## LiquidityLevel

Fields:
- Id
- Symbol
- Timeframe
- Kind
- Price/Range
- CreatedAt
- State
- Strength metadata
- Source swing(s)

Kinds may include:
- SwingHigh
- SwingLow
- EqualHigh
- EqualLow
- PreviousDayHigh
- PreviousDayLow
- Pool

P6 defines immutable SwingHigh/SwingLow levels from selected-degree P2 confirmed
swings, EqualHigh/EqualLow closed-range pools from causal P2 equality chains,
and PreviousDayHigh/PreviousDayLow from exactly complete UTC days. Levels are
Active until the first strict wick-and-close-back Sweep or strict close Break,
then terminal. Occurrence, confirmation, event-time bounds/source counts, P2/P6
versions, effective options, and complete-day provenance remain explicit. P6
outputs are analytical and are not persisted.

## MarketRegimePoint

Fields:
- source closed candle and close-time availability
- raw structural candidate
- observable trend regime
- volatility regime
- source ATR percentile
- latest selected-degree confirmed high/low labels and counts

The containing MarketRegimeSeries retains:
- P1, P2, and P7 definition versions
- effective feature, structure, confirmation, and threshold options

P7 produces one immutable point per candle. Trend states are
InsufficientHistory, Transition, BullTrend, BearTrend, and Range. Stable trend
states use consecutive-close confirmation and remembered-state hysteresis.
Volatility states are InsufficientHistory, Low, Normal, and High and use P1's
prior-only ATR percentile with separate enter/exit thresholds. The dimensions
remain independent; P7 outputs are analytical and are not persisted.

## SpikeDisplacement

P8 represents a Spike as an immutable source candle, Bullish/Bearish direction,
same-close Range/ATR and Body/ATR, Body/Range, directional close location, and
availability timestamp. A qualifying DisplacementCandidate additionally retains
a stable sequential ID, directional Speed/ATR, frozen source ATR/body midpoint,
and independent same-direction P2 BOS/CHoCH and P5 gap metadata.

Displacement snapshots are Pending, Confirmed, or Failed. Created, Confirmed,
and Failed events use their triggering closed-candle time; terminal snapshots do
not evolve. Failed snapshots may carry a strict midpoint-cross
ExhaustionCandidate annotation. The containing result retains P1, P2, P5, and P8
versions plus all effective options. P8 outputs are analytical and not persisted.

## ZoneReaction

P9 creates an immutable ZoneInteraction only from a P4 FirstTouch or Retested
event. It retains the raw P3 zone, P4 touch ordinal/FTB/contact/penetration
provenance, source candle, and a stable sequential interaction ID.

ZoneReactionSnapshot states are Pending, Rejected, Accepted, Inconclusive, and
Invalidated. It retains directional wick/range and close-location metrics, the
current inside-close streak, and terminal time. Created and terminal events are
closed-candle available and deterministically ordered. The result retains
P1/P3/P4/P9 versions and effective options. P9 outputs are analytical and are
not persisted.

## ApproachQualityObservation

P10 creates one immutable observation per P4 FirstTouch/Retested event. It
retains the raw P3/P4 provenance, exact read-only pre-touch window, window-data
availability, touch availability, signed ATR-normalized movement/speed/distance,
directional-body fraction, average Range/ATR, range-change ratio, and strict
contraction fraction.

The containing result retains P1/P3/P4/P10 versions and effective P3/P10
options. Unavailable and zero-denominator metrics remain typed. No combined score
or class is part of the model, and P10 outputs are not persisted.

## MultiTimeframeContextResult

P11 creates one immutable `TimeframeContextSlice` for every explicitly configured
timeframe at a UTC as-of timestamp. A slice distinguishes Available from
InsufficientData and Bullish/Bearish/Neutral from Missing. It preserves the latest
closed candle, P7 regime point, selected-degree confirmed P2 high/low, P2 state
transition/event, and event-time-safe latest P6 lifecycle event per level ID whose
authoritative availability is at or before the as-of boundary.

The aggregate relationship is only AlignedBullish, AlignedBearish, Mixed, Neutral,
or InsufficientData. It does not encode precedence, voting, weights, or a signal.
Slices retain canonical references, source/state availability, upstream and P11
definition versions, and effective P2/P6/P7 options. P11 outputs are analytical
and are not persisted.

## Setup

P12 creates an immutable `SetupCandidate` for each canonical raw P3 zone on one
configured timeframe. Families are exactly DemandFtb/Buy and SupplyFtb/Sell.
`SetupId` is a strong lowercase SHA-256 value object derived from canonical source
identity, complete instrument/timeframe and natural zone provenance, family,
direction, P1/P3/P4 versions/options, the P12 definition version, and canonical
P12 configuration fingerprint. It never uses a database ID, runtime identity, or
current time.

`SetupSnapshot` states are Watching, Triggered, Rejected, and Expired. Immutable
`SetupLifecycleEvent` facts include separate Created and Watching events at the
same P3 confirmation timestamp, followed by at most one terminal Triggered,
Rejected, or Expired event. Executed and Completed remain downstream concepts and
are not P12 states.

Each transition owns immutable `SetupEvidence` containing the raw P3 zone,
relevant P4 event when applicable, exact source candle/availability, instrument,
provider/source version, P1/P3/P4/P12 versions, effective P3/P1/P12 options, and
the configuration fingerprint. P12 outputs are analytical and are not persisted.

## Decision

Fields:
- DecisionId
- SetupId
- DecisionTimestamp
- DecisionType: Buy/Sell/NoTrade
- HardFilterResults
- ZoneScore / ReactionScore / ApproachScore / TotalScore (nullable when gated)
- MinimumAcceptanceScore
- ReasonCodes
- Rank (accepted decisions only)
- Instrument / Provider / SourceVersion / EntryTimeframe
- ConfigurationFingerprint / DefinitionVersion
- Frozen touch-time P9, exact-touch P10, and point-in-time P11 audit evidence
- Complete selected metric statuses, mappings, weights, and effective upstream options

P13 creates one decision only for a P12 Triggered event at its exact P4 FirstTouch availability timestamp. `NoTrade` is a final P13 analytical outcome and never mutates P12. DecisionId is a canonical SHA-256 identity over setup/time, P13 configuration, relevant upstream versions/options, manifested context, and frozen selected evidence. Ranking is deterministic and source-batch isolated. P13 decisions are in-memory only.

## TradePlan

Fields:
- PlanId / DecisionId / SetupId
- Direction / PlanTimestamp
- Instrument / Provider / SourceVersion / EntryTimeframe
- Entry model and exact FirstTouch trigger candle/close
- Zone and distal price
- Stop model, absolute buffer, stop price, and risk distance
- Target model, R multiple, target price, and reward distance
- GrossRR / MinimumGrossRR
- RiskCapital / valuation factor / PerUnitRisk / RawQuantity
- optional QuantityStep / final Quantity
- retained P13 rank and exact immutable P13 audit evidence
- P14 options, sizing input, definition version, and canonical fingerprints

P14 creates one deterministic in-memory plan for an eligible P13 Buy/Sell or one
typed rejection at the P13 decision timestamp. NoTrade is ineligible. Entry is the
retained P4 FirstTouch close, stop is the P3 zone distal plus an outward absolute
buffer, target is one FixedR price, and quantity derives only from explicit risk
capital and per-price-unit valuation. Rejections are ordered invalid geometry,
minimum GrossRR, then zero rounded quantity, and retain calculations reached before
the failed gate. P14 does not prove entry, stop, or target fills and does not use
account, portfolio, opposing-zone, persistence, or future-candle state.

## Order/Position

Do not implement before live/paper phases unless needed for execution simulation.

Order state:
Created
Submitted
Acknowledged
PartiallyFilled
Filled
Cancelled
Rejected

## Reason Codes

Use machine-readable reason codes.
Examples:
- BAD_DATA
- INSUFFICIENT_HISTORY
- ZONE_INVALID
- ZONE_NOT_FRESH
- FTB_CONFIRMED
- LIQUIDITY_SWEEP
- HTF_CONFLICT
- RR_TOO_LOW
- APPROACH_TOO_AGGRESSIVE
- BULLISH_CHOCH
- BEARISH_CHOCH
