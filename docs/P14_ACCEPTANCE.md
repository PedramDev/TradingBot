# P14 Risk, Reward, and Position-Sizing Acceptance Criteria

## Eligibility and cardinality

- [x] Only P13 Buy/Sell decisions are eligible.
- [x] P13 NoTrade returns an ineligible evaluation with neither plan nor rejection.
- [x] One eligible decision plus one exact options/input pair emits exactly one plan or one typed rejection.
- [x] P14 never reverses direction, mutates P13/P12, reranks, or uses rank to change geometry.
- [x] PlanTimestamp equals the UTC P13 DecisionTimestamp.

## Causality and provenance

- [x] P3 zone, P4 FirstTouch, P12 Triggered event, P13 decision, and P14 evaluation form one exact coherent chain.
- [x] DecisionId and SetupId are validated against retained canonical evidence.
- [x] Instrument, provider, SourceVersion, timeframe, direction, trigger candle, zone, timestamps, versions, and option graphs are coherent.
- [x] Evidence available exactly at PlanTimestamp is visible; future evidence is rejected.
- [x] P14 never reruns or looks up an upstream analyzer, candle stream, opposing zone, or future fact.
- [x] Malformed/contradictory provenance throws and is never disguised as trade rejection.
- [x] Future candle append, replay, and historical reconstruction cannot alter a plan.

## Entry, stop, and risk geometry

- [x] Entry model is exactly DecisionClose from the canonical P4 FirstTouch trigger close.
- [x] Buy and Sell preserve direction and use the exact trigger close.
- [x] Stop model is exactly ZoneDistalWithAbsoluteBuffer.
- [x] Buy stop equals distal minus buffer; Sell stop equals distal plus buffer.
- [x] zero and non-zero buffers are covered for both directions.
- [x] Stop buffer must be non-negative.
- [x] Buy requires StopPrice < EntryPrice; Sell requires StopPrice > EntryPrice.
- [x] equality, wrong-side stop, or non-positive RiskDistance produces `P14_INVALID_RISK_GEOMETRY` without repair.
- [x] protective stop remains distinct from upstream logical invalidation and is immutable.

## Target and GrossRR

- [x] Target model is exactly FixedR and produces one primary target.
- [x] TargetRMultiple must be positive.
- [x] Buy and Sell target formulas are directionally correct.
- [x] RewardDistance and GrossRR use the documented decimal formulas.
- [x] MinimumGrossRR must be positive.
- [x] equality with MinimumGrossRR passes; lower GrossRR produces `P14_RR_TOO_LOW`.
- [x] No spread, fees, slippage, funding, borrow, latency, or impact is included.

## Sizing and quantity step

- [x] RiskCapital and RiskValuePerPriceUnitPerQuantity are explicit and positive.
- [x] valuation factor 1 is used only when explicitly supplied.
- [x] PerUnitRisk and RawQuantity use the documented decimal formulas.
- [x] absent QuantityStep preserves RawQuantity exactly.
- [x] present QuantityStep must be positive.
- [x] exact step multiples remain unchanged.
- [x] non-multiples round downward toward zero to the greatest exact multiple not exceeding RawQuantity.
- [x] Quantity never rounds upward.
- [x] zero-rounded Quantity produces `P14_QUANTITY_ZERO`.
- [x] P14 does not query or infer account equity, balance, margin, leverage, risk percentage, or portfolio exposure.

## Decimal and validation behavior

- [x] All prices, distances, RR, money, valuation, and quantity values use decimal.
- [x] No arbitrary intermediate rounding occurs.
- [x] unrepresentable checked decimal arithmetic throws explicitly without clamp/repair.
- [x] invalid options and sizing input fail construction explicitly.
- [x] rejection precedence is invalid geometry, then RR, then zero quantity.
- [x] nullable rejection calculations mean a gate was not reached, not numeric zero.

## Immutability and identity

- [x] TradePlan retains every required field from the authoritative P14 V1 contract.
- [x] Rejection retains exact P13 evidence, options/input, fingerprints, reason, and calculations reached before failure.
- [x] Evaluation state enforces ineligible/planned/rejected cardinality.
- [x] Outputs and nested audit evidence are immutable/read-only.
- [x] configuration, sizing-input, and effective fingerprints use explicit canonical binary encoding and SHA-256.
- [x] PlanId includes every plan-affecting P14 value plus DecisionId, SetupId, timestamp, source identity, direction, and versions.
- [x] PlanId excludes rank, CLR identity, database identity, wall clock, randomness, and future state.
- [x] decimal scale and current culture do not change fingerprints or PlanId.
- [x] fixed configuration, sizing-input, effective-fingerprint, and PlanId vectors are stable.
- [x] material configuration, RiskCapital, valuation factor, or QuantityStep changes affect identity.

## Required focused tests

- [x] Buy and Sell success cases are covered.
- [x] NoTrade and direction preservation are covered.
- [x] timestamp before/equality/after and exact trigger provenance are covered.
- [x] zero/non-zero stop buffers and all invalid geometry boundaries are covered.
- [x] Buy/Sell FixedR, deterministic GrossRR, threshold equality, and below-threshold rejection are covered.
- [x] sizing, explicit valuation factor, step absent/exact/downward/zero, and no-upward rounding are covered.
- [x] provenance mismatches, nulls, invalid enums/IDs, malformed options/input, and decimal overflow are covered.
- [x] deterministic replay, historical reconstruction, prefix/future invariance, decimal-scale, and culture independence are covered.
- [x] no account, portfolio, opposing-zone, execution/fill, or persistence behavior is introduced.

## Verification and closure

- [x] Focused P14 tests pass.
- [x] Full unit and native isolated-PostgreSQL integration regressions pass.
- [x] Release build has zero warnings and errors.
- [x] Formatting, `git diff --check`, migration drift, vulnerability, security, artifact, and phase-scope checks pass.
- [x] Independent final review finds no causality, provenance, geometry, identity, architecture, security, or P15+ blocker.
- [x] ROADMAP, STRATEGY_RULES, DOMAIN_MODEL, DECISIONS, and ARCHITECTURE match implementation.
- [x] One phase-specific P14 commit is created and the working tree is clean.
- [x] Work stops before P15 and real-data E2E.

The final item records the P14 checkpoint boundary. The separately owner-approved first Core real-data E2E is post-checkpoint validation of P1-P14; it does not reopen P14 or start P15.