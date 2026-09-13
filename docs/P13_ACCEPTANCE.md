# P13 Hard Filters, Scoring, Ranking, and NO_TRADE Acceptance Criteria

## Contract

- [x] Only P12 setups Triggered exactly at the UTC DecisionTimestamp are evaluated.
- [x] Every evaluated setup emits exactly one immutable Buy, Sell, or NoTrade decision.
- [x] No candidate produces no decision; no global NoTrade is synthesized.
- [x] Decisions use only evidence available at or before DecisionTimestamp and are never revised.
- [x] P13 NoTrade never mutates P12 lifecycle or reverses P12 direction.
- [x] Inputs are limited to exact P12/P3/P4, P9 FirstTouch, P10 FirstTouch, and point-in-time P11 evidence.
- [x] Direct P2/P5/P6/P7/P8 associations are absent.
- [x] P11 context applies the approved direction gate and is not scored.
- [x] Exactly one explicitly selected metric contributes to each of Zone, Reaction, and Approach.
- [x] Scores are decimal analytical indices in `[0,100]`, not probabilities.
- [x] No production selector, mapping, weight, threshold, or favorable-direction default exists.
- [x] Required unavailable evidence produces the approved per-setup NoTrade reason without imputation.
- [x] Explicit weights sum exactly to 100 and threshold equality accepts.
- [x] Ranking applies only to accepted decisions within the approved batch key and cannot alter decisions.
- [x] Decision/configuration identities are canonical, deterministic, provenance/version-aware, and replay safe.
- [x] P13 is analytical-only and contains no P14/P15+, persistence, schema, or execution behavior.

## Mapping validation

- [x] Mappings cover the complete decimal domain with no gaps or overlaps.
- [x] Shared-boundary ownership is explicit and exactly one adjacent range includes it.
- [x] Constant and explicit linear-interpolation modes behave deterministically.
- [x] Unbounded interpolation, invalid bounds, invalid scores, contradictory ownership, and incomplete mappings fail explicitly.
- [x] No implicit clamp, interpolation, imputation, or metric direction exists.
- [x] Numerically equivalent decimal scales produce the same configuration fingerprint.

## Provenance and availability

- [x] P9 and P10 must reference the exact supplied P4 result.
- [x] P12 trigger, P4 FirstTouch, P9 interaction, and P10 observation match exact zone/touch/candle/time provenance.
- [x] Contradictory embedded P12 trigger zone, timeframe, P12 options, or P3 options throws explicitly.
- [x] P9 touch-time scalar/status, 0-or-1 streak, immediate classification, and observation options are validated against the authoritative touch and enclosing P9 result before scoring.
- [x] P11 matches DecisionTimestamp, entry timeframe, instrument, provider, and source version.
- [x] Duplicate, missing, future, contradictory, or mismatched source facts fail explicitly where malformed.
- [x] Full future P9 state is not exposed through historical P13 evidence.
- [x] Upstream versions/options and selected raw statuses are retained immutably.

## Required behavior tests

- [x] Buy and Sell acceptance preserve P12 direction.
- [x] All five P11 relationship policies are covered for both directions.
- [x] Watching, Rejected, Expired, earlier Triggered, and future Triggered setups are not evaluated.
- [x] Empty candidate batch returns no decisions.
- [x] Every Zone, Reaction, and Approach selector is covered.
- [x] Constant mappings and interpolation interior/end boundaries are covered.
- [x] Missing Reaction and missing Approach reasons are covered; the current closed P3 Zone catalog remains intrinsically available.
- [x] Below/equal/above threshold behavior is covered.
- [x] Zero weights, invalid weight sums, and invalid thresholds are covered.
- [x] Reason and gate ordering is deterministic.
- [x] Ranking score order, component tie-breaks, SetupId tie-break, independent batch keys, and NoTrade exclusion are covered.
- [x] DecisionId/config identity determinism and material version/config sensitivity are covered.
- [x] Replay, historical reconstruction, every relevant availability equality, prefix invariance, and future append invariance are covered.
- [x] Decision/options/mappings/evidence/gates/reasons/result collections are read-only snapshots.
- [x] Invalid/null/incoherent inputs fail explicitly.

## Verification and closure

- [x] Focused P13 tests pass.
- [x] Full unit and native isolated-PostgreSQL integration regressions pass.
- [x] Release build has zero warnings and errors.
- [x] Formatting, `git diff --check`, EF migration drift, vulnerability, security, artifact, and phase-scope checks pass.
- [x] Independent review finds no causality, identity, mapping, scoring, ranking, architecture, security, or P14+ blocker.
- [x] ROADMAP, STRATEGY_RULES, DOMAIN_MODEL, DECISIONS, and architecture documentation reflect actual behavior.
- [x] One phase-specific P13 commit is created and the working tree is clean.
