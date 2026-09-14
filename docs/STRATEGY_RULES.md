# Strategy Rules and Glossary

This document separates agreed design principles from definitions that still need research.

## Important status convention

Every concept must be marked as:
- DEFINED
- EXPERIMENTAL
- UNDEFINED

Do not use UNDEFINED concepts in production decisions.

## Candle anatomy — DEFINED

For candle O,H,L,C:

- Range = High - Low
- Body = abs(Close - Open)
- UpperWick = High - max(Open, Close)
- LowerWick = min(Open, Close) - Low

Handle zero-range candles explicitly.

Normalize where useful:
- RangeAtr = Range / ATR
- BodyAtr = Body / ATR
- UpperWickRange = UpperWick / Range
- LowerWickRange = LowerWick / Range

## ATR — DEFINED

P1 definition version: `P1.CANDLE_FEATURES.V1`.

- `TR[0] = High[0] - Low[0]`.
- For later candles, `TR[i] = max(High[i] - Low[i], abs(High[i] - Close[i-1]), abs(Low[i] - Close[i-1]))`.
- ATR uses Wilder smoothing with configurable positive period `n`, default `14`.
- The first ATR is available on candle index `n - 1` and is the arithmetic mean of the first `n` True Ranges.
- Later values use `ATR[i] = ATR[i-1] + ((TR[i] - ATR[i-1]) / n)`.
- Earlier values are explicitly `InsufficientHistory`; period `1` is valid.
- ATR and candle features become observable only at the corresponding closed candle's `CloseTimeUtc`.
- `RangeAtr` and `BodyAtr` are unavailable with `ZeroDenominator` when an available ATR is zero.

ATR percentile compares the current available ATR with a configurable rolling window of prior available ATR values (default `100`). The current value is excluded from its own reference window. With `L` prior values below the current ATR and `E` equal to it, percentile rank is `(L + 0.5 * E) / window`. It remains `InsufficientHistory` until the prior window is full.

Parameters and formula version are exposed with every calculated series. These defaults are research parameters, not validated trading truths.

## Swing — DEFINED

P2 definition version: `P2.SWING_STRUCTURE.V1`.

- A strict swing high is greater than every high in its configured left/right window; a strict swing low is less than every low.
- Equal neighboring extremes invalidate that pivot side.
- Default windows are Micro `2/2`, Minor `5/5`, and Major `10/10`; all are configurable positive counts.
- An outside candle may independently be both a high and low swing.
- `OccurredAtUtc` is the pivot candle close; `ConfirmedAtUtc` and availability are the final right-window candle close.
- Same-side confirmed swings classify as HH/LH/EH or HL/LL/EL using configurable non-negative absolute equality tolerance, default zero.
- Structure is Bull only for latest HH+HL, Bear only for latest LH+LL, and Indeterminate otherwise.

## BOS / CHoCH — DEFINED

- The structure degree is configurable and defaults to Minor.
- A bullish break requires `Close > swingHigh + tolerance`; bearish requires `Close < swingLow - tolerance`.
- Break tolerance is a configurable non-negative absolute price distance, default zero.
- Exact boundary equality is not a break.
- Wick penetration without a close beyond the boundary is a false-break candidate and does not consume the level.
- No extra follow-through bar is required.
- In Bull structure, bullish break is BOS and bearish break is CHoCH; Bear structure is the inverse; Indeterminate produces an unclassified break.
- Each swing level emits at most one close break. Breaks and wick candidates become available at the trigger candle close.

## Supply / Demand — DEFINED

P3 definition version: `P3.SUPPLY_DEMAND.V1`.

