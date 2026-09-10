# Research and Validation

## Principle

The platform is built to falsify hypotheses, not to confirm them.

## Minimum metrics

Per strategy and per relevant segment:
- trade count
- win rate
- average win R
- average loss R
- expectancy R
- profit factor
- maximum drawdown
- longest losing streak
- exposure
- recovery factor
- MFE
- MAE
- time in trade
- time to target/stop

Sharpe/Sortino may be included when return sampling is appropriately defined.

## Segment results by

- symbol
- venue if relevant
- setup type
- market regime
- timeframe
- hour/session
- volatility bucket
- zone score bucket
- freshness/touch count
- liquidity event
- RR bucket
- strategy version

## Ablation

Compare:
- full system
- without FTB
- without gap
- without liquidity
- without HTF context
- without CHoCH
- without approach filter
- other feature families

A feature that does not improve out-of-sample utility should be removable.

## Parameter optimization

Never select only the single best point.

Require:
- sensitivity map
- neighboring parameter performance
- stable regions
- out-of-sample verification

## Walk-forward

Typical process:
1. research/train window
2. choose parameters using only that window
3. validate next untouched period
4. move window
5. repeat
6. aggregate

## Robustness

Later phases:
- Monte Carlo reorder/resampling
- bootstrap confidence intervals
- randomized slippage
- randomized latency
- missing-trade tests
- parameter perturbation
- different symbols
- different venues/datasets
- regime segmentation
- outlier dependence

## Score calibration

A score is not a probability.

After sufficient samples:
- bucket score ranges
- measure empirical outcome rates
- build calibration curves
- estimate P(+XR before -1R)
- combine probability, payoff, and costs into expected value

## Outcome horizons

Useful candidate horizons:
- 4 bars
- 8 bars
- 16 bars
- 32 bars
- 64 bars

Do not hardcode these as universal truths.

## Data leakage checklist

Before accepting any result ask:
- Did any feature use a future bar?
- Did pivot labels appear before confirmation?
- Did HTF closed values leak backward?
- Did optimization see test data?
- Did dataset cleaning use future knowledge?
- Did outcome labels leak into input features?
