# P1 Candle Features and ATR Design

## Scope

P1 implements only pure, deterministic analysis of closed candles:

- candle range, body, upper wick, and lower wick;
- True Range;
- configurable Wilder ATR;
- the documented wick/range and range/body-to-ATR normalized values;
- a trailing ATR percentile-rank foundation;
- explicit readiness and zero-denominator states;
- definition/version and parameter metadata.

P1 creates `TradingBot.Analysis`, which depends only on `TradingBot.Domain`. It does not add persistence, migrations, strategy logic, swing structure, Supply/Demand, FTB, Gap, Liquidity, Regime classification, Spike, Shadow/Rejection, Approach, setup detection, scoring, risk, backtesting, execution, API, Worker, Docker, Testcontainers, or Python.

## Input series contract

A calculation accepts one chronological stream of immutable P0 `Candle` values. Every candle must have the same instrument, timeframe, and provider. Open times must be strictly increasing and each candle must open exactly when the preceding candle closes. Duplicate, out-of-order, missing, and mixed streams are rejected rather than sorted, filled, or repaired. An empty stream returns an empty series.

Each input candle is treated as closed at its `CloseTimeUtc`. A feature point is available only at that close time. Calculations use no wall clock and no candle after the point being calculated. Source-version changes are allowed because every output retains its source candle and therefore its individual provenance.

## Configuration and version

The immutable configuration contains:

- ATR period, default `14`, required to be positive;
- ATR-percentile prior-history lookback, default `100`, required to be positive.

The formulas are identified by definition version `P1.CANDLE_FEATURES.V1`. A result series records the definition version and the effective configuration. Defaults are working conventions and configurable research parameters, not validated trading truths.

## Mathematical definitions

For candle `i` with open `O_i`, high `H_i`, low `L_i`, and close `C_i`:

- `Range_i = H_i - L_i`
- `Body_i = abs(C_i - O_i)`
- `UpperWick_i = H_i - max(O_i, C_i)`
- `LowerWick_i = min(O_i, C_i) - L_i`

For every valid candle:

`Range_i = Body_i + UpperWick_i + LowerWick_i`.

A zero-range candle is valid and produces zero for all anatomy values.

### True Range

For the first candle:

`TR_0 = H_0 - L_0`.

For each later candle:

`TR_i = max(H_i - L_i, abs(H_i - C_(i-1)), abs(L_i - C_(i-1)))`.

The first-candle rule is the selected Wilder convention. True Range is available for every input candle.

### Wilder ATR

For positive period `n`, the first ATR is available at zero-based index `n - 1` and is seeded with the arithmetic mean of the first `n` True Ranges:

`ATR_(n-1) = (TR_0 + ... + TR_(n-1)) / n`.

For `i >= n`:

`ATR_i = ATR_(i-1) + ((TR_i - ATR_(i-1)) / n)`.

The recurrence is algebraically Wilder smoothing and avoids an unnecessary multiplication overflow. Period `1` is valid and gives `ATR_i = TR_i`. Before index `n - 1`, ATR is `InsufficientHistory`. Initial averaging is calculated incrementally in deterministic input order to avoid an unnecessary sum overflow. No analytical rounding is applied beyond .NET `decimal` arithmetic.

### Ratios and normalized values

P1 implements only the values explicitly named by the strategy rules:

- `UpperWickRange = UpperWick / Range`
- `LowerWickRange = LowerWick / Range`
- `RangeAtr = Range / ATR`
- `BodyAtr = Body / ATR`

When `Range == 0`, wick/range values have status `ZeroDenominator`. Before ATR is ready, ATR and ATR-normalized values have status `InsufficientHistory`. When ATR is available but equals zero, ATR retains available value zero while ATR-normalized values have status `ZeroDenominator`. No unavailable result is represented as a misleading numeric zero. Decimal overflow is propagated; values are never clamped or silently rounded.

Wick/body, wick/ATR, close-location, direction, classification, and scoring features are excluded.

### ATR volatility percentile

The percentile foundation ranks the current completed ATR against only the preceding `w` available ATR observations, where `w` is the configured lookback. The current ATR is not included in its own reference distribution.

Let `L` be the number of prior-window ATR values strictly less than the current ATR and `E` the number equal to it:

`AtrPercentile = (L + 0.5 * E) / w`.

The output is in `[0, 1]`. Ties use deterministic mid-rank treatment; an all-equal window produces `0.5`, a current value below all prior values produces `0`, and a value above all prior values produces `1`. The value is `InsufficientHistory` until ATR is available and `w` prior available ATR values exist. With ATR period `n`, the first percentile is available at zero-based candle index `n - 1 + w`. Only the latest `w` preceding ATR values participate.

This primitive does not classify volatility or implement market-regime logic.

## Result model

A calculation returns an immutable series containing definition/configuration metadata and one immutable point per source candle. Each point retains the source candle, exposes `AvailableAtUtc == Source.CloseTimeUtc`, raw anatomy and True Range, and typed feature values.

A typed feature value has one of these states:

- `Available`, with a decimal value;
- `InsufficientHistory`, without a value;
- `ZeroDenominator`, without a value.

Invalid state/value combinations are rejected.

## Edge cases

Tests cover:

- empty and single-candle input;
- null input and invalid configuration;
- bullish, bearish, doji, equal-price, and zero-range candles;
- no-gap, gap-up, and gap-down True Range;
- ATR periods one and greater than available history;
- exact ATR seed and first-ready boundary;
- zero ATR and unavailable normalization;
- percentile first-ready boundary, ties, extremes, and rolling-window eviction;
- mixed instrument/timeframe/provider streams;
- duplicate, missing, and out-of-order input;
- decimal precision/boundary behavior;
- deterministic reruns;
- prefix invariance and appending extreme future candles;
- UTC close-time availability.

## Persistence

P1 has no persistence requirement. No EF model, database table, migration, or repository is added. Inputs remain traceable through the retained immutable source candle, while definition/configuration metadata can be persisted by a later research phase without changing P1 formulas.