- A base is a maximal run of 1-3 closed candles (configurable maximum) where ATR is positive/available, `Range/ATR <= 1`, Range is positive, and `Body/Range <= 0.5` by default.
- Runs longer than the maximum are rejected whole. Zero-range/zero-ATR/unavailable-ATR candles are not bases.
- Base classification has precedence: a candle satisfying both inclusive base and leg thresholds belongs to the maximal base run and cannot simultaneously be a leg.
- Arrival and departure are exactly the adjacent candles around the run. Each must be non-doji with `Body/ATR >= 0.5` by default.
- Bullish departure must close strictly above the full base High; bearish departure strictly below the full base Low.
- Arrival/departure direction defines RBR, DBR, DBD, or RBD.
- Demand: Distal is minimum base Low; Proximal is maximum base body top.
- Supply: Proximal is minimum base body bottom; Distal is maximum base High.
- Creation occurrence is final base close; confirmation and availability are departure close.
- Departure Body/ATR, Range/ATR, and close-distance/ATR remain separate raw metrics; no aggregate quality score is asserted.
- Demand invalidates on the first later strict close below Distal; Supply on strict close above Distal. Equality and wick-only penetration do not invalidate.
- Same-type Active intervals overlap/touch inclusively. A newly active zone emits a non-destructive transitive merge snapshot; raw zones remain unchanged.
- Proper same-type containment emits a nested relationship; equal intervals are not nesting.
- Every result retains an immutable read-only copy of the complete canonical input
  candle sequence, including empty and zero-zone results. This is additive
  provenance and does not alter detection, identity, or availability.
- Touch count, freshness, FTB, weakening, and expiry remain P4 concerns.

Defaults are configurable research hypotheses, not validated market facts.

## FTB / Freshness — DEFINED

P4 definition version: `P4.FTB_FRESHNESS.V1`.

- Analysis is closed-candle and same-stream only. A zone is touch-eligible beginning with the candle after its P3 confirmation/departure close; creation/base/departure candles never touch it.
- A zone starts armed from its favorable departure side. Demand's favorable side is a strict close above UpperBound; Supply's is a strict close below LowerBound.
- An armed candle touches when its full `[Low, High]` intersects the closed zone interval inclusively. Body contact is reported when `[min(Open, Close), max(Open, Close)]` also intersects; otherwise contact is wick-only.
- One continuous intersection is one return episode. A touch disarms the zone. A later favorable-side close re-arms it but is not itself a touch.
- The first valid touch is FTB, later valid episodes are Retested, and `IsFresh` is exactly `TouchCount == 0`.
- Demand penetration is `clamp((UpperBound - Low) / Width, 0, 1)`; Supply penetration is `clamp((High - LowerBound) / Width, 0, 1)`. Zero-width touched zones report typed `ZeroDenominator`; untouched zones report `NotObserved`.
- Gap-through requires a prior favorable-side close and a current open strictly beyond Distal. It emits GapThrough, never touch. A favorable close may re-arm for a later candle.
- P3 strict close invalidation is evaluated before touch. A same-close GapThrough event precedes Invalidated; an invalidating candle cannot touch. Equality at Distal does not invalidate.
- Age is elapsed closed bars from confirmation and freezes at invalidation. Invalidation without a touch leaves `IsFresh = true` while state is Invalidated.
- Events are ordered by availability close, zone ID, and event kind. P4 does not infer higher-timeframe interaction, expiry, weakening, approach quality, fill, or gap lifecycle.
- Zone snapshots and append-only events are persisted with P1/P3/P4 versions and effective detector configuration.

## Gap / Imbalance — DEFINED

P5 definition version: `P5.GAP_IMBALANCE.V1`.

- P5 detects only three-candle wick FVGs at the third candle close.
- Bullish iff `Third.Low > First.High`; bounds are `[First.High, Third.Low]`.
- Bearish iff `Third.High < First.Low`; bounds are `[Third.High, First.Low]`.
- Equality is not a gap. The middle candle has no P5 direction/displacement requirement.
- Created, Confirmed, and Available timestamps are all the third candle close.
- Size is UpperBound minus LowerBound. Size/ATR uses only third-candle ATR and preserves InsufficientHistory/ZeroDenominator states.
- Default minimum Size/ATR is zero; a positive threshold requires an Available value and comparison is inclusive.
- Fill begins on the next candle and uses wick penetration, clamped to `[0,1]`, as a monotonic maximum.
- States are Untouched at 0, PartiallyFilled in `(0,0.5)`, HalfFilled in `[0.5,1)`, and FullyFilled at 1.
- Bullish invalidation is a strict close below LowerBound; Bearish is a strict close above UpperBound. Equality fully fills without invalidating.
- A same-close strict invalidation emits 100% FillIncreased then Invalidated; FullyFilled and Invalidated are terminal.
- Consecutive triplets are independent. Opening/session gaps, P4 GapThrough, P8 displacement, MTF, scoring, and persistence are outside P5.

