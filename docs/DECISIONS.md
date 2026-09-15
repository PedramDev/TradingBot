# Architecture / Strategy Decision Log

Append decisions; do not erase historical decisions. Supersede them explicitly.

---

## ADR-001 — Core Technology
Status: Accepted

Decision:
Use C# and .NET 10 LTS for the complete core system.

Python is excluded from the core project unless explicitly approved for a narrowly isolated future task.

Reason:
Primary engineering stack is .NET and maintaining one core runtime reduces operational and cognitive complexity.

---

## ADR-002 — Primary Database
Status: Accepted

Decision:
Use PostgreSQL as primary persistence.

Use EF Core/Npgsql for domain persistence and normal CRUD. Allow Dapper/raw Npgsql for measured performance-critical paths.

Reason:
Strong relational model, transactional behavior, mature .NET driver/provider, suitable for research metadata and candle storage.

---

## ADR-003 — Architecture
Status: Accepted

Decision:
Start with a Modular Monolith.

Reason:
The modules need shared deterministic domain/research logic. Microservices would add operational complexity before scaling requirements are demonstrated.

---

## ADR-004 — Backtest Data Access
Status: Accepted

Decision:
Avoid per-candle database queries.
Read/stream historical ranges efficiently, execute sequentially in memory, persist results efficiently.

Reason:
Determinism and throughput.

---

## ADR-005 — Research Before Live
Status: Accepted

Decision:
No live auto trading before historical, replay, walk-forward, robustness, paper, and shadow validation plus explicit owner approval.

Reason:
Prevent unvalidated strategy logic from becoming execution risk.

---

## ADR-006 — Strategy Concepts
Status: Accepted

Decision:
Supply/Demand, FTB, Gap, Liquidity, Spike, Shadow, BOS, CHoCH, Approach Quality and related concepts are treated as hypotheses until precisely defined and validated.

Reason:
Visual trading concepts are ambiguous until converted into deterministic rules.

---

## ADR-007 — Local Development and Test Environment
Status: Accepted

Decision:
Local development and automated tests run natively on Windows. PostgreSQL runs as a native Windows service. Docker and Testcontainers are not used for ordinary local development or tests.

Integration tests use isolated temporary PostgreSQL databases and must never target development or production databases.

Docker/Docker Compose are reserved for production deployment and explicit production-like deployment validation.

Reason:
This matches the owner's development workflow and avoids requiring a local Docker runtime while retaining real PostgreSQL semantics in integration tests.

Consequences:
The test harness must safely create/migrate/drop isolated local PostgreSQL test databases, and CI/other environments will need an explicit PostgreSQL service strategy.

---

## ADR-008 — P0 Project Boundary
Status: Accepted

Decision:
Create only `TradingBot.Domain`, `TradingBot.MarketData`, `TradingBot.Infrastructure`, `TradingBot.UnitTests`, and `TradingBot.IntegrationTests` in P0. Add API, Worker, Analysis, Strategy, Backtesting, and backtest-test projects only when an active roadmap phase requires them.

Context:
`docs/ARCHITECTURE.md` describes the intended modular-monolith boundaries, while P0 requires only data and testing infrastructure.

Reason:
This establishes the required dependency direction without creating unused future-phase code or projects.

Consequences:
The solution is intentionally smaller than the eventual suggested layout and must grow only phase by phase.

---

## ADR-009 — Candle Identity, Time, and Resampling Semantics
Status: Accepted

Decision:
Instrument identity and equality use `(Venue, Symbol, InstrumentType)`; base and quote assets are metadata. Candles use half-open UTC intervals whose duration exactly matches a positive whole-minute timeframe. Resampling uses Unix-epoch-aligned UTC buckets and emits only complete target candles assembled from continuous, closed source candles.

Context:
P0 needs deterministic duplicate/missing detection and basic M15/H1/H4 aggregation without look-ahead.

Reason:
Explicit identity and bucket rules eliminate machine-local time behavior, ambiguous equality, silent repair, and incomplete higher-timeframe leakage.

Consequences:
Calendar timeframes and exchange session calendars are not supported in P0. Malformed streams are reported or rejected rather than repaired.

---

## ADR-010 — P0 Raw-Candle Persistence and Test Isolation
Status: Accepted

The Development connection-string name and local application database in this decision are superseded by ADR-011. The IntegrationTests `TestAdmin` policy is unchanged.

