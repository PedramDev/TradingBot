# P1 Candle Features and ATR Acceptance Criteria

P1 is limited to deterministic closed-candle features and ATR infrastructure.

## Design

- [x] P1 scope and exclusions are documented.
- [x] Candle anatomy, True Range, Wilder ATR, warmup, ratios, and percentile formulas are exact.
- [x] ATR period and percentile lookback are configurable and versioned.
- [x] Insufficient history and zero denominators have explicit typed behavior.
- [x] No unresolved P1 ambiguity is silently encoded.

## Architecture

- [x] `TradingBot.Analysis` exists and depends only on `TradingBot.Domain`.
- [x] Domain remains independent of analytical and persistence frameworks.
- [x] No unused future-phase project or abstraction is added.
- [x] No persistence or migration is added for P1.

## Features

- [x] Range, body, upper wick, and lower wick match the documented formulas.
- [x] True Range handles the first candle, no-gap candles, gap-up, and gap-down deterministically.
- [x] Wilder ATR uses the configured period, documented seed, and recurrence.
- [x] ATR becomes available exactly at the documented warmup boundary.
- [x] Wick/range and range/body-to-ATR values handle unavailable denominators explicitly.
- [x] ATR percentile uses only the configured prior rolling window and deterministic tie handling.
- [x] Every point retains input provenance and is available at source `CloseTimeUtc`.

## Correctness

- [x] Normal, boundary, invalid-input, zero-range, equal-price, and insufficient-history tests pass.
- [x] Duplicate, missing, out-of-order, and mixed-stream inputs are rejected without repair.
- [x] Prefix and future-append tests prove no look-ahead or historical rewriting.
- [x] Repeated calculation with identical input/configuration produces identical logical results.
- [x] Full existing unit and native PostgreSQL integration test suites pass.

## Scope and safety

- [x] No swing/BOS/CHoCH or P2 behavior exists.
- [x] No Supply/Demand, FTB, Gap, Liquidity, Regime, Spike, Shadow, Approach, setup, scoring, risk, backtesting, execution, API, or Worker logic exists.
- [x] No Python, Docker, or Testcontainers dependency is added.
- [x] No credential, password, generated artifact, or machine-specific file is committed.

## Verification and closure

- [x] Release build passes with zero warnings and errors.
- [x] Formatting verification passes.
- [x] EF model has no pending changes.
- [x] Relevant direct/transitive package vulnerability checks pass.
- [x] `git diff --check` passes.
- [x] Complete P1 diff receives independent review.
- [x] `docs/STRATEGY_RULES.md`, `docs/ROADMAP.md`, and `docs/DECISIONS.md` reflect actual implementation decisions.
- [x] One phase-specific P1 commit is created only after every applicable criterion passes.
- [x] Working tree is clean after the commit.
- [x] P2 remains unimplemented and is not started before P1 closure.