## Node — UNDEFINED / RESEARCH FEATURE

Possible interpretation:
price acceptance / concentration area.

Potential observable features:
- count of closes in a band
- time spent in a band
- traded volume if trustworthy
- local density

Do not implement until its meaning is agreed.

## Spike / Displacement — DEFINED

P8 definition version: `P8.SPIKE_DISPLACEMENT.V1`.

- A Spike is a non-doji closed candle meeting configurable inclusive Range/ATR,
  Body/ATR, Body/Range, and directional close-location thresholds.
- Defaults are respectively 1.5, 1.0, 0.60, and 0.75. Unavailable ATR,
  zero ATR, or zero range cannot qualify.
- Directional speed is close-to-close movement from exactly the configured prior
  bar (default 3), normalized by current same-close ATR. Default minimum is 1.0.
- A Spike becomes a Displacement candidate only when speed qualifies and its
  close strictly breaks every prior High/Low in the configured window (default
  3). Equality is not breakout.
- Candidate creation is available at source close. Same-direction P2 BOS/CHoCH
  and P5 gap creation are metadata only and never mandatory gates.
- Follow-through freezes source ATR and body midpoint. Within the next configured
  closed bars (default 2), directional close distance of at least 0.5 source ATR
  confirms at the first qualifying close; equality qualifies.
- A complete horizon without confirmation fails at its final close. Failure is
  an ExhaustionCandidate only when that final close strictly crosses the frozen
  source midpoint opposite direction. An incomplete horizon remains Pending.
- P8 outputs immutable Spike observations, candidate snapshots, and lifecycle
  events. It does not infer P9 rejection/acceptance, setups, scores, MTF context,
  persistence, backtests, or execution intent.

## Shadow / Rejection / Acceptance — DEFINED

P9 definition version: `P9.ZONE_REACTION.V1`.

- P9 analyzes only P4 FirstTouch/Retested episodes for raw P3 Supply/Demand
  zones. Activated and GapThrough events do not create interactions.
- Demand directional shadow is LowerWick/Range and close location is
  `(Close-Low)/Range`; Supply uses UpperWick/Range and `(High-Close)/Range`.
- Rejection occurs only on the initiating touch close when price closes strictly
  back beyond the favorable proximal boundary and configurable inclusive shadow,
  close-location, and available P4 penetration thresholds qualify.
- Defaults are 0.50 shadow/range, 0.75 close location, and zero minimum
  penetration. Zero-range or zero-width typed metrics cannot reject. Wick size
  alone is never rejection; favorable-boundary equality is not close-back.
- Otherwise Acceptance requires configurable consecutive closes inside the
  closed zone interval, default 2, beginning with the touch candle. Inclusive
  boundary closes count and any outside close resets the streak.
- P4 invalidation has precedence. A next P4 touch makes a still-pending prior
  episode Inconclusive before that candle initializes the new episode. End-of-
  input leaves incomplete evidence Pending without backdating.
- P9 additionally exposes a touch-time-only observation whose streak is 0 or 1
  and whose immediate classification cannot include future acceptance,
  invalidation, inconclusive state, terminal time, or later streak accumulation.
- The provenance-safe P9 path consumes and retains an explicitly supplied exact
  P4 result after canonical source and effective-option validation; it does not
  rerun P3/P4. The legacy path and final lifecycle behavior remain unchanged.