Decision:
Keep domain models independent from EF Core. Persist only P0 instruments and raw candles with database constraints and identity indexes. Raw candle rows are append-only: the EF context rejects tracked mutation and PostgreSQL rejects updates/deletes with a trigger. Use standard .NET appsettings configuration: `ConnectionStrings:TradingBot` in Development and a separate `ConnectionStrings:TestAdmin` in IntegrationTests. Environment variables retain normal override precedence. Integration tests accept only a local admin connection to database `postgres`, create a unique `tradingbot_test_<id>` database, migrate it, and force-drop it in teardown. The passwordless local administrator connection must not appear in Production appsettings.

Context:
P0 requires real PostgreSQL semantics and immutable source data without Docker/Testcontainers or risk to development/production data.

Reason:
Application and database enforcement protect provenance, while strict local-host/database-name guards make destructive test lifecycle operations fail closed.

Consequences:
The local PostgreSQL authentication policy must permit the configured connection, or developers/CI must override it through standard .NET configuration. The administrator role requires database create/drop privileges. Provider corrections need a future explicit workflow and cannot mutate candle rows through ordinary P0 APIs.

---

## ADR-011 — Canonical Application Database Connection Name
Status: Accepted

Decision:
Use `ConnectionStrings:TradingBotDb` as the canonical application connection-string key. The standard environment override is `ConnectionStrings__TradingBotDb`. Local development targets PostgreSQL at `localhost:5432`, database `trading_bot`, with username `trading_bot`. Passwords and other credentials remain external to the repository. The separate IntegrationTests `ConnectionStrings:TestAdmin` lifecycle connection is unchanged.

Context:
The project owner established `TradingBotDb` as the canonical connection name and supplied credentials through the process environment. Earlier P0 documentation and binding used `TradingBot`.

Alternatives considered:
Retain `TradingBot` or introduce a fallback alias. Both would leave two application connection names and make configuration failures less explicit.

Reason:
A single canonical name gives standard .NET configuration one unambiguous binding target while preserving environment-variable precedence and keeping secrets outside source control.

Consequences:
Application hosts must provide `ConnectionStrings:TradingBotDb` through appsettings, user-secrets, or environment configuration. The legacy `ConnectionStrings:TradingBot` key is intentionally not accepted. Integration tests continue to create and migrate isolated `tradingbot_test_<id>` databases through `TestAdmin`; they do not run against `trading_bot`.

---

## ADR-012 — P1 Candle Features and ATR Semantics
Status: Accepted

Decision:
Create `TradingBot.Analysis` with a dependency only on `TradingBot.Domain`. Calculate immutable closed-candle anatomy, True Range, Wilder ATR, documented normalization, and prior-window ATR percentile rank in memory. Use first-candle range as True Range, default ATR period 14, arithmetic-mean seed at the period boundary, Wilder recurrence thereafter, and default percentile lookback 100. Represent insufficient history and zero denominators as explicit typed states. Identify formulas as `P1.CANDLE_FEATURES.V1` and expose effective parameters with each series. Do not persist P1 outputs.

Context:
P1 requires deterministic candle-derived features and volatility foundations. The roadmap assigns persistence only when explicitly needed, while the architecture assigns analytical logic to `TradingBot.Analysis`.

Alternatives considered:
SMA or EMA ATR; treating the first True Range as unavailable; nullable or numeric-zero unavailable values; including the current ATR in its own percentile reference distribution; persisting every derived point.

Reason:
The selected rules are explicit, causal, reproducible candle by candle, compatible with standard Wilder semantics, and avoid confusing valid zero values with unavailable calculations. Keeping outputs in memory avoids an unused schema before a research persistence requirement exists.

Consequences:
ATR is start-of-series dependent and requires warmup. A period change, percentile-window change, or formula change creates a distinct parameter/version context. Calculators reject mixed, duplicate, missing, or out-of-order streams instead of repairing them. Later phases may consume only values available at each source candle close and must preserve the feature version/configuration when research persistence is introduced.

---

## ADR-013 — P2 Confirmed Swing and Structure Semantics
Status: Accepted

Decision:
Detect strict local fractal swings with configurable default windows Micro 2/2, Minor 5/5, and Major 10/10. Equal neighbor extremes invalidate pivots; outside candles may emit both sides. Record occurrence at pivot candle close and availability at final right-window candle close. Classify confirmed same-side swings with configurable absolute equality tolerance. Derive Bull only from HH+HL and Bear only from LH+LL. On a configurable structure degree (default Minor), require a strict close beyond a swing plus absolute break tolerance for a consumed break; retain wick-only penetrations as non-consuming false-break candidates. Classify direction-consistent breaks as BOS, opposing breaks as CHoCH, and breaks in indeterminate structure as unclassified. Do not persist P2 outputs.

