# P14 Risk, Reward, and Position-Sizing Acceptance Criteria

## Eligibility and cardinality

- [ ] Only P13 Buy/Sell decisions are eligible.
- [ ] P13 NoTrade returns an ineligible evaluation with neither plan nor rejection.
- [ ] One eligible decision plus one exact options/input pair emits exactly one plan or one typed rejection.
- [ ] P14 never reverses direction, mutates P13/P12, reranks, or uses rank to change geometry.
- [ ] PlanTimestamp equals the UTC P13 DecisionTimestamp.

## Causality and provenance

- [ ] P3 zone, P4 FirstTouch, P12 Triggered event, P13 decision, and P14 evaluation form one exact coherent chain.
- [ ] DecisionId and SetupId are validated against retained canonical evidence.
- [ ] Instrument, provider, SourceVersion, timeframe, direction, trigger candle, zone, timestamps, versions, and option graphs are coherent.
- [ ] Evidence available exactly at PlanTimestamp is visible; future evidence is rejected.
- [ ] P14 never reruns or looks up an upstream analyzer, candle stream, opposing zone, or future fact.
- [ ] Malformed/contradictory provenance throws and is never disguised as trade rejection.
- [ ] Future candle append, replay, and historical reconstruction cannot alter a plan.

## Entry, stop, and risk geometry

- [ ] Entry model is exactly DecisionClose from the canonical P4 FirstTouch trigger close.
- [ ] Buy and Sell preserve direction and use the exact trigger close.
- [ ] Stop model is exactly ZoneDistalWithAbsoluteBuffer.
- [ ] Buy stop equals distal minus buffer; Sell stop equals distal plus buffer.
- [ ] zero and non-zero buffers are covered for both directions.
- [ ] Stop buffer must be non-negative.
- [ ] Buy requires StopPrice < EntryPrice; Sell requires StopPrice > EntryPrice.
- [ ] equality, wrong-side stop, or non-positive RiskDistance produces `P14_INVALID_RISK_GEOMETRY` without repair.
- [ ] protective stop remains distinct from upstream logical invalidation and is immutable.

## Target and GrossRR

- [ ] Target model is exactly FixedR and produces one primary target.
- [ ] TargetRMultiple must be positive.
- [ ] Buy and Sell target formulas are directionally correct.
- [ ] RewardDistance and GrossRR use the documented decimal formulas.
- [ ] MinimumGrossRR must be positive.
- [ ] equality with MinimumGrossRR passes; lower GrossRR produces `P14_RR_TOO_LOW`.
- [ ] No spread, fees, slippage, funding, borrow, latency, or impact is included.

## Sizing and quantity step

- [ ] RiskCapital and RiskValuePerPriceUnitPerQuantity are explicit and positive.
- [ ] valuation factor 1 is used only when explicitly supplied.
- [ ] PerUnitRisk and RawQuantity use the documented decimal formulas.
- [ ] absent QuantityStep preserves RawQuantity exactly.
- [ ] present QuantityStep must be positive.
- [ ] exact step multiples remain unchanged.
- [ ] non-multiples round downward toward zero to the greatest exact multiple not exceeding RawQuantity.
- [ ] Quantity never rounds upward.
- [ ] zero-rounded Quantity produces `P14_QUANTITY_ZERO`.
- [ ] P14 does not query or infer account equity, balance, margin, leverage, risk percentage, or portfolio exposure.

## Decimal and validation behavior

- [ ] All prices, distances, RR, money, valuation, and quantity values use decimal.
- [ ] No arbitrary intermediate rounding occurs.
- [ ] unrepresentable checked decimal arithmetic throws explicitly without clamp/repair.
- [ ] invalid options and sizing input fail construction explicitly.
- [ ] rejection precedence is invalid geometry, then RR, then zero quantity.
- [ ] nullable rejection calculations mean a gate was not reached, not numeric zero.

## Immutability and identity

- [ ] TradePlan retains every required field from the authoritative P14 V1 contract.
- [ ] Rejection retains exact P13 evidence, options/input, fingerprints, reason, and calculations reached before failure.
- [ ] Evaluation state enforces ineligible/planned/rejected cardinality.
- [ ] Outputs and nested audit evidence are immutable/read-only.
- [ ] configuration, sizing-input, and effective fingerprints use explicit canonical binary encoding and SHA-256.
- [ ] PlanId includes every plan-affecting P14 value plus DecisionId, SetupId, timestamp, source identity, direction, and versions.
- [ ] PlanId excludes rank, CLR identity, database identity, wall clock, randomness, and future state.
- [ ] decimal scale and current culture do not change fingerprints or PlanId.
- [ ] fixed configuration, sizing-input, effective-fingerprint, and PlanId vectors are stable.
- [ ] material configuration, RiskCapital, valuation factor, or QuantityStep changes affect identity.

## Required focused tests

- [ ] Buy and Sell success cases are covered.
- [ ] NoTrade and direction preservation are covered.
- [ ] timestamp before/equality/after and exact trigger provenance are covered.
- [ ] zero/non-zero stop buffers and all invalid geometry boundaries are covered.
- [ ] Buy/Sell FixedR, deterministic GrossRR, threshold equality, and below-threshold rejection are covered.
- [ ] sizing, explicit valuation factor, step absent/exact/downward/zero, and no-upward rounding are covered.
- [ ] provenance mismatches, nulls, invalid enums/IDs, malformed options/input, and decimal overflow are covered.
- [ ] deterministic replay, historical reconstruction, prefix/future invariance, decimal-scale, and culture independence are covered.
- [ ] no account, portfolio, opposing-zone, execution/fill, or persistence behavior is introduced.

## Verification and closure

- [ ] Focused P14 tests pass.
- [ ] Full unit and native isolated-PostgreSQL integration regressions pass.
- [ ] Release build has zero warnings and errors.
- [ ] Formatting, `git diff --check`, migration drift, vulnerability, security, artifact, and phase-scope checks pass.
- [ ] Independent final review finds no causality, provenance, geometry, identity, architecture, security, or P15+ blocker.
- [ ] ROADMAP, STRATEGY_RULES, DOMAIN_MODEL, DECISIONS, and ARCHITECTURE match implementation.
- [ ] One phase-specific P14 commit is created and the working tree is clean.
- [ ] Work stops before P15 and real-data E2E.