- P9 emits no liquidity/gap-area reactions, approach quality, setup, score, MTF,
  persistence, backtest, or execution decision.

## Liquidity / Sweep / Break — DEFINED

P6 definition version: `P6.LIQUIDITY_SWEEP.V1`.

- P6 consumes only closed candles and P2 confirmed swings at the configured structure degree, default Minor.
- Each selected confirmed swing creates an independent SwingHigh/SwingLow level only at confirmation.
- P2 EqualHigh/EqualLow labels create closed-range pools from consecutive same-side equal swings. Active pools extend causally; terminal pools never reopen.
- P2 absolute equality tolerance controls pool membership. P6 does not independently reclassify equality.
- A complete UTC calendar day creates PreviousDayHigh/PreviousDayLow at next-day `00:00 UTC`; partial, midnight-spanning, or non-divisor timeframe days do not qualify.
- High-side break is a strict close above UpperBound by more than configured penetration tolerance. High-side sweep requires a wick above by more than tolerance and strict close below LowerBound.
- Low-side break/sweep are the exact directional inverses. Equality at tolerated outer or close-back boundaries is neutral.
- Break is evaluated before sweep. A wick beyond with close inside a pool is neither.
- Created/Extended/Swept/Broken events are available at the relevant closed-candle timestamp; creation and extension candles cannot sweep/break the new state.
- Swept and Broken are terminal. No future continuation/follow-through is required or used.
- Swing levels, pools, and previous-day levels remain independent analytical evidence. P6 does not persist, score, or create setups.

## Approach Quality — DEFINED METRICS

P10 definition version: `P10.APPROACH_QUALITY.V1`.

- Every P4 FirstTouch/Retested event receives exactly the configured number of
  immediately preceding candles, default 3; the touch candle is excluded.
- Every window candle must be strictly after P3 confirmation/departure. Otherwise
  the observation remains present with typed InsufficientHistory metrics.
- Direction toward Demand is down and toward Supply is up. Reference ATR is P1
  ATR at the final pre-touch close.
- P10 emits signed NetMovement/ATR, AverageSpeed/ATR-per-bar, directional-body
  fraction, average Range/ATR, last/first range ratio, strict adjacent range-
  contraction fraction, and signed pre-touch distance-to-proximal/ATR.
- Zero reference ATR and zero first range retain ZeroDenominator. A one-candle
  window has InsufficientHistory contraction. Equality is not contraction.
- Metrics are raw and separate. Net movement and average speed are correlated and
  must not be double-counted as independent evidence without validation.
- The provenance-safe P10 path consumes and retains an explicitly supplied exact
  P4 result after canonical source and effective-option validation; it does not
  rerun P3/P4. The legacy path and metric formulas remain unchanged.
- P10 emits no composite approach score, quality label, gate, setup, MTF context,
  persistence, backtest, or execution decision.

## Multi-Timeframe Context — DEFINED FACTUAL CONTEXT

P11 definition version: `P11.MULTI_TIMEFRAME_CONTEXT.V1`.

- Context uses only an explicit, unique, strictly duration-ordered configured
  timeframe set. The set is not hardcoded and ordering grants no precedence.
- P11 consumes canonical closed candles and already-computed P2, P6, and P7
  outputs. It never resamples, reruns detectors, or synthesizes missing state.
- At evaluation time T, every selected candle/state/event must satisfy its
  authoritative `AvailableAtUtc <= T`; equality is visible.
- P7 BullTrend/BearTrend map to Bullish/Bearish. Transition/Range map to Neutral.
  Missing or InsufficientHistory maps to Missing, never Neutral.
- Any configured slice missing a valid directional state yields InsufficientData.
  Otherwise all directional slices bullish yields AlignedBullish, all bearish
  yields AlignedBearish, both present yields Mixed, and none yields Neutral.
- Neutral does not conflict. Counts, timeframe magnitude, and configured ordering
  never vote, override, weight, or resolve a conflict.