Context:
The repository deliberately left swing, degree, equality, BOS, CHoCH, wick/close, and confirmation semantics undefined until P2. The project owner explicitly approved this deterministic baseline.

Alternatives considered:
Plateau pivots, asymmetric or mandatory caller-only windows, ATR-relative equality, wick-confirmed breaks, mandatory follow-through, break-driven immediate trend mutation, and persistence in P2.

Reason:
Strict windows and delayed confirmation are reproducible and prevent future pivot leakage. Close confirmation separates wick probes from accepted breaks. Explicit indeterminate state avoids inventing trend when swing evidence conflicts.

Consequences:
Defaults are hypotheses for later backtesting, not universal market truths. Absolute tolerances must be configured with instrument price/tick scale in mind. Confirmed pivots lag occurrence by the configured right window. Later phases may consume swings only from `ConfirmedAtUtc` onward and must retain `P2.SWING_STRUCTURE.V1` plus configuration.

---

## ADR-014 — P3 Supply/Demand Candidate and Lifecycle Semantics
Status: Accepted

Decision:
Detect RBR/DBR/DBD/RBD from one adjacent directional arrival, a maximal 1-3 candle normalized base, and one adjacent directional departure that closes strictly beyond the base envelope. Use configurable defaults Range/ATR <= 1 and Body/Range <= 0.5 for bases and Body/ATR >= 0.5 for legs. Define demand Distal/Proximal as minimum Low/maximum body top and supply Proximal/Distal as minimum body bottom/maximum High. Confirm only at departure close. Preserve separate departure metrics rather than a composite score. Invalidate only on a later strict close beyond Distal. Preserve raw zones while emitting same-type active overlap-component snapshots and proper-containment relationships. Do not persist P3 outputs.

Context:
Supply/Demand pattern, base, bounds, departure, invalidation, merge, and nesting semantics were intentionally undefined before P3. The project owner approved this complete deterministic baseline.

Alternatives considered:
Multi-candle legs, wick-confirmed departure/invalidation, partial windows inside overlong bases, destructive zone replacement, weighted departure scores, ATR-relative zone merging, and P3 persistence.

Reason:
Closed-candle normalized predicates are causal and reproducible. Maximal runs avoid duplicate sliding candidates. Non-destructive merge metadata preserves auditable raw evidence. Separate departure metrics avoid treating correlated features as independent evidence before P13 research.

Consequences:
Defaults are hypotheses requiring later backtesting. P3 intentionally emits no touch/freshness semantics. Zone occurrence precedes confirmation, and consumers may use a zone only at `ConfirmedAtUtc`. Later persistence must retain P1/P3 versions, effective options, provenance, and event timestamps.

---

## ADR-015 — P4 Return Episodes, Freshness, and Persistence
Status: Accepted

Decision:
Treat an inclusive wick/body zone intersection as a touch only while the zone is armed from its favorable departure side. Exclude creation and departure candles, disarm after each touch, and require a later strict favorable-side close to re-arm. Mark only the first episode as FTB. Evaluate strict close invalidation before touch, and classify a prior-favorable-close/current-open-beyond-Distal transition as GapThrough rather than touch. Persist mutable zone snapshots and append-only events with P1/P3/P4 versions and effective detector options. Use natural identities for restart-safe replay and enforce event immutability in EF and PostgreSQL.

Context:
P4 required exact touch, first-return, freshness, penetration, age, and restart semantics. The repository intentionally left wick/body boundaries, continuous-contact counting, gap-through, creation-candle handling, and persistence mechanics undefined until this phase. The project owner authorized the proposed deterministic baseline by directing implementation to continue.

Alternatives considered:
Counting every intersecting candle, touch without favorable-side arming, body-only touch, treating gap-through as touch, same-candle touch plus invalidation, destructive event updates, and persistence identities that omit configuration.

Reason:
Episode counting prevents time spent inside a zone from masquerading as independent retests. Closed-candle availability and invalidation-first ordering are causal. Typed penetration preserves zero-width meaning. Version/configuration-aware idempotency makes replay after restart auditable without querying PostgreSQL in the candle loop.

Consequences:
An invalidated never-touched zone remains fresh by the exact touch-count definition but is not active. The re-arming candle cannot itself touch. P4 is single-timeframe and does not infer weakening, expiry, gap fill, approach quality, or higher-timeframe confluence. Infrastructure references Analysis only for the derived-result persistence adapter; Analysis remains independent of EF Core and PostgreSQL.

---

## ADR-016 — P5 Three-Candle Wick Gap and Fill Lifecycle
Status: Accepted

