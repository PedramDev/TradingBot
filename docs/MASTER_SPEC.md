# Master Specification

## 1. Objective

Build a market-analysis and trading research platform that can approximately determine WHERE a trade is worth considering, WHEN an entry becomes valid, and HOW that trade should be risk-managed.

The system starts as an analysis/research engine. Live trading comes only after validation.

Primary initial timeframe concept:
- Entry analysis: 15m
- Structure/context: 1h
- Higher-timeframe context: 4h

Lookback values are parameters to be validated, not fixed truths.

## 2. Core analytical concepts

The research platform must eventually support explicit definitions for:

- Candle anatomy
- ATR and volatility
- Swing points
- HH / HL / LH / LL
- BOS
- CHoCH
- Market Regime
- Supply
- Demand
- Zone quality
- Zone freshness
- FTB (First Time Back)
- Gap / Imbalance
- Node / price acceptance area
- Spike
- Displacement
- Momentum
- Shadow / Wick
- Rejection
- Acceptance
- Liquidity
- Equal High / Equal Low
- Liquidity Pool
- Sweep / Grab / Break
- Approach Quality
- Compression
- Retest Quality
- Opposing Zone
- Path to Target
- Risk / Reward

No concept may remain only a visual/manual concept when used by the production strategy.

## 3. Strategy decomposition

### WHERE
Determine where an opportunity is worth monitoring:
- Higher-timeframe context
- Market regime
- Market structure
- Liquidity structure
- Supply/Demand zones
- Premium/discount or range location where useful

### WHEN
Determine when an entry becomes valid:
- FTB / freshness
- liquidity sweep
- rejection / acceptance
- gap / imbalance interaction
- displacement
- spike/momentum
- CHoCH
- BOS
- retest
- approach quality

### HOW
Determine execution and risk:
- entry model
- invalidation
- stop loss
- targets
- RR
- position size
- trade management
- execution constraints

These concerns must remain separable in code and research.

## 4. Initial system output

The analysis system should eventually produce structured output similar to:

```json
{
  "symbol": "BTCUSDT",
  "timeframe": "M15",
  "decision": "BUY",
  "setupType": "DEMAND_FTB_SWEEP",
  "scores": {
    "context": 78,
    "zone": 86,
    "approach": 71,
    "trigger": 76,
    "risk": 82
  },
  "reasons": [
    "HTF_BULLISH",
    "FRESH_DEMAND",
    "FTB",
    "LIQUIDITY_SWEEP",
    "BULLISH_CHOCH"
  ],
  "entry": 100.0,
  "stop": 98.5,
  "target": 103.0,
  "rr": 2.0
}
```

Scores are initially heuristic research scores, not probabilities.
They may only be called probabilities after calibration against historical outcomes.

## 5. Multi-timeframe rules

At timestamp T:
- 15m logic may use only data available at T.
- 1h context may use only 1h candles closed/known by T unless an explicit intrabar mode is implemented.
- 4h context follows the same rule.
- Never forward-fill future higher-timeframe close information into earlier 15m bars.

Timestamp semantics must be documented for every data provider.

## 6. Zone lifecycle

Zones are stateful domain objects/events.

Suggested states:
- Created
- Active
- Approaching
- FirstTouch
- Retested
- Weakened
- Broken
- Invalidated
- Expired

Zone quality may change over time.

Store:
- zone id
- symbol
- timeframe
- type
- proximal
- distal
- created timestamp
- detection/confirmation timestamp if different
- base information
- departure quality
- touch count
- penetration
- age
- freshness
- state
- invalidation reason
- feature/version metadata

## 7. Liquidity lifecycle

Suggested states:
- Created
- Active
- Approached
- Swept
- Broken
- Consumed
- Invalidated

Sweep and break must have separate deterministic definitions.

## 8. Gap lifecycle

Suggested states:
- Created
- Untouched
- PartiallyFilled
- HalfFilled
- FullyFilled
- Invalidated

Store fill percentage rather than only a boolean.

## 9. Setup lifecycle

Suggested states:
- Created
- Watching
- Triggered
- Rejected
- Expired
- Executed
- Completed

Each setup receives a stable SetupId to avoid duplicate signals.

## 10. Setup families

Research families may include:
- DEMAND_FTB
- SUPPLY_FTB
- DEMAND_SWEEP
- SUPPLY_SWEEP
- DEMAND_CHOCH
- SUPPLY_CHOCH
- DEMAND_GAP_FTB
- SUPPLY_GAP_FTB
- LIQUIDITY_REVERSAL
- BREAKOUT_RETEST

Do not assume all families are profitable.

## 11. Hard filters vs soft scores

Hard filters can reject a trade:
- corrupted/insufficient data
- invalid zone
- RR below configured threshold
- execution impossible
- unacceptable spread
- explicit higher-timeframe prohibition if validated

Soft evidence contributes to ranking:
- context
- zone quality
- freshness
- liquidity
- gap
- departure
- approach
- rejection
- structure confirmation
- execution quality

Do not double-count correlated evidence without validation.

## 12. NO_TRADE

NO_TRADE is a first-class outcome.

The system must never be forced to generate a trade.
Ambiguous/conflicting evidence should be representable and auditable.

## 13. Backtest requirements

Backtest must be event/sequential and time-correct.

At each event:
1. expose only information available at that time
2. update derived state
3. update zones/liquidity
4. evaluate setups
5. evaluate risk
6. simulate execution if enabled
7. record outcome/audit

Ambiguous OHLC bars where both stop and target are touched require a conservative or higher-resolution policy.

## 14. Result labels

Do not store only win/loss.

Store:
- MFE
- MAE
- hit 1R / 2R / 3R
- time to 1R / 2R / stop
- bars in trade
- max favorable/adverse move
- result by horizon: 4, 8, 16, 32, 64 bars where useful

## 15. Research goals

The system must be able to answer:
- Does Supply/Demand add edge?
- Does FTB add edge?
- Does Gap add edge?
- Does Liquidity Sweep add edge?
- Does CHoCH add edge?
- Does Approach Quality add edge?
- Which combinations improve out-of-sample expectancy?
- Which features are redundant?
- Which regimes/sessions/symbols matter?

## 16. ML policy

ML is optional and late-stage.

Prerequisites:
- reliable feature pipeline
- reliable labels
- no leakage
- sufficient sample size
- validated rule-engine baseline
- out-of-sample process

Initial ML candidates in .NET may use ML.NET, ONNX Runtime, or external inference only if explicitly approved.

Preferred first role:
Rule Engine -> Setup Candidate -> ML Meta-label: Trade / Skip

## 17. Live policy

Live automated execution is not part of early milestones.

Required progression:
Historical Backtest
-> Replay
-> Walk Forward
-> Robustness
-> Paper Trading
-> Shadow Trading
-> Small Live
-> scaled Live only after explicit approval.
