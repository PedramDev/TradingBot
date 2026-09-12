# P5 Gap and Imbalance Design

## Scope

P5 implements a deterministic same-timeframe three-candle wick Fair Value Gap (FVG) detector and fill lifecycle:

- strict Bullish/Bearish detection;
- exact bounds, size, and ATR-normalized size;
- monotonic wick-based fill percentage;
- Untouched, PartiallyFilled, HalfFilled, FullyFilled, and Invalidated states;
- immutable chronological lifecycle events.

P5 excludes opening/session gaps, P4 GapThrough reinterpretation, displacement requirements (P8), rejection/acceptance (P9), multi-timeframe interaction (P11), scoring/setups/risk, persistence, backtesting, and execution.

Definition version: `P5.GAP_IMBALANCE.V1`.

## Inputs and stream contract

`GapImbalanceAnalyzer` accepts one chronological, contiguous stream of immutable closed candles and effective `GapImbalanceOptions`. It uses P1 features calculated from the same prefix and remains pure/deterministic in `TradingBot.Analysis`.

The shared stream contract rejects mixed instruments, timeframes, providers, duplicates, missing bars, and out-of-order candles. Empty and shorter-than-three streams return no gaps/events.

## Three-candle detection

For each triplet `(First=i-2, Middle=i-1, Third=i)`, evaluated only at `Third.CloseTimeUtc`:

- Bullish gap iff `Third.Low > First.High`.
- Bearish gap iff `Third.High < First.Low`.
- Equality at either boundary is not a gap.
- The middle candle has no direction, body, displacement, or close-location requirement in P5.

Consecutive/overlapping triplets are independent candidates and may produce independent gap IDs. Detection order is third-candle order. The detector does not infer a one-candle opening/session gap.

## Bounds, timing, and size

Bullish:

- `LowerBound = First.High`;
- `UpperBound = Third.Low`.

Bearish:

- `LowerBound = Third.High`;
- `UpperBound = First.Low`.

For both directions:

- `Size = UpperBound - LowerBound`, strictly positive;
- `CreatedAtUtc = ConfirmedAtUtc = AvailableAtUtc = Third.CloseTimeUtc`.

Although the middle candle may visually create displacement, the gap does not exist as usable information until the third candle closes and establishes the strict wick separation.

## ATR-normalized size and threshold

`SizeAtr = Size / ATR[Third]`:

- positive available ATR -> `Available` value;
- unavailable ATR -> `InsufficientHistory`;
- available zero ATR -> `ZeroDenominator`.

`MinimumSizeAtr` is configurable and nonnegative, default `0`:

- at zero, every strict positive raw gap is retained even when normalized size is unavailable;
- above zero, a gap qualifies only when `SizeAtr` is Available and `SizeAtr >= MinimumSizeAtr`;
- equality at the configured threshold qualifies.

No current/future ATR beyond the third candle is used.

## Fill percentage

Lifecycle evaluation begins with the candle after the third/confirmation candle. The formation triplet cannot fill its own gap.

For width `W = UpperBound - LowerBound`:

Bullish fill depth on a later candle:

`clamp(UpperBound - Candle.Low, 0, W)`.

Bearish fill depth:

`clamp(Candle.High - LowerBound, 0, W)`.

`FillFraction = depth / W`; `FillPercent = 100 * FillFraction`.

The stored fill is the monotonic maximum observed so far. Movement away from the gap never reduces fill. Exact near-boundary contact produces zero additional fill. Any strict entry increases fill. Wick overshoot is clamped to 1.

## Lifecycle states

State is derived from maximum fill unless invalidated:

- `Untouched`: `FillFraction == 0`;
- `PartiallyFilled`: `0 < FillFraction < 0.5`;
- `HalfFilled`: `0.5 <= FillFraction < 1`;
- `FullyFilled`: `FillFraction == 1`;
- `Invalidated`: strict close beyond the far boundary before terminal full-fill completion.

Far boundary:

- Bullish: LowerBound; invalidation iff `Close < LowerBound`.
- Bearish: UpperBound; invalidation iff `Close > UpperBound`.

Equality at the far boundary is not invalidation and is a FullyFilled terminal state. FullyFilled and Invalidated are terminal; later candles emit no events or state changes.

When a candle creates a new maximum fill, emit `FillIncreased`. If the same candle strictly invalidates, emit `FillIncreased` at 100% first and then `Invalidated` at the same close. This ordering preserves both the observed traversal and terminal close result without inventing intrabar sequencing.

## Events and temporal guarantees

Each gap emits:

1. `Created` at third candle close with zero fill and Untouched state;
2. one `FillIncreased` event per later new maximum;
3. optional terminal `Invalidated`.

Events record the gap, trigger candle, state, fill fraction/percent, and availability at trigger close. Global ordering is `(AvailableAtUtc, GapId, Kind)`, with `FillIncreased` before `Invalidated` by enum order.

Appending future candles never rewrites prior events. Final snapshots may advance as later closed candles become available. No wall-clock time, randomness, forming candles, or future-data dependency is permitted.

## Acceptance boundaries

Tests must cover:

- both directions and strict equality rejection;
- exact bounds/size/timing;
- ATR available, warmup, zero, threshold equality/below;
- formation-candle exclusion;
- near/far boundary equality;
- partial, half, full, invalidated, and monotonic max fill;
- same-close fill/invalidation ordering;
- independent consecutive gaps and global event order;
- invalid stream, prefix invariance, repeatability, and immutable outputs.
