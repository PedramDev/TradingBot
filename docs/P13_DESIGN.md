# P13 Hard Filters, Scoring, Ranking, and NO_TRADE Design

## Scope

P13 evaluates only canonical P12 setups that transition to `Triggered` at one explicit UTC decision timestamp. It emits exactly one immutable per-setup `Buy`, `Sell`, or `NoTrade` decision and deterministically ranks accepted decisions within that timestamp's compatible batch.

P13 consumes only exact P12/P3/P4 provenance, touch-time P9 reaction evidence, exact-touch P10 approach evidence, and a P11 context reconstructed at the decision timestamp. It does not rerun upstream analyzers or directly associate P2, P5, P6, P7, or P8 outputs.

P13 does not mutate P12; wait for later P9 evidence; construct entry, invalidation price, stop, target, RR, or size; inspect spread, slippage, execution, account, or portfolio state; persist; backtest; or estimate probability.

Definition version: `P13.DECISION_SCORING.V1`.

## Evaluation boundary

One invocation represents one `DecisionTimestamp` with UTC offset zero. Only P12 `Triggered` lifecycle events satisfying `AvailableAtUtc == DecisionTimestamp` are candidates. Historical Triggered setups from earlier timestamps are not re-evaluated. Watching, Rejected, and Expired setups are not evaluated. No candidates returns an empty result, never a synthetic global NoTrade.

Every selected fact must have `AvailableAtUtc <= DecisionTimestamp`; equality is visible. The P4 FirstTouch, P12 Triggered event, P9 interaction, P10 observation, and P11 `AsOfUtc` must identify the same event-time boundary where applicable. Appending future source state cannot revise a decision.

## Input and provenance coherence

An invocation receives canonical P12, P4, P9, P10, and P11 results plus effective P13 options.

P13 validates before emitting decisions:

- P9 and P10 results reference the exact P4 result supplied to P13 as an additional in-memory safety invariant; deterministic logical provenance remains authoritative across reconstruction or serialization and no runtime address/hash enters an identity;
- the P12 Triggered evidence references the exact P4 FirstTouch object contained by that P4 result;
- P9 and P10 contain exactly one matching FirstTouch observation for each evaluated setup;
- matching uses canonical P3 zone provenance, event kind, complete trigger candle identity/values, touch ordinal, contact mode, penetration value/status, IsFtb, source identity/version, relevant versions/options, and authoritative availability;
- P3/P4/P9/P10 versions and complete effective P1/P3/P4/P9/P10 option graphs are coherent by canonical value equality;
- the P12 trigger's embedded zone, timeframe, effective P12 options, and effective P3 options match the supplied canonical P12 result;
- P11 is constructed through the explicit-manifest path exactly at DecisionTimestamp, contains the configured entry timeframe, retains the same manifest on every available or missing slice, and matches the setup instrument, provider, and source version;
- a candidate's configured entry timeframe equals its P12 timeframe.

Malformed, contradictory, duplicate, or incoherent provenance throws explicitly. It is not a NoTrade reason. P13 never repairs inputs or reruns P3-P12.

## Context hard gate

P11 context is a gate, not a score. P13 never reverses the P12 direction.

| P11 relationship | Buy | Sell |
|---|---|---|
| AlignedBullish | Pass | NoTrade / `P13_CONTEXT_OPPOSED` |
| AlignedBearish | NoTrade / `P13_CONTEXT_OPPOSED` | Pass |
| Mixed | NoTrade / `P13_CONTEXT_CONFLICT` | NoTrade / `P13_CONTEXT_CONFLICT` |
| Neutral | NoTrade / `P13_CONTEXT_NEUTRAL` | NoTrade / `P13_CONTEXT_NEUTRAL` |
| InsufficientData | NoTrade / `P13_CONTEXT_MISSING` | NoTrade / `P13_CONTEXT_MISSING` |

A context-gated decision does not evaluate score components or total score.

## Closed scalar metric catalog

Configuration selects exactly one metric from each family. This is the P13 V1 correlation safeguard.

Zone selectors, from the exact P3 zone:

- `DepartureBodyAtr`
- `DepartureRangeAtr`
- `DepartureCloseBeyondBaseAtr`
- `ZoneWidthAtr`

Reaction selectors, frozen from the exact P9 FirstTouch interaction at DecisionTimestamp:

- `DirectionalWickRange`
- `DirectionalCloseLocation`
- `PenetrationFraction`
- `InsideCloseStreak`

Approach selectors, from the exact P10 FirstTouch observation:

- `NetMovementAtr`
- `AverageSpeedAtrPerBar`
- `DirectionalBarFraction`
- `AverageRangeAtr`
- `RangeChangeRatio`
- `RangeContractionFraction`
- `DistanceToZoneAtr`