Decision:
Define a Bullish FVG by strict `Third.Low > First.High` and a Bearish FVG by strict `Third.High < First.Low`, available only at the third candle close. Use the separated wick boundaries, third-candle ATR, and an optional inclusive normalized-size threshold. Track later wick penetration as monotonic fill with Untouched, PartiallyFilled, HalfFilled, and FullyFilled states. A strict close beyond the far boundary produces terminal Invalidated; equality produces terminal FullyFilled. Emit a FillIncreased event before same-close Invalidated. Do not persist P5 outputs.

Context:
Gap/FVG geometry, equality, middle-candle requirements, ATR reference, fill, invalidation, and lifecycle were intentionally undefined before P5. The project owner explicitly approved this deterministic baseline.

Alternatives considered:
Body/close gaps, opening/session gaps, mandatory middle-candle displacement, middle-candle ATR, future confirmation, close-only fill, decreasing current-fill values, equality invalidation, and P5 persistence.

Reason:
Strict wick separation is minimal, auditable, and available without future data at the third close. Monotonic fill records maximum mitigation rather than oscillating current position. Separate P8 displacement avoids silently conflating correlated concepts. Typed ATR availability preserves warmup and zero-volatility meaning.

Consequences:
The middle candle may have any direction or shape. A positive normalized threshold suppresses candidates during ATR warmup or zero ATR. Consecutive triplets may create overlapping independent gaps. FullyFilled and Invalidated gaps stop evolving. P4 GapThrough and opening/session gaps remain distinct concepts. P5 has no database schema change.

---

## ADR-017 — P6 Confirmed Liquidity Sources and Terminal Sweep/Break
Status: Accepted

Decision:
Create liquidity from selected-degree confirmed P2 swing levels, causal P2 EqualHigh/EqualLow pools, and exactly complete UTC previous-day highs/lows. Use a configurable nonnegative absolute penetration tolerance. A high-side sweep requires outer wick penetration and a strict close below the entire range; a low-side sweep is inverse. A strict close beyond the outer bound is Break and takes precedence. Equality and closes inside a pool are neutral. Swept/Broken are terminal and require no future follow-through. Keep outputs in pure Analysis without persistence.

Context:
P6 previously left liquidity sources, equality grouping, calendar boundaries, sweep versus break, availability, continuation, and lifecycle undefined. The owner explicitly approved this deterministic baseline.

Alternatives considered:
Unconfirmed pivots, independent P6 equality inference, exchange-local sessions, partial-day levels, close-inside-range sweeps, wick-only breaks, mandatory future continuation, reopening terminal pools, destructive source suppression, and P6 persistence.

Reason:
Confirmed P2 provenance prevents pivot look-ahead. Complete UTC days avoid implicit exchange calendars. Strict close-back separates rejection-like sweep geometry from accepted close breaks without borrowing future data. Event-time bounds preserve causal pool extension and reproducibility.

Consequences:
UTC day levels are not exchange-session levels. Absolute tolerances are instrument-scale research parameters. Overlapping individual levels and pools remain correlated evidence for later scoring safeguards. P6 does not infer approach, regime, displacement, setup quality, or profitability.

---

## ADR-018 — P7 Orthogonal Structural Trend and ATR-Percentile Volatility
Status: Accepted

Decision:
Represent trend and volatility as independent closed-candle regimes. Derive Bull and Bear exactly from selected-degree P2 HigherHigh/HigherLow and LowerHigh/LowerLow pairs; define Range only from EqualHigh/EqualLow, and mixed sufficient evidence as Transition. Require configurable consecutive closes for stable trend changes while retaining the previous stable state across raw Transition. Classify volatility from P1 prior-only ATR percentile using configurable Low enter/exit and High exit/enter bands. Do not emit confidence or persist P7 output.

Context:
P7 previously left dimensionality, range evidence, transition handling, hysteresis, volatility normalization, and threshold boundaries undefined. The owner explicitly approved this deterministic baseline.

Alternatives considered:
A single combined regime enum, range inferred merely from absent trend, occurrence-time swings, immediate trend switching, moving-average slope, absolute ATR thresholds, same threshold for entry/exit, forward-filled unavailable volatility, and unvalidated confidence scoring.

Reason:
Orthogonal dimensions avoid conflating structure with volatility. Reusing P2 labels and P1 percentile prevents duplicate definitions and instrument-scale magic numbers. Closed-candle confirmation and prior-only percentiles preserve causality; hysteresis makes state changes explicit and reproducible.