- Slices preserve the latest closed candle, selected-degree confirmed P2 high/low,
  latest P2 transition/event, and latest event-time-safe P6 event per level ID.
- P6 final snapshots are not used for historical reconstruction because their
  state or equal-pool geometry may include later information.
- The provenance-safe P11 path requires and retains one explicit Instrument,
  Provider, and SourceVersion manifest on the result and every configured slice,
  including missing slices. Non-empty sources must match it; missing slices stay
  Missing and no state is synthesized. The legacy manifest-less path remains.
- P11 is factual context only. Agreement requirements, counter-trend permission,
  weighting, signals, setup detection, persistence, scoring, backtesting, and
  execution are downstream concerns.

## Setup Detection — DEFINED FTB CANDIDATES

P12 definition version: `P12.SETUP_DETECTION.V1`.

- P12 runs on one explicit configured timeframe and consumes only canonical closed
  candles plus canonical P3/P4 outputs from that same stream. It never resamples.
- P12 compares every supplied candle value and position against P3's retained
  complete source sequence and never reruns P3/P4. Historical lifecycle validation
  uses only P3/P4 facts available by the requested UTC boundary.
- Every raw P3 Demand zone creates one `DemandFtb` Buy setup and every raw Supply
  zone creates one `SupplyFtb` Sell setup at authoritative confirmation.
- Created and Watching are separate lifecycle events at the same confirmation
  timestamp. A matching P4 FirstTouch triggers once. Retested never creates or
  retriggers an FTB setup.
- A matching authoritative P3/P4 invalidation before FirstTouch rejects the setup.
  Triggered, Rejected, and Expired are terminal within P12.
- `MaxWatchingBars` is positive and configurable. Candles 1 through N after zone
  confirmation are the watching window; confirmation is excluded. P4 events are
  processed before expiry, so FirstTouch on candle N triggers instead of expiring.
- Setup IDs are deterministic lowercase SHA-256 identities over explicit canonical
  source, instrument, timeframe, natural zone provenance, family/direction,
  P1/P3/P4/P12 versions, and effective versioned P12 configuration.
- Each transition freezes only its event-time P3/P4/candle provenance, versions,
  source identity, and effective options. Replay and historical reconstruction do
  not duplicate or rewrite prior facts.
- Sweep/CHoCH/Gap/Breakout families, P11/confluence interpretation, hard filters,
  scores, ranking, NO_TRADE, risk, execution, backtesting, and persistence are not
  P12 behavior.

## Hard Filters, Scoring, Ranking, and NO_TRADE — DEFINED V1

P13 definition version: `P13.DECISION_SCORING.V1`.

- P13 evaluates only P12 Triggered events exactly at the UTC P4 FirstTouch
  availability timestamp and emits one immutable Buy, Sell, or NoTrade decision.
  It never evaluates Watching/Rejected/Expired or revises an emitted decision.
- P13 consumes only the exact P12/P3/P4 provenance, P9 touch-time observation,
  P10 exact-touch observation, and explicit-manifest P11 context available by the
  DecisionTimestamp. Malformed provenance throws and is never converted to
  NoTrade. P13 reruns no upstream analyzer.
- P11 is a hard directional gate: Buy requires AlignedBullish and Sell requires
  AlignedBearish. Opposed, Mixed, Neutral, and InsufficientData map respectively
  to context-opposed, conflict, neutral, and missing NoTrade reasons. P13 never
  reverses P12 direction and creates no Context score.
- Exactly one explicitly configured scalar contributes to each family: one P3
  Zone metric, one touch-time P9 Reaction metric, and one P10 Approach metric.
  Typed unavailable states remain unavailable; no scalar is imputed.
- Each selected metric uses a complete explicit constant/range or finite linear
  mapping to decimal 0..100. Bound ownership is explicit. There is no implicit
  clamp, interpolation, direction, default selector, weight, threshold, or
  trading-quality hypothesis.
- Explicit non-negative Zone/Reaction/Approach weights sum exactly to 100. The
  weighted decimal total is unrounded and `Total >= threshold` accepts.
