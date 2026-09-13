# P11 Multi-Timeframe Context Design

## Scope

P11 constructs deterministic factual point-in-time context from canonical closed candles and already-computed P2, P6, and P7 outputs. It does not resample, rerun detectors, synthesize missing state, resolve conflicts, weight timeframes, create setups/signals, score, persist, backtest, or execute.

Definition version: `P11.MULTI_TIMEFRAME_CONTEXT.V1`.

This contract is consistent with earlier definitions: P0 higher-timeframe candles become available only when complete and closed; P2 swings use confirmation availability; P6 lifecycle events preserve event-time geometry; P7 regime points are available at their source candle close.

## Configuration and sources

`MultiTimeframeContextOptions` contains an explicitly configured non-empty ordered set of unique timeframes. Entries must be strictly increasing by duration. Order represents magnitude only and grants no precedence.

P11 accepts zero or one `TimeframeContextSource` per configured timeframe. Unexpected or duplicate source timeframes are invalid. A source contains:

- canonical closed candles for that timeframe;
- an optional canonical P7 `MarketRegimeSeries`;
- an optional canonical P2 `SwingStructureResult`;
- an optional canonical P6 `LiquiditySweepResult`.

P11 never derives one source from another. Missing sources or outputs remain missing. Non-empty sources across timeframes must identify the same instrument, provider, and source version. Every referenced candle must match its declared timeframe.

An additive provenance-safe construction path requires an immutable `ContextSourceIdentity` manifest containing Instrument, Provider, and SourceVersion. The result and every configured slice retain the manifest, including missing slices. Every non-empty source stream must match it exactly. A manifest mismatch is invalid input. The legacy manifest-less path remains available for backward compatibility but is not valid P13 input.

## As-of construction

The evaluation timestamp `T` must be UTC. Every selection uses `AvailableAtUtc <= T`; equality is visible.

One immutable slice is emitted for every configured timeframe in configured order. It contains, when available:

- latest canonical candle whose close is at or before T;
- latest P7 regime point available at or before T;
- latest selected-degree P2 confirmed high and low;
- latest P2 structure-state transition and structure event;
- latest P6 lifecycle event per liquidity-level ID, reconstructed only from event-time-safe lifecycle events available at or before T.

P6 final level snapshots are not used because a final snapshot may include later lifecycle state or pool geometry. The selected P6 event values are the authoritative as-of provenance.

`SourceStateAvailableAtUtc` is the maximum availability timestamp among the selected source candle/state/event references. If nothing is selectable it is null. `AsOfUtc` remains T.

## Direction and slice status

P7 observable trend is the sole aggregate directional source; P11 does not infer direction from P2 or P6:

- `BullTrend` -> `Bullish`;
- `BearTrend` -> `Bearish`;
- `Transition` or `Range` -> `Neutral`;
- absent P7 point or `InsufficientHistory` -> `Missing`.

Missing/unknown is not neutral. A slice is `Available` when its direction is Bullish, Bearish, or Neutral; otherwise it is `InsufficientData`. Optional P2/P6 absence does not invalidate an otherwise available directional slice.

An explicit manifest never synthesizes missing candles or state. A configured timeframe with no source remains an `InsufficientData`/`Missing` slice while retaining its configured timeframe and manifest identity.

## Aggregate relationship

If any configured slice is `InsufficientData`, aggregate relationship is `InsufficientData`. Otherwise:

- `AlignedBullish`: at least one Bullish slice and no Bearish slice;
- `AlignedBearish`: at least one Bearish slice and no Bullish slice;
- `Mixed`: at least one Bullish and at least one Bearish slice;
- `Neutral`: valid slices exist but none is Bullish or Bearish.

Neutral slices neither create nor resolve directional conflict. Counts, configured order, and timeframe magnitude do not vote or override.

## Temporal and audit guarantees

Appending future candles/results cannot change reconstruction at the same T. A still-open higher-timeframe candle and every derived object available after T are invisible. Context changes only when an approved source object becomes available.

Slices preserve direct canonical references and P1/P2/P6/P7/P11 version metadata plus effective configuration. Collections are copied into read-only form and deterministically ordered. Exposing this provenance satisfies P11 auditability without a schema change.