Consequences:
Range is intentionally narrow and does not mean every non-trending market. Default confirmation and percentile bands are research hypotheses requiring later sensitivity testing. P7 is single-timeframe, has no database schema change, and does not infer displacement, setup quality, direction, profitability, or execution intent.

---

## ADR-019 — P8 Separate Spike Magnitude from Causal Displacement Effectiveness
Status: Accepted

Decision:
Define Spike from inclusive same-close P1 Range/ATR, Body/ATR, Body/Range, and directional close-location thresholds. Promote a Spike to a Displacement candidate only with qualifying close-to-close Speed/ATR and a strict close breakout of the prior configured range. Treat same-direction P2 BOS/CHoCH and P5 gap creation as metadata rather than gates. Freeze source ATR and body midpoint; confirm on the first qualifying directional close inside a finite horizon, otherwise fail only when the complete horizon closes and annotate strict opposite midpoint crossing as an exhaustion candidate. Do not persist P8 outputs.

Context:
P8 previously left Spike versus Displacement, speed reference, breakout equality, follow-through, exhaustion, and structural/gap coupling undefined. The phase baseline makes these concepts deterministic without asserting that correlated evidence is independently predictive.

Alternatives considered:
Treat every large candle as displacement, use future-window maxima, require BOS/CHoCH or FVG as hard gates, use absolute price movement, accept breakout equality, confirm only at horizon end, backdate failures, infer rejection/exhaustion signals, and persist unvalidated outputs.

Reason:
Separating candle magnitude from directional effectiveness preserves auditable raw evidence. Current ATR normalization is instrument-relative, strict closed-candle breakout and finite causal follow-through avoid look-ahead, and metadata avoids premature correlated-feature double counting.

Consequences:
Defaults are research hypotheses requiring later sensitivity and ablation tests. Pending candidates depend on available horizon length, while prior events remain prefix-invariant. ExhaustionCandidate is only a failed-lifecycle annotation, not a P9 rejection or strategy decision. P8 is single-timeframe and has no database schema change.

---

## ADR-020 — P9 P4-Bounded Zone Reaction Episodes
Status: Accepted

Decision:
Restrict P9 to P4 FirstTouch/Retested episodes on raw P3 Supply/Demand zones. Define Rejection only on the initiating touch candle from strict favorable close-back plus configurable directional wick/range, close-location, and typed penetration thresholds. Otherwise classify Acceptance from a configurable consecutive inclusive inside-zone close streak beginning at touch. Give P4 invalidation precedence, end an unresolved prior episode as Inconclusive at the next P4 touch, and leave end-of-input evidence Pending. Do not persist P9 outputs.

Context:
P9 previously left interaction source, wick direction, close-back boundaries, penetration requirements, time-at-price, and episode termination undefined. The owner selected P3/P4 Supply/Demand zones only rather than a generic or liquidity/gap-area analyzer.

Alternatives considered:
Generic bounded areas, P6 liquidity reactions, wick size without context, body-ratio duplication, next-bar reversal as rejection, future-window extrema, non-consecutive acceptance closes, treating GapThrough as touch, and merging consecutive P4 interactions.

Reason:
P4 already defines causal armed return episodes and invalidation precedence. Reusing that provenance avoids duplicate touch semantics. Same-close rejection and consecutive closed-candle acceptance provide explicit, auditable availability without future leakage, while Pending/Inconclusive preserve ambiguous evidence rather than forcing a signal.

Consequences:
P9 does not generalize rejection to every price level and does not claim profitability. Defaults require later sensitivity/ablation research. A next touch belongs only to the new interaction and cannot advance the prior acceptance streak. P9 is single-timeframe, analytical-only, and has no schema change.

---

## ADR-021 — P10 Fixed Pre-Touch Window with Separate Raw Metrics
Status: Accepted

Decision:
For every P4 zone touch, analyze exactly a configurable number of immediately preceding closed candles, excluding the touch candle and requiring every window candle to be strictly after P3 confirmation. Use final pre-touch P1 ATR as reference. Emit signed net movement/ATR, average speed/ATR-per-bar, directional-body fraction, average Range/ATR, last/first range ratio, strict adjacent contraction fraction, and signed distance-to-proximal/ATR. Preserve typed unavailable values and emit no composite score or quality class.

Context:
P10 previously left approach start, direction, speed, compression, candle-size change, momentum, and return quality undefined. The owner selected a fixed pre-touch window rather than re-arm/departure-derived or generic multi-area approaches.

Alternatives considered:
Dynamic windows from departure or re-arm, including the touch candle, generic gap/liquidity approaches, absolute unnormalized movement, clamping adverse movement to zero, equality as contraction, mandatory thresholds, and an aggregate heuristic quality score.

