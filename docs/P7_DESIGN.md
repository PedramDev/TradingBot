# P7 Market Regime Design

## Scope

P7 implements deterministic closed-candle market-regime classification in pure `TradingBot.Analysis`. It exposes two orthogonal dimensions per candle:

- structural trend: InsufficientHistory, Transition, BullTrend, BearTrend, or Range;
- volatility: InsufficientHistory, Low, Normal, or High.

P7 consumes P2 confirmed structure and P1 prior-only ATR percentile. It excludes confidence/probability, composite scoring, setup decisions, MTF context, sessions, persistence, backtesting, execution, and P8+ spike/displacement behavior.

Definition version: `P7.MARKET_REGIME.V1`.

## Inputs and options

`MarketRegimeAnalyzer` accepts one chronological contiguous stream of immutable closed candles and effective `MarketRegimeOptions`:

- effective `SwingStructureOptions`; its `StructureDegree` selects trend evidence;
- effective `CandleFeatureOptions` for ATR percentile;
- positive `TrendConfirmationBars`, default `2`;
- `LowVolatilityEnter`, default `0.20`;
- `LowVolatilityExit`, default `0.30`;
- `HighVolatilityExit`, default `0.70`;
- `HighVolatilityEnter`, default `0.80`.

Volatility thresholds must satisfy:

`0 <= LowEnter < LowExit <= HighExit < HighEnter <= 1`.

The shared stream contract rejects mixed instrument/timeframe/provider, duplicate, missing, and out-of-order candles. Null is rejected; empty input returns an empty versioned series.

## Structural evidence and raw candidate

At each candle close, only selected-degree P2 swings with `ConfirmedAtUtc <= that close` are visible. Track the latest same-degree high/low label and confirmed count per side.

Raw structural candidate:

1. `InsufficientHistory` until at least two selected-degree confirmed highs and two selected-degree confirmed lows exist.
2. `BullTrend` when latest high is HigherHigh and latest low is HigherLow, exactly matching P2 Bull structure.
3. `BearTrend` when latest high is LowerHigh and latest low is LowerLow, exactly matching P2 Bear structure.
4. `Range` only when latest high is EqualHigh and latest low is EqualLow, using P2 equality tolerance and labels without reclassification.
5. Every other sufficient but mixed/conflicting combination is `Transition`.

Swing occurrence time is never used as availability. Confirmation-close swings are incorporated before classifying that same close, matching P2 semantics.

## Trend confirmation and hysteresis

BullTrend, BearTrend, and Range are stable candidates. A stable candidate must appear for `TrendConfirmationBars` consecutive candle closes before becoming output state.

State machine:

- before any stable regime is confirmed, a sufficient stable candidate under confirmation outputs Transition;
- a raw Transition outputs Transition, resets pending candidate/count, but retains the previously confirmed stable regime as hysteresis memory;
- when raw candidate equals the remembered stable regime, output returns immediately to that stable regime and pending switching is cleared;
- when raw candidate differs from remembered stable regime, output Transition until the new candidate reaches the confirmation count;
- once confirmed, the new candidate becomes remembered and is output at that close;
- InsufficientHistory outputs InsufficientHistory and clears pending switching. It does not fabricate a stable state.

This is state hysteresis, not a confidence score. Threshold equality at the positive integer bar count confirms.

## Volatility regime and threshold hysteresis

Use P1 `AtrPercentile` from the same closed candle. P1 already compares current ATR only with prior available ATR values.

When percentile is unavailable during warmup, output `InsufficientHistory` for that point and do not forward-fill. For a valid fixed-option candle stream, P1 percentile availability is monotonic after warmup, so an unavailable point after a remembered regime is not a reachable public-input state.

For the first available percentile or when remembered state is Normal:

- `High` iff percentile `>= HighEnter`;
- `Low` iff percentile `<= LowEnter`;
- otherwise `Normal`.

From High:

- remain High while percentile `> HighExit`;
- at percentile `<= HighExit`, become Low if also `<= LowEnter`, otherwise Normal.

From Low:

- remain Low while percentile `< LowExit`;
- at percentile `>= LowExit`, become High if also `>= HighEnter`, otherwise Normal.

Thus enter and exit equalities are inclusive at the transition boundary. High and Low cannot overlap under validated threshold ordering.

## Output and temporal guarantees

One immutable `MarketRegimePoint` corresponds to every input candle and contains:

- source candle and `AvailableAtUtc == Source.CloseTimeUtc`;
- raw trend candidate;
- observable trend regime;
- volatility regime;
- source P1 ATR percentile;
- latest confirmed structural labels/counts used at that close.

`MarketRegimeSeries` retains P1, P2, and P7 versions plus effective options in read-only output.

Appending future candles never changes prior points. No wall clock, random value, forming candle, future swing confirmation, current-in-own-percentile leakage, or future follow-through is used.

## Acceptance boundaries

Tests must cover:

- insufficient structural history and exact confirmation availability;
- Bull/Bear/Range raw definitions and mixed Transition;
- initial confirmation, switching delay, pending reset, remembered-state return, and configurable one-bar boundary;
- percentile warmup, first Normal/High/Low, high/low hold bands, inclusive exits, and unavailable non-forward-fill;
- threshold and option validation;
- invalid streams, equality boundaries, deterministic ordering/repeatability, prefix invariance, versions/options, and read-only output;
- no persistence or P8+ behavior.
