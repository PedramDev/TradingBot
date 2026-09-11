# P2 Swing Structure Design

## Scope

P2 implements deterministic closed-candle swing and market-structure analysis:

- strict local swing highs and lows;
- configurable Micro, Minor, and Major pivot windows;
- delayed confirmation timestamps;
- HH, HL, LH, LL and equal-swing classification;
- Bull, Bear, and Indeterminate structure state;
- close-confirmed BOS and CHoCH;
- wick-only false-break candidates.

P2 excludes Supply/Demand, zones, FTB, Gap, Liquidity pools/sweeps, Regime classification, Spike/Displacement, rejection, approach, setup/scoring, risk, backtesting, execution, and persistence.

Definition version: `P2.SWING_STRUCTURE.V1`.

## Inputs and stream contract

Input is one strictly chronological, contiguous stream of immutable closed P0 candles for one instrument, timeframe, and provider. Invalid, mixed, duplicate, missing, or out-of-order streams are rejected without repair. Empty input returns no swings or events.

All prices use `decimal`; all timestamps are UTC. No wall clock is used.

## Configuration

Every left/right window is a positive candle count. Defaults are:

- Micro: left `2`, right `2`;
- Minor: left `5`, right `5`;
- Major: left `10`, right `10`.

Structure events use a configurable degree, default Minor. Equal-swing tolerance and break tolerance are configurable non-negative absolute price distances, both default `0`. Absolute tolerances are parameters to be calibrated per instrument/tick regime; they are not probability claims.

## Swing detection

For degree window `(L, R)`, candidate candle at index `i` is eligible only when `i >= L` and `i + R < candleCount`.

It is a swing high iff:

`High[i] > High[j]` for every `j` in `[i-L, i-1]` and `[i+1, i+R]`.

It is a swing low iff:

`Low[i] < Low[j]` for every `j` in the same neighboring ranges.

Equality with any neighbor invalidates that side. A valid outside candle may independently satisfy both definitions and emit both a high and low swing. No alternation rule or discretionary filtering is applied.

For a swing:

- occurrence candle is candidate `i`;
- `OccurredAtUtc = candles[i].CloseTimeUtc`, when that candle's high/low is known;
- confirmation candle is `i + R`;
- `ConfirmedAtUtc = candles[i+R].CloseTimeUtc`;
- the swing is unavailable before `ConfirmedAtUtc`;
- price is candidate High for a high swing and candidate Low for a low swing.

Appending future candles cannot alter an already confirmed swing. Candidates lacking all right bars remain unconfirmed and absent.

## Swing classification

Classification compares each newly confirmed swing with the preceding confirmed swing of the same side and degree.

Given non-negative equal tolerance `T`:

- price greater than previous price plus `T` is Higher;
- price less than previous price minus `T` is Lower;
- otherwise it is Equal;
- the first swing of a side/degree is Unclassified.

Labels are:

- high side: Higher High (HH), Lower High (LH), Equal High (EH);
- low side: Higher Low (HL), Lower Low (LL), Equal Low (EL).

The comparison uses only confirmed swings. If multiple degrees confirm at the same close, each degree is classified independently.

## Structure state

Structure state is derived only for the configured structure degree from the latest classified high and low swings available at that timestamp:

- Bull when latest high is HH and latest low is HL;
- Bear when latest high is LH and latest low is LL;
- Indeterminate otherwise, including warmup, equal classifications, and mixed pairs.

State changes only when a selected-degree swing becomes confirmed. A break event does not itself rewrite state.

## Break, BOS, CHoCH, and false-break semantics

At each candle close, use only selected-degree swings already confirmed by that close. Each swing level may produce at most one confirmed close-break event.

For latest unbroken confirmed swing high `H` and break tolerance `B`:

- bullish close break iff `Close > H + B`;
- bullish wick-only false-break candidate iff `High > H + B` and `Close <= H + B`.

For latest unbroken confirmed swing low `L`:

- bearish close break iff `Close < L - B`;
- bearish wick-only false-break candidate iff `Low < L - B` and `Close >= L - B`.

Exact boundary equality is not penetration. A wick-only candidate does not consume the level and may recur on later candles. A close break consumes that swing level for break-event deduplication. No additional follow-through candle is required.

Break classification uses structure state immediately before that candle's break evaluation:

- Bull + bullish break = BOS;
- Bull + bearish break = CHoCH;
- Bear + bearish break = BOS;
- Bear + bullish break = CHoCH;
- Indeterminate + either direction = UnclassifiedBreak.

If both high and low close-break conditions could be satisfied, events are emitted in deterministic High-then-Low target order; valid OHLC and distinct levels normally prevent contradictory closes. A swing confirmed at the current close is registered before break evaluation, though strict pivot geometry prevents its confirmation candle from closing beyond that new level.

Every break/false-break event occurs and becomes available at the triggering candle's `CloseTimeUtc`. Wick penetration is not exposed before candle close in P2 because no forming-candle mode exists.

## Output and versioning

Output retains source candles for provenance and contains immutable, read-only collections of swings, structure-state transitions, and structure events. Every output records definition version and effective configuration.

## Edge and temporal tests

Tests cover strict ties, outside candles, insufficient left/right history, exact confirmation boundary, all three degrees, first/equal/higher/lower labels, tolerance boundaries, state combinations, close versus wick breaks, exact break boundary, BOS/CHoCH/unclassified breaks, one close break per level, recurring wick candidates, deterministic event ordering, mixed/invalid streams, repeated runs, and prefix invariance.

## Persistence

P2 does not persist swings or events. The database document lists derived tables for later phases but does not require P2 persistence. A later persistence phase must store occurrence and confirmation separately and retain detector version/configuration.