Reason:
A fixed window is deterministic across first touches and retests, while strict post-confirmation eligibility avoids measuring the departure as return quality. Separate normalized and shape/path metrics preserve research observability without asserting independent evidence or inventing an unvalidated score.

Consequences:
Immediate returns may be InsufficientHistory. Net movement and average speed are algebraically correlated and must not be treated as independent score evidence. Defaults and any future thresholds require sensitivity and ablation testing. P10 is single-timeframe, analytical-only, and has no schema change.

---

## ADR-022 — P11 Independent Point-in-Time Context Slices without Precedence
Status: Accepted

Decision:
Construct one immutable slice for each explicitly configured, strictly duration-ordered timeframe from canonical closed candles and already-computed P2, P6, and P7 outputs. Select only objects with authoritative availability at or before the requested UTC as-of timestamp. P7 is the sole aggregate directional source. Preserve Missing separately from Neutral and classify only AlignedBullish, AlignedBearish, Mixed, Neutral, or InsufficientData. Reconstruct P6 state from event-time lifecycle events rather than final snapshots. Expose canonical references, versions, effective options, and availability provenance; do not persist P11 output.

Context:
P11 required exact anti-lookahead semantics, explicit missing/conflict behavior, and a decision on whether timeframe magnitude, majority, or higher-timeframe state overrides other contexts. The owner approved independent factual slices with no implicit precedence or resolution.

Alternatives considered:
Hardcoded M15/H1/H4 timeframes, P11-owned resampling, higher-timeframe dominance, majority voting, neutral-as-missing, forward-filling unknown state, inferring direction from P2/P6 when P7 is absent, consuming final P6 snapshots, and producing a strategy signal.

Reason:
Explicit configured sources preserve reuse and prevent hidden timeframe assumptions. Authoritative availability filtering and event-time P6 reconstruction prevent historical leakage. A first-class Mixed result preserves contradictory evidence for downstream strategy rules without silently deciding how it should trade.

Consequences:
Upstream components own candle aggregation and detector execution. Every configured timeframe must provide a valid P7 directional state or aggregate context is InsufficientData. Neutral slices do not conflict, and no count or magnitude creates precedence. P11 is analytical-only and introduces no schema change.

---

## ADR-023 — P12 Zone-Anchored FTB Setup Lifecycle and Canonical Identity
Status: Accepted

Decision:
Create exactly one DemandFtb/Buy or SupplyFtb/Sell setup for each canonical raw P3 zone at confirmation. Preserve separate Created and Watching events at that timestamp. Trigger only from the exact zone's P4 FirstTouch, reject on its authoritative P3/P4 invalidation before touch, and expire after exactly a configurable number of later closed same-timeframe candles after processing same-close P4 events. Make all terminal P12 states immutable. Derive SetupId from P1/P3/P4/P12-versioned provenance and configuration fingerprints with explicit canonical encoding and SHA-256. Keep P12 analytical-only in TradingBot.Strategy.

Context:
The roadmap named setup IDs, lifecycle, families, deduplication, and expiry but left their predicates and ownership undefined. The owner approved a minimal zone-anchored FTB baseline and explicitly excluded confluence, scoring, risk, backtesting, execution, and persistence.

Alternatives considered:
Composite Sweep/CHoCH/Gap/Breakout families, creation only at touch, Retested retriggering, hardcoded M15 roles, wall-clock expiry, expiry before final-bar events, random/database IDs, arbitrary runtime serialization, P11 direction overrides, P13 rejection mutation, and immediate setup persistence.

Reason:
P3 confirmation and P4 FirstTouch/invalidation are already causal authoritative boundaries. Closed-bar expiry is replayable without wall time. Natural version/config-aware identities make repeated prefix processing idempotent, while frozen transition evidence prevents later snapshots from rewriting history.

Consequences:
Every P3 raw zone becomes a candidate regardless of confluence or quality; downstream P13 may filter or rank it without mutating P12 history. FirstTouch on the Nth watching candle wins over expiry. Retests and composite evidence require later explicit family contracts. P12 introduces a Strategy project but no schema or migration.

---

## ADR-024 — P3 Complete Source Sequence Provenance for Exact Downstream Validation
Status: Accepted

Decision:
Retain an immutable read-only snapshot of the complete canonical source candle sequence in every SupplyDemandResult, including empty and zero-zone results. ZoneFreshnessResult continues to reference the exact originating P3 result. P12 compares its entire supplied stream logically and positionally against this retained provenance and does not rerun P3 or P4.

