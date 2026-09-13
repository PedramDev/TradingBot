# P10 Approach Quality Design

## Scope

P10 emits separate deterministic fixed-window approach metrics for each P4 FirstTouch/Retested event on a raw P3 Supply/Demand zone. It does not emit a composite score, quality class, filter, setup, or decision.

P10 excludes departure scoring changes, P11 MTF, P12 setup detection, P13 scoring, persistence, backtesting, and execution.

Definition version: `P10.APPROACH_QUALITY.V1`.

## Input and window

The analyzer accepts one valid contiguous closed-candle stream, effective P3 `SupplyDemandOptions`, and positive `LookbackBars` (default 3).

An additive provenance-safe overload accepts the exact authoritative `ZoneFreshnessResult`. It validates that result against the complete canonical candle stream and complete effective P3/P1 option graph, retains the supplied P4 result, and does not rerun P3 or P4. The legacy overload remains behaviorally unchanged.

For a touch at candle index `t`, the approach window is exactly `[t-LookbackBars, t-1]`. The touch candle is excluded. Every window candle must occur strictly after the zone confirmation/departure candle. Otherwise all window-dependent metrics are `InsufficientHistory`; the observation is still emitted.

The window candles are immutable/read-only. Their market data was known at the final pre-touch close. The approach observation itself is associated with and available at the P4 touch close because the interaction identity is not known before that event.

Direction toward Demand is downward; direction toward Supply is upward. All arithmetic uses `decimal`.

## Reference ATR and normalized metrics

Reference ATR is P1 ATR on the last pre-touch candle under the effective P3 feature options. Unavailable ATR yields `InsufficientHistory`; zero ATR yields `ZeroDenominator` for ATR-normalized metrics.

For first window candle `F`, last window candle `L`, and count `N`:

- Demand signed net movement toward zone: `F.Open - L.Close`.
- Supply signed net movement toward zone: `L.Close - F.Open`.
- `NetMovementAtr = signed movement / reference ATR`.
- `AverageSpeedAtrPerBar = NetMovementAtr / N`.
- `DirectionalBarFraction = count(direction-aligned candle bodies) / N`; bearish bodies align toward Demand, bullish toward Supply, and doji aligns with neither.
- `AverageRangeAtr = arithmetic mean of each window candle's P1 Range/ATR`. Any InsufficientHistory dominates; otherwise any ZeroDenominator yields ZeroDenominator.
- `RangeChangeRatio = L.Range / F.Range`. A zero first range yields ZeroDenominator.
- `RangeContractionFraction = count(Later.Range < Previous.Range) / (N-1)`. Equality is not contraction. For `N=1`, it is InsufficientHistory.
- Pre-touch signed distance is `L.Close - Zone.UpperBound` for Demand and `Zone.LowerBound - L.Close` for Supply.
- `DistanceToZoneAtr = signed distance / reference ATR`. Negative values remain explicit rather than clamped.

Net movement and speed are intentionally correlated raw views and must not later be counted as independent evidence without validation.

## Outputs and temporal guarantees

One immutable observation is emitted per P4 touch and retains the raw zone/touch provenance, window bounds, typed metrics, P1/P3/P4/P10 versions, and effective options. Observations order by touch availability, zone ID, and touch ordinal.

Appending future candles cannot change an already emitted observation. No forming candle, touch-candle OHLC metric, future ATR, wall clock, randomness, or future interaction is used in the fixed approach window.

## Required tests

Cover Demand/Supply direction, exact window and touch exclusion, normalized formulas, negative signed values, equality boundaries, insufficient post-confirmation history, ATR warmup/zero, zero first range, one-bar contraction, invalid inputs/options, repeated touches, ordering, repeatability, prefix invariance, decimal safety, versions/options, and read-only outputs.
