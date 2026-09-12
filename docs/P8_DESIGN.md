# P8 Spike / Displacement Design

## Scope

P8 implements deterministic closed-candle Spike and Displacement analysis in pure `TradingBot.Analysis`. It reuses P1 candle features, optionally annotates same-close P2 BOS/CHoCH and P5 gap evidence, and tracks a causal follow-through lifecycle.

P8 excludes wick rejection/acceptance (P9), approach quality, setup decisions, scoring, MTF, persistence, backtesting, and execution.

Definition version: `P8.SPIKE_DISPLACEMENT.V1`.

## Inputs and options

The analyzer accepts one valid chronological contiguous candle stream and effective options:

- P1 `CandleFeatureOptions`;
- P2 `SwingStructureOptions` for metadata only;
- `MinimumRangeAtr`, default `1.5`, nonnegative;
- `MinimumBodyAtr`, default `1.0`, nonnegative;
- `MinimumBodyRange`, default `0.60`, in `[0,1]`;
- `MinimumDirectionalCloseLocation`, default `0.75`, in `[0,1]`;
- positive `SpeedLookbackBars`, default `3`;
- `MinimumSpeedAtr`, default `1.0`, nonnegative;
- positive `BreakoutLookbackBars`, default `3`;
- positive `FollowThroughHorizonBars`, default `2`;
- `MinimumFollowThroughAtr`, default `0.5`, nonnegative.

All prices and ratios use `decimal`. Null and invalid streams fail explicitly. Empty input returns an empty versioned result.

## Direction and normalized metrics

A candle is Bullish iff `Close > Open`, Bearish iff `Close < Open`, and neutral iff equality. Neutral candles cannot be Spike or Displacement.

Use same-close P1 Range/ATR and Body/ATR. Body/Range is `abs(Close-Open)/(High-Low)`. Directional close location is:

- Bullish: `(Close-Low)/(High-Low)`;
- Bearish: `(High-Close)/(High-Low)`.

Zero range yields typed ZeroDenominator metrics and cannot qualify. P1 ATR warmup or zero ATR remains typed and cannot qualify. Threshold comparisons are inclusive.

Directional speed uses the close exactly `SpeedLookbackBars` earlier and current same-close ATR:

- Bullish: `(Current.Close-Prior.Close)/CurrentATR`;
- Bearish: `(Prior.Close-Current.Close)/CurrentATR`.

Insufficient lookback, unavailable ATR, or zero ATR yields the corresponding typed unavailable value. Negative speed fails the nonnegative minimum.

## Spike

A directional candle is a Spike iff all are true:

- Range/ATR `>= MinimumRangeAtr`;
- Body/ATR `>= MinimumBodyAtr`;
- Body/Range `>= MinimumBodyRange`;
- directional close location `>= MinimumDirectionalCloseLocation`.

A Spike is available at its source candle close. It is a magnitude/shape observation and is not automatically Displacement.

## Displacement candidate

A Spike is a Displacement candidate iff:

- directional speed is available and `>= MinimumSpeedAtr`;
- Bullish close is strictly greater than every High in the prior `BreakoutLookbackBars`, or Bearish close is strictly less than every prior Low.

The current candle is excluded from the breakout window. Equality is not breakout. The candidate is created and available at source close.

P2 and P5 are independent metadata, not hard filters:

- `HasSameDirectionBos` and `HasSameDirectionChoch` indicate P2 events triggered by the source candle in candidate direction;
- `CreatesSameDirectionGap` indicates a P5 gap created at source close in candidate direction using strict P5 geometry with no positive minimum-size gate.

This avoids treating correlated evidence as multiple mandatory gates before P13 validation.

## Follow-through lifecycle

Each candidate begins Pending. Freeze the source ATR and source body midpoint `(Open+Close)/2`.

Inspect only later closed candles, from source+1 through `FollowThroughHorizonBars`:

- Bullish confirms at the first close where `Later.Close-Source.Close >= MinimumFollowThroughAtr * SourceATR`.
- Bearish confirms at the first close where `Source.Close-Later.Close >= MinimumFollowThroughAtr * SourceATR`.

Confirmation equality qualifies. Confirmed is terminal. If the complete horizon is available without confirmation, emit Failed at the final horizon close; Failed is terminal.

At the same Failed timestamp, additionally mark ExhaustionCandidate iff the final close strictly crosses the source body midpoint opposite direction:

- Bullish source: final close `< midpoint`;
- Bearish source: final close `> midpoint`.

Midpoint equality is not exhaustion. Exhaustion is an annotation on Failed, not a trade signal. If the input ends before the full horizon, state remains Pending and no future result is backdated.

## Outputs and temporal guarantees

Return immutable/read-only Spike observations, Displacement snapshots, and lifecycle events. Retain P1/P2/P5/P8 versions and effective options. Events sort by availability, candidate identity, then event kind.

Appending future candles cannot change prior emitted events. It may advance a previously Pending candidate only at the newly available close. No forming candle, future ATR, future structural confirmation, future gap, wall clock, or random input is used.

## Required tests

Cover normal, equality, warmup, zero denominator, invalid option/stream, bullish/bearish, doji, strict breakout, speed, Spike-not-Displacement, metadata independence, early confirmation, horizon failure, exhaustion strict midpoint, pending prefixes, deterministic ordering/repeatability, prefix-event invariance, decimal safety, versions/options, and read-only outputs.