Context:
P12 must prove that supplied P3/P4 facts originate from its exact candle stream. Existing zone/event provenance could establish membership when zones existed, but an unrelated empty result was indistinguishable from the correct empty or zero-zone result.

Alternatives considered:
A new stream hash contract, rerunning P3/P4 inside Strategy, weakening validation for empty results, or trusting caller pairing without auditable evidence.

Reason:
Direct source retention is the smallest transparent additive provenance contract. Logical sequence comparison covers identity, order, timestamps, and all canonical candle values without introducing another fingerprint scheme or duplicating analysis in Strategy.

Consequences:
P3 results retain an additional read-only candle-reference array. Detection, zone identity, availability, P4 behavior, persistence, and all prior analytical outcomes remain unchanged. No schema or migration is introduced.

---

## ADR-025 — P13 Point-in-Time Decisions with Additive P9/P10/P11 Provenance
Status: Accepted

Decision:
Evaluate only P12 Triggered setups at their exact P4 FirstTouch availability timestamp. Require exact-P4-consuming P9/P10 paths, a future-free P9 touch-time observation, and an explicit P11 Instrument/Provider/SourceVersion manifest retained even on missing slices. Use P11 only as the approved directional hard gate. Score exactly one explicitly configured metric from each of Zone, Reaction, and Approach with complete explicit mappings and weights summing exactly to 100. Emit immutable Buy/Sell/NoTrade decisions, canonical source/config/version-aware identities, fixed reason codes, and deterministic source-isolated ranks. Keep all changes analytical and in memory.

Context:
P13 needed deterministic timing, evidence association, missingness, scoring, ranking, and identity rules. Pre-implementation review found that final P9 snapshots can contain later lifecycle state, P9/P10 legacy paths independently reconstruct P4, and P11 missing slices lacked source identity. The owner approved narrowly scoped additive provenance paths and prohibited implicit metric-direction hypotheses.

Alternatives considered:
Waiting for terminal P9 state, reading final P9 snapshots at historical touch time, trusting logically similar independently reconstructed P4 results, treating missing P11 provenance as context missing, weighting P11 as a score, hardcoding favorable metric direction, allowing multiple correlated contributors per family, implicit clamp/interpolation/imputation, ranking mixed sources, runtime JSON identity, and adding persistence.

Reason:
Touch-time evidence and strict manifested provenance prevent look-ahead and accidental cross-dataset joins. One metric per family is the V1 correlation safeguard. Explicit complete mappings separate research hypotheses from formulas. Canonical encoding and deterministic rank keys make replay auditable without CLR or serializer dependence.

Consequences:
P9/P10/P11 retain backward-compatible paths, while P13 accepts only provenance-safe results. Missing manifested context is a valid context-missing NoTrade; absent or mismatched manifests throw. P13 does not reverse P12 direction, mutate lifecycle, produce risk/trade plans, or persist. Mapping and weight choices remain versioned research configuration requiring later empirical validation.

---

## ADR-026 — P14 Decision-Close, Zone-Distal, Fixed-R Trade Plans
Status: Accepted

Decision:
Construct P14 trade plans only from exact eligible P13 Buy/Sell decisions. Use the
retained P4 FirstTouch close as entry, the retained P3 distal boundary plus an
outward configurable absolute buffer as stop, and one configurable FixedR target.
Gate on positive directional geometry and minimum GrossRR, then size from explicit
risk capital and price-unit valuation with optional exact downward quantity-step
rounding. Use decimal checked arithmetic, typed ordered rejections, and explicit
canonical SHA-256 identities. Keep P14 analytical and in memory.

Context:
P14 required executable risk geometry and a position-sizing foundation without
silently choosing among the broad research candidates listed earlier or importing
P15 execution assumptions. It also needed replay-safe provenance and identity
consistent with P12/P13.

Alternatives considered:
Zone limit or confirmation/retest entries, structure/ATR/sweep stops, opposing-zone
targets, multiple exits, risk-percent account queries, upward or nearest-step
rounding, tick normalization, cost-adjusted RR, runtime serialization identities,
and combining fill simulation or persistence with P14.

Reason:
The selected single-model baseline is causal at the P13 decision timestamp, easy to
audit mathematically, and independent of account and execution adapters. Explicit
valuation avoids assuming that one price unit equals one unit of account currency.
Downward step rounding cannot exceed the configured risk capital under the V1
linear valuation model.

Consequences:
GrossRR equals the configured R multiple before costs, and P14 does not claim that
entry, stop, or target was fillable or reached. Negative target prices are not
exchange-normalized in this analytical phase. Costs, opposing zones, path-to-target,
account/portfolio limits, tick/lot exchange constraints beyond an explicit quantity
step, persistence, and OHLC ambiguity belong to later phases.

