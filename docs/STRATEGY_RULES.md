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

## Supply / Demand — UNDEFINED until P3

Candidate visual families:
- Rally-Base-Rally
- Drop-Base-Rally
- Drop-Base-Drop
- Rally-Base-Drop

Need definitions for:
- base candle
- number of base candles
- proximal/distal
- departure
- minimum displacement
- width
- invalidation
- merge
- overlap
- nested zones

These are hypotheses, not facts.

## FTB — PARTIALLY DEFINED

Concept:
First valid return to a fresh zone after its creation/confirmation.

Must define:
- what counts as a touch
- wick/body rules
- exact boundary inclusion
- gap-through behavior
- touch on creation candles
- higher/lower timeframe interaction
- invalidation before first return

Persist touch count/state.

## Gap / Imbalance — UNDEFINED until P5

Need exact definition.
Do not assume a specific FVG implementation without documenting it.

Store:
- bounds
- direction
- size
- ATR-normalized size
- fill percentage
- lifecycle

## Node — UNDEFINED / RESEARCH FEATURE

Possible interpretation:
price acceptance / concentration area.

Potential observable features:
- count of closes in a band
- time spent in a band
- traded volume if trustworthy
- local density

Do not implement until its meaning is agreed.

## Spike — UNDEFINED until P8

Candidate measurements:
- Range / ATR
- Body / ATR
- Body / Range
- Close location
- speed over N bars

Spike is not automatically displacement.

## Displacement — UNDEFINED until P8

Should represent an effective directional move, potentially including:
- normalized distance
- speed
- structure break
- imbalance creation
- close quality
- follow-through

## Shadow / Rejection — UNDEFINED until P9

Wick size alone is not a signal.

Context may include:
- wick/range
- wick/body
- zone penetration
- close back outside/inside zone
- time spent in zone
- next-bar/follow-through if it is only used after available

## Acceptance — UNDEFINED until P9

Candidate concepts:
- multiple closes inside zone
- time at price
- reduced rejection
- persistent penetration

## Liquidity Sweep vs Break — UNDEFINED until P6

Must distinguish:
- temporary penetration + close back
from
- accepted close beyond + continuation/follow-through

No future follow-through may be used before it occurs.

## Approach Quality — UNDEFINED until P10

Candidate features:
- speed toward zone
- ATR-normalized directional movement
- candle count
- compression
- range contraction
- momentum
- gap toward zone

Departure and return/approach must be scored independently.

## Market Regime — UNDEFINED until P7

Target states:
- Bull Trend
- Bear Trend
- Range
- High Volatility
- Low Volatility
- Transition

Avoid unstable state-flipping; use hysteresis if validated.

## Risk/Reward

Risk model must be independent from setup detection.

Potential stops:
- distal based
- structure based
- ATR based
- sweep based

Potential entries:
- Aggressive: limit inside zone
- Normal: reaction/rejection
- Conservative: structure confirmation + retest

These are research variants, not predetermined winners.

## General rule

Any new strategy hypothesis must be introduced as:
1. definition
2. configuration
3. version
4. tests
5. historical evaluation
6. out-of-sample evaluation
before it can become a permanent hard rule.
