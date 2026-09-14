# P14 Risk, Reward, and Position-Sizing Foundation Design

Status: Authoritative P14 V1

## Scope

P14 is a pure deterministic analytical TradePlan constructor in `TradingBot.Strategy`. It consumes one exact immutable P13 decision plus one exact P14 configuration and sizing input. It never reruns P1-P13, reverses direction, mutates upstream state, proves a fill, or submits an order.

Only P13 `Buy` and `Sell` decisions are eligible. A P13 `NoTrade` returns an ineligible evaluation containing neither a plan nor a rejection. Each eligible decision produces exactly one immutable `TradePlan` or one immutable typed `TradePlanRejection`.

P14 V1 is in-memory only. It introduces no persistence, EF migration, account query, portfolio rule, opposing-zone lookup, path obstruction, execution/fill simulation, entry expiry, price-tick normalization, costs, or P15 behavior.

Definition version: `P14.TRADE_PLAN.V1`.

## Scope preparation

### Required mathematics

For the exact P4 FirstTouch trigger candle and P3 zone retained by P13:

- `EntryPrice = TriggerCandle.Close`
- Buy: `StopPrice = ZoneDistalPrice - StopBufferPrice`
- Sell: `StopPrice = ZoneDistalPrice + StopBufferPrice`
- Buy geometry requires `StopPrice < EntryPrice`
- Sell geometry requires `StopPrice > EntryPrice`
- `RiskDistance = abs(EntryPrice - StopPrice) > 0`
- Buy: `TargetPrice = EntryPrice + RiskDistance * TargetRMultiple`
- Sell: `TargetPrice = EntryPrice - RiskDistance * TargetRMultiple`
- `RewardDistance = abs(TargetPrice - EntryPrice)`
- `GrossRR = RewardDistance / RiskDistance`
- `PerUnitRisk = RiskDistance * RiskValuePerPriceUnitPerQuantity`
- `RawQuantity = RiskCapital / PerUnitRisk`
- absent QuantityStep: `Quantity = RawQuantity`
- present QuantityStep: `Quantity = RawQuantity - (RawQuantity % QuantityStep)`

All arithmetic uses `decimal` and checked operations where addition, subtraction, or multiplication can overflow. A derived value that cannot be represented as `decimal` fails explicitly with an arithmetic exception; it is not silently clamped, rounded, converted to infinity, or disguised as a trade rejection.

### Edge cases

- P13 NoTrade is ineligible and emits neither plan nor rejection.
- DecisionTimestamp must be UTC and equals PlanTimestamp.
- Evidence available exactly at PlanTimestamp is visible; future evidence is rejected.
- StopBufferPrice zero is valid.
- stop equality and wrong-side stop both produce invalid-risk-geometry rejection.
- FixedR inputs must be positive; target arithmetic must remain representable.
- MinimumGrossRR equality passes.
- risk capital and valuation factor must be positive.
- QuantityStep is absent or strictly positive.
- exact quantity-step multiples remain unchanged.
- non-multiples round downward toward zero and never upward.
- a rounded quantity of zero produces quantity-zero rejection.
- decimal scales do not change canonical fingerprints or IDs.
- malformed or contradictory causal provenance throws before any typed rejection.

### Acceptance strategy

Strict RED-GREEN vertical slices cover eligibility/timing/entry, stop and target geometry, RR gate, sizing/step rounding, provenance, identity, replay/culture invariance, immutability, and phase exclusions. Full solution and native isolated-PostgreSQL regressions remain mandatory even though P14 adds no persistence.

### Resolved assumptions

The owner-approved V1 definitions in this document supersede the earlier non-authoritative candidate entry/stop list. Opposing-zone and path-to-target behavior are explicitly deferred rather than unresolved within V1.

## Inputs

### Exact P13 decision

P14 accepts one `StrategyDecision`. It validates a single causal chain:

`P3 zone -> P4 FirstTouch -> P12 Triggered setup -> P13 Buy/Sell decision -> P14 evaluation`.

The decision must be internally coherent by both authoritative logical provenance and exact current in-memory references where available:

- DecisionId is the canonical recomputation of the retained P13 audit evidence;
- SetupId equals the retained P12 trigger SetupId;
- P13 direction equals P12 setup direction and the decision type;
- P13 instrument, provider, SourceVersion, and entry timeframe equal the trigger candle and setup;
- DecisionTimestamp equals the P12/P4 FirstTouch availability;
- the retained P12 event is Triggered and references a P4 FirstTouch with ordinal 1 and IsFtb true;
- the P3 zone is the same authoritative zone retained by the setup, touch, and evidence;
- trigger source candle is the exact FirstTouch trigger candle;
- P13 definition/configuration and relevant upstream versions/options remain coherent;
- every retained fact used by P14 has authoritative availability at or before PlanTimestamp.

P14 does not accept a separately supplied candle, zone, or upstream result and never reconstructs them. Contradictory identity or provenance throws `ArgumentException`; it is not a `TradePlanRejection`.

### Strategy configuration

`TradePlanOptions` contains exactly:

- `StopBufferPrice >= 0`;
- `TargetRMultiple > 0`;
- `MinimumGrossRR > 0`.

The only models are `DecisionClose`, `ZoneDistalWithAbsoluteBuffer`, and `FixedR`. They are explicit output enums but not selectable V1 alternatives.

### Sizing input

`TradePlanSizingInput` contains exactly:

- `RiskCapital > 0`;
- `RiskValuePerPriceUnitPerQuantity > 0`;
- optional `QuantityStep`, which must be absent or `> 0`.

A valuation factor of `1` is valid only when explicitly supplied. P14 never assumes it.

Malformed configuration/input throws during construction.

## Evaluation and rejection order

After null, enum, UTC, canonical identity, and causal-provenance validation:

1. P13 NoTrade returns ineligible with no plan/rejection.
2. Derive DecisionClose entry and distal-buffer stop.
3. If directional stop geometry is invalid or RiskDistance is not positive, return `P14_INVALID_RISK_GEOMETRY`.
4. Derive one FixedR target, RewardDistance, and GrossRR.
5. If `GrossRR < MinimumGrossRR`, return `P14_RR_TOO_LOW`; equality passes.
6. Derive PerUnitRisk and RawQuantity.
7. Apply optional exact downward quantity-step rounding.
8. If final Quantity is zero, return `P14_QUANTITY_ZERO`.
9. Otherwise emit one TradePlan.

A rejection does not mutate or replace the P13 decision. Rejection ordering above is deterministic. Rank never changes geometry or eligibility.

## Successful TradePlan

A successful immutable plan retains:

- PlanId, DecisionId, SetupId, P13 direction, PlanTimestamp;
- Instrument, Provider, SourceVersion, EntryTimeframe;
- `DecisionClose`, EntryPrice, exact trigger candle provenance;
- `ZoneDistalWithAbsoluteBuffer`, ZoneDistalPrice, StopBufferPrice, StopPrice;
- RiskDistance;
- `FixedR`, TargetRMultiple, TargetPrice, RewardDistance;
- GrossRR and MinimumGrossRR;
- RiskCapital, RiskValuePerPriceUnitPerQuantity, PerUnitRisk, RawQuantity;
- nullable QuantityStep and final Quantity;
- retained nullable P13 Rank, unchanged;
- exact P13 decision/audit evidence and upstream versions/options;
- effective P14 options and sizing input;
- P14 definition version, configuration fingerprint, sizing-input fingerprint, and effective fingerprint.

Collections, if any, are frozen read-only snapshots. P14 V1 produces exactly one primary target represented directly, not a target collection.

## Typed rejection and evaluation result

`TradePlanRejectionReason` contains exactly:

- `P14InvalidRiskGeometry`;
- `P14RrTooLow`;
- `P14QuantityZero`.

A rejection retains the exact P13 decision, PlanTimestamp, reason, effective options/input, fingerprints, and the causally available attempted calculations up to the failed gate. Nullable calculation fields mean “not reached”, not a numeric sentinel.

`TradePlanEvaluationResult` retains the input decision and has exactly one of these states:

- `Ineligible`: Plan null, Rejection null;
- `Planned`: Plan non-null, Rejection null;
- `Rejected`: Plan null, Rejection non-null.

Any contradictory state is impossible through constructors.

## Canonical fingerprints and PlanId

Canonical encoding follows P13 discipline and uses explicit binary framing, never reflection or runtime serialization:

- strings: UTF-8 preceded by signed 32-bit big-endian byte count;
- integers/enums: signed 32-bit big-endian;
- UTC timestamps: signed 64-bit big-endian UTC ticks;
- booleans: one byte;
- nullable values: one presence byte then value when present;
- decimals: invariant `G29` text through string framing;
- SHA-256: 64 lowercase hexadecimal characters.

Schema markers:

- configuration: `P14.CONFIGURATION.BINARY.V1`;
- sizing input: `P14.SIZING_INPUT.BINARY.V1`;
- effective fingerprint: `P14.EFFECTIVE_INPUT.BINARY.V1`;
- PlanId: `P14.PLAN_ID.BINARY.V1`.

Configuration fingerprint order:

1. marker;
2. P14 definition version;
3. StopBufferPrice;
4. TargetRMultiple;
5. MinimumGrossRR.

Sizing-input fingerprint order:

1. marker;
2. RiskCapital;
3. RiskValuePerPriceUnitPerQuantity;
4. QuantityStep presence/value.

Effective fingerprint hashes its marker, P14 definition version, configuration fingerprint, then sizing-input fingerprint.

PlanId hashes, in order:

1. marker;
2. P14 definition version;
3. P13 DecisionId;
4. P12 SetupId;
5. UTC PlanTimestamp ticks;
6. P13 direction;
7. complete Instrument fields, Provider, nullable SourceVersion, EntryTimeframe;
8. P13 definition version and P13 configuration fingerprint;
9. P14 configuration, sizing-input, and effective fingerprints;
10. entry/stop/target model enums;
11. EntryPrice, ZoneDistalPrice, StopBufferPrice, StopPrice, RiskDistance;
12. TargetRMultiple, TargetPrice, RewardDistance, GrossRR, MinimumGrossRR;
13. RiskCapital, valuation factor, PerUnitRisk, RawQuantity, QuantityStep presence/value, final Quantity.

DecisionId already commits to the complete P1-P13 evidence/options graph. PlanId additionally frames the explicit source identity and every plan-affecting P14 value. It excludes P13 rank, wall clock, random values, database identity, CLR identity, later candles, and mutable lifecycle state.

Fixed configuration, sizing-input, effective-fingerprint, and PlanId vectors are required.

## Temporal, replay, and phase guarantees

Same exact P13 decision, P14 options, and sizing input produce the same evaluation and identities independent of culture and process. Re-evaluation does not duplicate or mutate a plan. Appending future candles cannot alter a plan because P14 accepts only frozen P13 evidence and performs no market-data lookup.

P14 does not normalize intended prices to exchange tick size. It does not determine whether entry filled or whether a later wick/close hit stop or target. Same-candle stop/target ordering, costs, opposing zones, path obstruction, multiple exits, account equity, leverage/margin, portfolio constraints, persistence, backtesting, and performance statistics remain outside P14 V1.