---

## ADR-027 — Accepted Research Dataset Canonicalization and Immutability
Status: Accepted

Decision:
Build accepted Binance archive datasets only after published object checksums, exact UTC coverage,
closed-candle intervals, OHLC geometry, uniqueness, spacing, count, and sequence have all passed.
Bound compressed bytes, decompressed bytes, CSV line length, and parsed row count before acceptance.
Derive stable source and dataset identifiers from canonical source/content hashes, persist exact archive
paths and checksums in a deterministic JSON manifest, and hash canonical UTF-8 candle rows without
floating-point conversion. Persist source and candles transactionally before inserting the dataset
definition that marks the version accepted. After acceptance, PostgreSQL rejects candle insertion,
update, or deletion and rejects mutation of the dataset definition or its source provenance.
Equivalent retries compare immutable identity and content but not the new attempt's retrieval/creation
timestamps; they retain the timestamps from the first successful acceptance.

Context:
R5 required the first approved real dataset to have stable provenance, reproducible content identity,
complete validation, retry safety, and database-enforced immutability. Binance Spot archive timestamps
from 2025 onward are microseconds, while provider close times identify the inclusive final microsecond
and the Research candle model uses an exclusive interval end.

Alternatives considered:
Hashing ZIP bytes as dataset content, preserving provider close timestamps as canonical close times,
using floating-point parsing, repairing missing candles, accepting retries only when operational
timestamps match, and relying only on application code for post-acceptance immutability.

Reason:
Canonical rows separate logical market data identity from archive compression, explicit timestamp
conversion preserves interval semantics, and decimal parsing prevents avoidable numeric drift.
Database triggers and deterministic retry matching prevent silent mutation or duplication after the
dataset becomes evidence for reproducible research.

Consequences:
Any missing, duplicate, malformed, out-of-range, or checksum-invalid provider data blocks acceptance;
the importer never fills gaps. Correcting an accepted dataset requires an explicit new version rather
than mutation. Initial persistence is ordered so accepted-version insert protection does not block the
same transaction that creates the dataset, and rollback still preserves atomicity on failure.

---

## ADR-028 — R5 Detector-Presence Holdout and Existing-Dataset Attachment
Status: Accepted

Decision:
Execute the first R5 real-data question as a detector-only presence and causality validation of
`JT-PIVOT-001/v1`, not as a trading or profitability experiment. Load the full approved XAUTUSDT M15
dataset for warm-up, classify confirmed pivots by `ConfirmationTimeUtc`, use June-July 2026 as training
and August 2026 as untouched validation, require at least one validation confirmation, and classify any
dataset, configuration, replay, causality, or execution-integrity failure as inconclusive. Freeze default
pivot parameters, feature version `JT-PIVOT-001-FEATURES-V1`, no search, no comparator, no seed, and no
trade-intent strategy. Persist a separate owner-approval ResearchSource and attach the new claim,
strategy version, and experiment to the existing immutable dataset through a narrowly scoped,
transactional, fail-closed, idempotent repository path. Permit the claim's single Proposed-to-terminal
status transition and preserve the first validation creation timestamp on equivalent retries. Retry
reconciliation must compare the complete persisted semantic result while preserving first-execution
timestamps, and report replacement must remain rollback-capable until database finalization succeeds.

Context:
R5 required one approved real-dataset JT-PIVOT question, but `JT-PIVOT-001/v1` is a feature detector
that cannot emit trade intents. The accepted dataset and its source provenance already existed before
the experiment catalog graph, while the original all-new foundation save contract intentionally
rejected partial graphs.

Alternatives considered:
Inventing a trade strategy, treating zero-trade PnL as profitability evidence, optimizing detector
parameters, using the full interval as one in-sample period, modifying the accepted dataset provenance,
or broadly relaxing the original all-new foundation save invariant.

Reason:
The presence question is falsifiable without inventing entry, exit, sizing, or risk semantics. A
chronological holdout and confirmation-time membership preserve causality. A dedicated attachment path
keeps accepted market-data provenance immutable while making experiment approval provenance explicit
and retry-safe.

Consequences:
The supported result establishes only that fixed detector evidence exists causally in the holdout. Zero
trades, PnL, costs, and exposure are expected structural outputs and cannot support trading claims. R6,
P15, optimization, paper, shadow, and live work remain outside this decision.

---

## Template

### ADR-XXX — Title
Status: Proposed / Accepted / Superseded

Decision:

Context:

Alternatives considered:

Reason:

Consequences:
