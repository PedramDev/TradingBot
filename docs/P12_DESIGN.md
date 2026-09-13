# P12 Setup Detection Design

## Scope

P12 creates and advances deterministic FTB setup candidates from canonical P3 raw Supply/Demand zones and authoritative P4 lifecycle events on one explicitly configured timeframe. P12 supports exactly `DemandFtb` (Buy) and `SupplyFtb` (Sell).

P12 does not resample; infer Sweep/CHoCH/Gap/Breakout families; consume P2/P5/P6/P7/P8/P9/P10/P11 as prerequisites, vetoes, scores, or directional overrides; score, filter, rank, or emit NO_TRADE; construct entries, stops, targets, RR, or trade plans; backtest, execute, persist, or mutate an upstream result.

Definition version: `P12.SETUP_DETECTION.V1`.

## Inputs and configuration

A detector invocation receives:

- one canonical contiguous closed-candle stream;
- one canonical P4 `ZoneFreshnessResult` derived from that exact stream and its canonical P3 raw zones;
- `SetupDetectionOptions` containing one explicit positive `Timeframe` and required positive `MaxWatchingBars`;
- a UTC as-of timestamp `T`.

P3 retains an immutable read-only copy of its complete canonical source candle sequence, including zero-zone and empty inputs. P4 references that exact originating P3 result. P12 compares its supplied candle stream logically and positionally with the retained P3 sequence, including complete instrument fields, provider/source version, timeframe, UTC interval, OHLCV, count, and order. Invalid or incoherent inputs fail explicitly. Empty candles are valid only with an empty canonical P3/P4 result and retained empty source sequence. P12 never reruns P3/P4, repairs, resamples, or synthesizes data.

Only canonical candles closed by T and P3/P4 facts satisfying authoritative `AvailableAtUtc <= T` are visible. Equality is visible. A zone whose confirmation is after T creates no setup. Full-run P4 summaries are validated only when T reaches the retained source end; historical reconstruction validates only event-time facts visible by T, so malformed or incomplete future summaries/events cannot affect an earlier result.

## Families, direction, and creation

Every canonical P3 raw zone creates exactly one setup:

- Demand -> `DemandFtb`, Buy;
- Supply -> `SupplyFtb`, Sell.

The setup is created at the zone's authoritative `ConfirmedAtUtc`. Two immutable lifecycle events are emitted at that same timestamp, in this deterministic order:

1. `Created`, state `Created`;
2. `Watching`, state `Watching`.

Both events retain independent frozen transition evidence; creation is never collapsed into Watching. The current snapshot after creation is Watching.

Merged zones and nested relationships do not create additional setups. P3 `ZoneId` is retained as local provenance but is not the stable setup identity.

## Lifecycle and precedence

P12 owns only:

`Created -> Watching -> Triggered | Rejected | Expired`

`Triggered`, `Rejected`, and `Expired` are terminal in P12. A setup transitions at most once out of Watching and never reopens or retriggers.

For each later canonical candle close, P12 processes authoritative P4 events for the exact raw zone before expiry:

1. P4 `FirstTouch` -> `Triggered`;
2. P4 `Invalidated` before FirstTouch -> `Rejected`;
3. P4 `Retested`, `Activated`, and `GapThrough` do not create or trigger an FTB setup;
4. if still Watching after event processing, evaluate expiry.

The current P4 contract evaluates invalidation before touch, so it cannot emit an authoritative FirstTouch and Invalidated for the same zone/candle. P12 consumes that ordering and does not infer intrabar order. If an incoherent source contains both, P12 rejects the source rather than inventing precedence.

A later Retested event cannot create or retrigger a terminal setup. P13 NO_TRADE and every downstream result leave the historical P12 lifecycle unchanged.

## Closed-bar expiry

`MaxWatchingBars = N` defines exactly candles 1 through N after the zone confirmation candle as the watching window. The confirmation candle is bar zero and is not counted.

The Nth later closed candle is the expiry boundary. P4 events on that candle are processed first, so a valid FirstTouch on candle N produces Triggered. If no FirstTouch or earlier invalidation exists, the setup becomes Expired at that candle close. If fewer than N later candles are available by T, it remains Watching. No wall clock or inferred missing candle is used.

## Canonical identity and fingerprints

`SetupId` and the effective configuration fingerprint are lowercase 64-character SHA-256 hexadecimal values over explicit canonical encodings. The encoding is owned by P12; it is not runtime/object/JSON serialization.

Every encoded value is written in fixed field order. UTF-8 strings are prefixed with a signed 32-bit big-endian nonnegative byte length; null strings use `-1`. Signed integers use fixed-width big-endian two's-complement. UTC timestamps use signed 64-bit UTC ticks. Decimal values use invariant-culture `G29` canonical numeric text framed as a string, removing insignificant trailing scale while preserving exact decimal value. Enum values use signed 32-bit integers. Candle lists retain chronological order.

The configuration fingerprint encodes:

1. a P12 configuration schema marker;
2. P12 definition version;
3. configured timeframe minutes;
4. `MaxWatchingBars`.

Setup identity encodes, in order:

1. a P12 SetupId schema marker;
2. provider value and source version;
3. instrument Venue, Symbol, BaseAsset, QuoteAsset, and InstrumentType;
4. configured timeframe minutes;
5. P3 and P4 definition versions and effective P3/P1 option values;
6. complete natural P3 zone provenance: type, pattern, arrival candle, ordered base candles, departure candle, proximal, distal, departure-quality values, and zone-width/ATR;
7. setup family and direction;
8. P12 definition version and canonical configuration fingerprint.

Each encoded candle includes its UTC interval, OHLCV, timeframe, provider, source version, and complete instrument fields. Database IDs, runtime object identity, process state, current time, and final mutable snapshots are excluded. Identical canonical inputs/options reproduce the same ID; a material P12 definition or option change changes it.

## Deduplication and deterministic ordering

One setup is emitted per canonical raw zone natural identity, family, direction, and effective P12 configuration. Reprocessing a prefix cannot duplicate it. Lifecycle event identity is `(SetupId, EventKind, AvailableAtUtc)`; the approved lifecycle guarantees this tuple is unique.

Events order by `AvailableAtUtc`, then `SetupId` ordinal, then event kind, with enum order preserving Created before Watching at equal timestamps. Snapshots order by SetupId ordinal. Duplicate or contradictory authoritative source facts fail explicitly rather than being discarded.

## Evidence and provenance

Every lifecycle event owns an immutable evidence snapshot frozen at that transition timestamp. It retains at minimum:

- canonical raw P3 zone and natural provenance;
- relevant P4 event only for Triggered/Rejected transitions;
- transition source candle and authoritative availability;
- instrument, provider, source version, and timeframe;
- P1, P3, P4, and P12 definition versions;
- effective P3/P1 options;
- effective P12 options and configuration fingerprint.

Created and Watching evidence uses the P3 departure/confirmation fact. Triggered and Rejected evidence uses the exact authoritative P4 event. Expired evidence uses the exact Nth later canonical candle and has no invented P4 event. Collections are copied into read-only form. Future P3/P4/candle state never replaces earlier transition evidence.

## Temporal guarantees

For identical canonical inputs, options, and T, output is logically equivalent and deterministically ordered. Appending future candles/events cannot alter reconstruction at the same T. Prefix analysis and full-input historical reconstruction at the same boundary produce the same setup IDs, snapshots, and events. P12 has no wall-clock, random, database, EF Core, PostgreSQL, P11, scoring, risk, backtest, or execution dependency.