- Only accepted decisions rank, within coherent Instrument/Provider/SourceVersion,
  entry-timeframe, DecisionTimestamp, and P13-configuration batches. Ordering is
  Total, Zone, Reaction, and Approach descending, then SetupId ordinal ascending.
- Configuration fingerprints and DecisionIds use the explicit versioned canonical
  binary encoding in `docs/P13_DESIGN.md`; runtime serialization and CLR identity
  are excluded. Decision audit evidence is point-in-time and immutable.
- P13 introduces no entry/stop/target/RR/sizing, persistence, backtesting,
  execution, account, or portfolio behavior. Scores are not probabilities.

## Market Regime — P7 baseline

Trend and volatility are orthogonal closed-candle dimensions. Trend uses only
selected-degree P2 swings available at their confirmation close. Before two
confirmed highs and lows it is InsufficientHistory. The latest labels define
Bull Trend only as HigherHigh + HigherLow, Bear Trend only as LowerHigh +
LowerLow, and Range only as EqualHigh + EqualLow. Other sufficient combinations
are Transition.

Bull, Bear, and Range require a configurable number of consecutive candidate
closes (default 2). A differing candidate outputs Transition until confirmed.
A raw Transition resets pending switching but retains the prior stable regime,
so return to that regime is immediate.

Volatility uses the same close's P1 prior-only ATR percentile. Defaults enter
High at `>= 0.80` and retain it above `0.70`; they enter Low at `<= 0.20` and
retain it below `0.30`. Exit equalities are inclusive. Values between active
bands are Normal; unavailable warmup percentile is InsufficientHistory and is
never forward-filled. P1 availability is monotonic after valid-stream warmup.

These defaults are versioned research hypotheses. P7 emits no confidence score,
setup decision, persistence, MTF context, or displacement inference.

## Risk / Reward / Position Sizing — DEFINED V1

P14 definition version: `P14.TRADE_PLAN.V1`.

- P14 consumes one exact immutable P13 decision and never reruns upstream
  analyzers. Buy/Sell is eligible; NoTrade is ineligible and produces no plan or
  rejection.
- Entry is exactly the P4 FirstTouch trigger candle close retained by P13.
- The Buy stop is `Zone.Distal - StopBufferPrice`; the Sell stop is
  `Zone.Distal + StopBufferPrice`. The non-negative buffer is an absolute price
  distance. Buy requires stop below entry and Sell requires stop above entry.
- Risk distance is the directional positive entry-to-stop distance. Equality or
  wrong-side geometry produces `P14_INVALID_RISK_GEOMETRY` without repair.
- The single FixedR target is entry plus/minus `RiskDistance * TargetRMultiple`.
  Reward distance is the directional target distance and GrossRR is reward divided
  by risk. TargetRMultiple is positive; `GrossRR >= MinimumGrossRR` passes.
- Per-unit risk is `RiskDistance * RiskValuePerPriceUnitPerQuantity`. Raw quantity
  is `RiskCapital / PerUnitRisk`. Both sizing inputs are explicit and positive.
- When QuantityStep is present, quantity is rounded down exactly with
  `RawQuantity - (RawQuantity % QuantityStep)`. A zero result is rejected; P14
  never rounds upward.
- All arithmetic is decimal; unrepresentable arithmetic throws. Options, sizing,
  effective inputs, and successful plans have explicit canonical SHA-256
  identities invariant to decimal scale and current culture.
- P14 is analytical and in-memory. It does not model fills, costs, tick sizes,
  opposing zones, path obstruction, account equity, leverage, margin, portfolio
  constraints, persistence, or backtest bar ambiguity.

Alternative entry, stop, and target models remain research candidates and are not
selectable P14 V1 behavior.

## General rule

Any new strategy hypothesis must be introduced as:
1. definition
2. configuration
3. version
4. tests
5. historical evaluation
6. out-of-sample evaluation
before it can become a permanent hard rule.
