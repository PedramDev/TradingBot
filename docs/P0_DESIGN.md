# P0 Data and Testing Infrastructure Design

## Scope

P0 implements only:

- a minimal .NET 10 modular solution for Domain, MarketData, Infrastructure, unit tests, and PostgreSQL integration tests;
- strongly typed instrument, timeframe, and candle foundations;
- a market-data provider port with no exchange SDK dependency;
- deterministic candle validation and duplicate, out-of-order, and missing-interval detection;
- deterministic, closed-candle-only timeframe resampling;
- EF Core/Npgsql persistence for P0 instruments and immutable raw candles;
- a guarded isolated-database integration-test harness for native PostgreSQL;
- reproducible restore, build, and test commands.

P0 explicitly excludes analytical features, strategy rules, signals, scoring, risk, backtesting, execution, API/Worker hosts, Python, Docker, and Testcontainers.

## Deterministic definitions

### Instrument identity

An instrument is identified by `(Venue, Symbol, InstrumentType)`. Base asset and quote asset are descriptive metadata and do not participate in equality or hashing. Venue, symbol, base asset, quote asset, and instrument type are non-empty, trimmed, uppercase ASCII identifiers containing only `A-Z`, `0-9`, `_`, `-`, or `.`. Invalid identifiers are rejected rather than repaired. The instrument identity is independent of an exchange SDK.

### Timeframe

A timeframe is a positive whole number of minutes. P0 provides canonical values M15, H1, and H4. Equality is duration-based. A target timeframe can aggregate a source timeframe only when the target duration is greater than the source duration and is an integer multiple of it.

### Candle

A candle covers the half-open interval `[OpenTimeUtc, CloseTimeUtc)`. Both timestamps must have UTC offset zero and `CloseTimeUtc - OpenTimeUtc` must equal the timeframe duration.

Prices and volume use `decimal`. Prices and volume must be non-negative. OHLC invariants are:

- `High >= Low`
- `High >= Open`
- `High >= Close`
- `Low <= Open`
- `Low <= Close`

Zero-range candles are valid when all four prices are equal. Invalid values are rejected; they are never silently corrected.

A candle's provider and optional source version preserve provenance. Provider identifiers follow the same identifier rules as instrument components. Source version may be absent, but when present it must be non-empty after trimming.

### Ordering and quality issues

Within one requested instrument, timeframe, and provider stream:

- a duplicate is any repeated candle identity `(Instrument, Timeframe, OpenTimeUtc, Provider)`;
- an out-of-order issue occurs when a candle's open time is earlier than the immediately preceding input candle's open time;
- a missing interval is each expected source open time absent between two unique chronological candles separated by more than one timeframe.

Quality detection reports issues and does not mutate or silently reorder the input.

### Resampling

Target buckets are aligned to integer multiples of the target duration from the Unix epoch in UTC. Resampling requires:

- one instrument, source timeframe, and provider;
- strictly ascending, duplicate-free source candles;
- a target timeframe that is an integer multiple of the source timeframe;
- exact source-candle alignment and continuity inside a bucket;
- every source candle required to fill the target bucket.

Only complete target buckets are emitted. A partial current/future bucket is omitted. Aggregation is:

- Open = first source Open
- High = maximum source High
- Low = minimum source Low
- Close = last source Close
- Volume = sum of source Volume
- OpenTimeUtc = bucket start
- CloseTimeUtc = bucket start + target duration

A target candle becomes available only at its CloseTimeUtc; resampling never exposes a future higher-timeframe close to earlier source timestamps.

## Configuration

P0 has no strategy parameters. PostgreSQL uses standard .NET configuration:

- `appsettings.Development.json` contains the non-secret `ConnectionStrings:TradingBotDb` fallback for the native local `trading_bot` development database;
- `tests/TradingBot.IntegrationTests/appsettings.json` contains `ConnectionStrings:TestAdmin` for the native local `postgres` administrator database;
- `AddEnvironmentVariables` is loaded after JSON for integration tests, so `ConnectionStrings__TestAdmin` overrides the file through normal .NET precedence;
- future application hosts use the standard environment-specific appsettings chain, so `ConnectionStrings__TradingBotDb` can override development JSON.

`TestAdmin` is never used as an application database connection. It may only create/drop guarded `tradingbot_test_<id>` databases; migrations and tests run against the generated database connection. Development, integration-test, and future Production configuration remain separate. No passwordless PostgreSQL administrator connection is placed in Production configuration, and no credentials are committed.

## Edge cases

- empty, malformed, or non-normalized identifiers;
- non-positive timeframe values and incompatible aggregation ratios;
- non-UTC timestamps and invalid candle duration;
- malformed OHLC, negative prices, negative volume, and valid zero-range candles;
- duplicate candles, reverse input order, and one or multiple missing intervals;
- mixed instrument/timeframe/provider input;
- source candles not aligned to their own or target bucket boundaries;
- incomplete first, middle, or final aggregation bucket;
- mismatched source versions during aggregation;
- database names outside the `tradingbot_test_` convention;
- attempts to use development/production database names;
- uniqueness conflicts when the same raw candle is persisted twice.

Raw candle rows are append-only. The EF Core context rejects tracked updates/deletes, persistence entities cannot be publicly constructed or mutated, and the P0 migration installs a PostgreSQL trigger rejecting every candle `UPDATE` or `DELETE`. A future provider-correction workflow must explicitly supersede this policy rather than silently bypass it.

## Temporal and leakage risks

The main P0 leakage risk is exposing an incomplete higher-timeframe candle. The complete-bucket rule prevents emission until all constituent closed source candles exist. UTC epoch alignment avoids machine-local timezone and daylight-saving behavior. Core market-data code must not use `DateTime.Now` or local server time.

## Acceptance tests

Unit tests cover:

- identifier and timeframe normal, boundary, and invalid cases;
- candle normal, zero-range, malformed OHLC, timestamp, duration, and negative-value cases;
- deterministic equality and reruns;
- duplicate, out-of-order, and missing detection without input mutation;
- complete aggregation OHLCV semantics;
- incompatible, mixed, misaligned, duplicate, and incomplete resampling cases;
- proof that an H1 candle is absent before the fourth M15 close and appears at that close only;
- database-name guard acceptance and rejection.

Native PostgreSQL integration tests cover:

- isolated database creation with a generated safe name;
- migration application;
- expected tables, candle uniqueness constraint, and query index;
- successful persistence/readback with UTC timestamps;
- deterministic database drop in teardown/finally.

P0 is complete only after restore, build, unit tests, integration tests, deterministic rerun, prohibited-dependency scans, and working-tree review all succeed.

## Assumptions and limitations

- P0 supports fixed-duration minute timeframes only; calendar intervals are intentionally excluded.
- Missing detection is intra-stream and does not infer exchange maintenance windows or session calendars.
- Resampling rejects malformed streams rather than guessing how to repair them.
- Raw-candle provider corrections and optimized bulk import paths are deferred until requirements and profiling justify them.
- No trading-strategy hypothesis is encoded in P0.