The P9 touch-time observation may still be Pending at the decision timestamp. P13 does not map the Pending state itself to a number; it scores only the explicitly selected scalar if that scalar is already available and preserves the touch-time state/status separately for audit. It never reads the final P9 lifecycle snapshot. Directional wick/range and close-location require typed `Available`; penetration requires P4 `Available`; InsideCloseStreak comes only from the touch-time observation and is 0 or 1.

P13 never creates additional contributions from retained raw observations. In particular, NetMovementAtr and AverageSpeedAtrPerBar cannot both contribute because only one Approach selector exists. P11 direction is not scored. P1/P7/P11 information is not independently counted, and P8 is excluded.

## Explicit score mappings

Each family owns one immutable configured `ScoreMapping`. A mapping is an ordered list of score ranges over the complete decimal input domain.

Each range explicitly declares:

- optional lower bound (`null` means negative infinity);
- whether a finite lower bound is included;
- optional upper bound (`null` means positive infinity);
- whether a finite upper bound is included;
- mode: `Constant` or `LinearInterpolation`;
- lower and upper scores in `[0,100]`.

Validation requires:

- at least one range;
- first lower bound is unbounded and last upper bound is unbounded;
- every finite range has lower `<` upper;
- adjacent bounds are numerically equal;
- exactly one adjacent range owns each shared boundary;
- no gap or overlap;
- Constant ranges have equal endpoint scores;
- LinearInterpolation ranges have two finite bounds;
- all scores are in `[0,100]`.

Constant mode returns its configured score. LinearInterpolation explicitly calculates

`LowerScore + ((Metric - LowerBound) / (UpperBound - LowerBound)) * (UpperScore - LowerScore)`.

No implicit clamping, interpolation, imputation, favorable direction, or production mapping defaults exist. Invalid or incomplete mappings fail option construction.

## Missing evidence

Required selected scalar evidence must be available:

- unavailable Reaction produces NoTrade with `P13_REACTION_MISSING`;
- unavailable Approach produces NoTrade with `P13_APPROACH_MISSING`;
- unavailable Zone/scoring evidence produces NoTrade with `P13_SCORE_COMPONENT_MISSING`.

`InsufficientHistory`, `ZeroDenominator`, `NotObserved`, and other statuses remain distinct in immutable audit evidence and are never converted to zero or neutral. Evidence-missing decisions do not calculate a total score.

## Weights, total, and threshold

Options require explicit decimal Zone, Reaction, and Approach weights and an explicit MinimumAcceptanceScore. There are no production defaults.

Weights must be non-negative, at least one must be positive, and their configured sum must equal exactly `100m`. P13 performs no implicit normalization. MinimumAcceptanceScore must be in `[0,100]`.

The total score is calculated with checked decimal arithmetic:

`TotalScore = (ZoneScore*ZoneWeight + ReactionScore*ReactionWeight + ApproachScore*ApproachWeight) / 100m`.

P13 performs no application-level rounding. .NET decimal arithmetic is authoritative; canonical identity encoding uses invariant `G29`, so insignificant scale does not affect identity.

`TotalScore >= MinimumAcceptanceScore` preserves the P12 Buy/Sell direction and adds `P13_ACCEPTED`. A lower score emits NoTrade with `P13_SCORE_BELOW_THRESHOLD`. Equality is accepted. Scores are analytical indices, never probabilities.

## Reason ordering and hard-gate results

Reason codes use fixed enum order:

1. `P13_CONTEXT_MISSING`
2. `P13_CONTEXT_NEUTRAL`
3. `P13_CONTEXT_CONFLICT`
4. `P13_CONTEXT_OPPOSED`
5. `P13_REACTION_MISSING`
6. `P13_APPROACH_MISSING`
7. `P13_SCORE_COMPONENT_MISSING`
8. `P13_SCORE_BELOW_THRESHOLD`
9. `P13_ACCEPTED`

Each decision exposes immutable gate results. Context is evaluated first, then required evidence, then score threshold. Lifecycle/provenance contradictions throw and are never hidden behind a gate result or reason.

## Canonical encoding, identity, configuration, and audit evidence

The configuration fingerprint is lowercase SHA-256 over an explicit canonical field-order encoding containing:

- P13 definition and configuration-schema versions;
- entry timeframe;
- all three selectors;
- every ordered mapping range, boundary ownership flag, mode, and score;
- all three weights;
- MinimumAcceptanceScore.

The canonical format is binary and independent of runtime serializer/property order:

- configuration marker is the UTF-8 string `P13.CONFIGURATION.BINARY.V1`;
- DecisionId marker is the UTF-8 string `P13.DECISION_ID.BINARY.V1`;
- every string is UTF-8 preceded by a signed 32-bit big-endian byte count;
- every enum and integer is its defined signed 32-bit big-endian value;
- UTC time is signed 64-bit big-endian `DateTimeOffset.UtcTicks` after validation of offset zero;
- boolean is one byte, `0x00` false and `0x01` true;
- nullable values are one presence byte followed by the value only when present;
- decimal is invariant `G29` numeric text written through the string framing above;
- every sequence is preceded by a signed 32-bit big-endian count;
- mappings are written in configured order; each range writes lower presence/value, lower-inclusion boolean, upper presence/value, upper-inclusion boolean, mode enum, lower score, then upper score;
- nested options are written in explicit constructor/property order, never reflection or serializer order;
- SHA-256 is rendered as 64 lowercase hexadecimal characters.

The P13 configuration payload field order is marker, P13 definition version, entry timeframe minutes, Zone selector/mapping, Reaction selector/mapping, Approach selector/mapping, Zone/Reaction/Approach weights, then threshold. The fixed V1 configuration test vector is `563c8622b654a16fa2d776354aa2e473c39a0604980e2e18d3fb3f5c53bb11f1` for the repository fixture.

`DecisionId` is lowercase SHA-256 over, in order: DecisionId marker; SetupId; UTC DecisionTimestamp ticks; P13 definition version; P13 configuration fingerprint; P1/P3/P4/P9/P10/P11/P12 definition versions; complete P12, P3/P1, P9, P10, and P11 effective options; manifested P11 source identity and relationship; per-slice effective P7/P2/P6 option graphs ordered by timeframe; and the three frozen selected metric identities/statuses/nullable values. The fixed V1 DecisionId test vector is `f2d48b04f0b7bf408634eb4fc57adb2ee6fe6921fa040c3da3541c6c511c9de6` for the repository fixture. It excludes rank, later state, wall clock, random values, database identity, process state, and CLR object identity.

Nested DecisionId fields have this exact V1 order:

1. P12 options: entry-timeframe minutes, maximum watching bars.
2. P3/P1 options: ATR period, ATR-percentile lookback, maximum base candles, base max Range/ATR, base max Body/Range, leg min Body/ATR.
3. P9 options: the complete P3/P1 sequence again, minimum rejection wick/range, minimum rejection close location, minimum rejection penetration, acceptance consecutive closes.
4. P10 options: the complete P3/P1 sequence again, approach lookback bars.
5. P11: configured-timeframe count and ascending timeframe minutes; manifest Venue, Symbol, BaseAsset, QuoteAsset, InstrumentType, Provider, nullable SourceVersion; aggregate relationship enum; slice count; then slices in ascending timeframe order.
6. Each P11 slice: timeframe minutes; nullable P7 options; nullable P2 options; nullable P6 options. P7 writes P2 options, P1 options, trend-confirmation bars, low-enter, low-exit, high-exit, high-enter. P2 writes Micro left/right, Minor left/right, Major left/right, structure-degree enum, equal tolerance, break tolerance. P6 writes P2 options, penetration tolerance, include-previous-day-levels boolean.
7. Each selected metric in Zone, Reaction, Approach order: family enum, selector name string, evidence-status enum, nullable decimal value, upstream-status string.

Repeated nested option graphs are intentional framing and are not deduplicated. Any ordering or framing change requires a new schema marker and fixed vectors.

Each immutable decision retains DecisionId, SetupId, P12 direction, DecisionTimestamp, final decision, gate results, available family/total scores, threshold, reasons, nullable rank, selectors, frozen raw selected evidence and statuses, complete mappings, weights, upstream versions/options/provenance, P13 options/version, and configuration fingerprint. Collections are copied to read-only snapshots.

## Ranking

Only accepted Buy/Sell decisions are ranked. NoTrade rank is null. One evaluation invocation accepts only one coherent canonical source context and rejects mixed-source candidate/evidence combinations before ranking. A ranking batch is fixed by instrument, provider, source version, entry timeframe, exact DecisionTimestamp, and P13 configuration fingerprint. Rank numbering restarts at one for each compatible batch; flat output is allowed because every decision retains the complete batch key.

Accepted decisions sort by:

1. TotalScore descending;
2. ZoneScore descending;
3. ReactionScore descending;
4. ApproachScore descending;
5. SetupId value ascending with ordinal comparison.

Ranks are one-based positions in that deterministic order; ties still receive distinct positions through SetupId. Ranking never changes a decision.

## Temporal and phase guarantees

Same canonical inputs/options/timestamp produce logically equivalent IDs, decisions, ordering, and evidence. Replaying or extending future input produces no duplicate or rewritten decision. Prefix construction at DecisionTimestamp and full-source historical construction at the same timestamp are equivalent.

P13 is analytical and in-memory. It adds no PostgreSQL schema, EF migration, persistence, P14 risk/RR, P15 backtest, execution, account, or portfolio behavior.
