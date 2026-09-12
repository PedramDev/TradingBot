using Research.Domain.Backtesting;
using Research.Domain.MarketData;
using Research.Domain.Metrics;

namespace Research.Application.Backtesting;

public sealed class DeterministicExecutionKernel
{
    public IReadOnlyList<BacktestTrade> Execute(
        IReadOnlyList<ResearchCandle> candles,
        IReadOnlyList<TradeIntent> intents,
        ExecutionCostModel costModel,
        IntrabarAmbiguityPolicy ambiguityPolicy,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(costModel);
        if (!Enum.IsDefined(ambiguityPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(ambiguityPolicy));
        }

        CandleStreamValidator.Validate(candles, nameof(candles));
        cancellationToken.ThrowIfCancellationRequested();

        if (intents.Select(item => item.TradeId).Distinct().Count() != intents.Count)
        {
            throw new ArgumentException("Trade intent identifiers must be unique.", nameof(intents));
        }

        if (intents.Select(item => item.RunId).Distinct().Take(2).Count() > 1)
        {
            throw new ArgumentException("All trade intents must belong to one run.", nameof(intents));
        }

        var trades = new List<BacktestTrade>();
        foreach (var intent in intents.OrderBy(item => item.SignalSequence).ThenBy(item => item.TradeId))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var signalIndex = FindSequence(candles, intent.SignalSequence);
            if (intent.SignalTimeUtc.Offset != TimeSpan.Zero ||
                intent.SignalTimeUtc != candles[signalIndex].CloseTimeUtc)
            {
                throw new ArgumentException(
                    "Signal time must equal the close time of its closed signal candle.", nameof(intents));
            }

            var entryIndex = signalIndex + 1;
            var entryReference = 0m;
            var limitFilledAtOpen = false;

            if (intent.EntryOrderType == EntryOrderType.Limit)
            {
                var lastEntryIndex = Math.Min(candles.Count - 1, signalIndex + intent.EntryExpiryBars);
                entryIndex = -1;
                for (var candidateIndex = signalIndex + 1; candidateIndex <= lastEntryIndex; candidateIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var candidate = candles[candidateIndex];
                    var marketableAtOpen = intent.Direction == TradeDirection.Long
                        ? candidate.Open <= intent.LimitPrice
                        : candidate.Open >= intent.LimitPrice;
                    var limitTouched = intent.Direction == TradeDirection.Long
                        ? candidate.Low <= intent.LimitPrice
                        : candidate.High >= intent.LimitPrice;
                    if (!limitTouched)
                    {
                        continue;
                    }

                    entryIndex = candidateIndex;
                    limitFilledAtOpen = marketableAtOpen;
                    entryReference = marketableAtOpen ? candidate.Open : intent.LimitPrice!.Value;
                    break;
                }
            }

            if (entryIndex >= candles.Count)
            {
                continue;
            }

            if (entryIndex < 0)
            {
                continue;
            }

            var entryCandle = candles[entryIndex];
            if (intent.EntryOrderType == EntryOrderType.MarketNextOpen)
            {
                entryReference = entryCandle.Open;
            }

            var bracketIsValid = intent.Direction == TradeDirection.Long
                ? intent.StopPrice < entryReference && intent.TargetPrice > entryReference
                : intent.TargetPrice < entryReference && intent.StopPrice > entryReference;
            if (!bracketIsValid)
            {
                throw new ArgumentException("Stop and target must strictly bracket the entry price.", nameof(intents));
            }

            var canEvaluateEntryCandle =
                intent.EntryOrderType == EntryOrderType.MarketNextOpen || limitFilledAtOpen;
            if (!canEvaluateEntryCandle && entryIndex == candles.Count - 1)
            {
                continue;
            }

            var highestPrice = canEvaluateEntryCandle ? entryCandle.High : entryReference;
            var lowestPrice = canEvaluateEntryCandle ? entryCandle.Low : entryReference;
            var exitIndex = -1;
            var exitReference = 0m;
            var exitReason = TradeExitReason.EndOfData;
            var ambiguityResolution = AmbiguityResolution.None;

            var firstExitIndex = canEvaluateEntryCandle ? entryIndex : entryIndex + 1;
            for (var candleIndex = firstExitIndex; candleIndex < candles.Count; candleIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var candle = candles[candleIndex];
                highestPrice = Math.Max(highestPrice, candle.High);
                lowestPrice = Math.Min(lowestPrice, candle.Low);
                var stopTouched = intent.Direction == TradeDirection.Long
                    ? candle.Low <= intent.StopPrice
                    : candle.High >= intent.StopPrice;
                var targetTouched = intent.Direction == TradeDirection.Long
                    ? candle.High >= intent.TargetPrice
                    : candle.Low <= intent.TargetPrice;
                if (!stopTouched && !targetTouched)
                {
                    continue;
                }

                var isAmbiguous = stopTouched && targetTouched;
                var exitsAtStop = stopTouched &&
                                  (!targetTouched || ambiguityPolicy == IntrabarAmbiguityPolicy.StopFirst);
                exitReference = exitsAtStop ? intent.StopPrice : intent.TargetPrice;
                exitReason = exitsAtStop ? TradeExitReason.Stop : TradeExitReason.Target;
                ambiguityResolution = !isAmbiguous
                    ? AmbiguityResolution.None
                    : exitsAtStop
                        ? AmbiguityResolution.Stop
                        : AmbiguityResolution.Target;
                exitIndex = candleIndex;
                break;
            }

            if (exitIndex < 0)
            {
                exitIndex = candles.Count - 1;
                exitReference = candles[exitIndex].Close;
                exitReason = TradeExitReason.EndOfData;
            }

            var exitCandle = candles[exitIndex];
            var riskPerUnit = Math.Abs(entryReference - intent.StopPrice);
            var directionFactor = intent.Direction == TradeDirection.Long ? 1m : -1m;
            var grossPnl = (exitReference - entryReference) * intent.Quantity * directionFactor;
            var holdingBars = exitIndex - entryIndex + (canEvaluateEntryCandle ? 1 : 0);
            var spreadCost = costModel.SpreadPerUnit * intent.Quantity;
            var slippageCost = costModel.SlippagePerUnitPerSide * intent.Quantity * 2m;
            var commissionCost = costModel.CommissionPerUnitPerSide * intent.Quantity * 2m;
            var swapCost = costModel.SwapPerUnitPerBar * intent.Quantity * holdingBars;
            var totalCost = spreadCost + slippageCost + commissionCost + swapCost;
            var netPnl = grossPnl - totalCost;
            var halfSpread = costModel.SpreadPerUnit / 2m;
            var entryPrice = entryReference + (directionFactor * (halfSpread + costModel.SlippagePerUnitPerSide));
            var exitPrice = exitReference - (directionFactor * (halfSpread + costModel.SlippagePerUnitPerSide));
            var mfeR = intent.Direction == TradeDirection.Long
                ? (highestPrice - entryReference) / riskPerUnit
                : (entryReference - lowestPrice) / riskPerUnit;
            var maeR = intent.Direction == TradeDirection.Long
                ? (entryReference - lowestPrice) / riskPerUnit
                : (highestPrice - entryReference) / riskPerUnit;

            trades.Add(new BacktestTrade(
                intent.TradeId,
                intent.RunId,
                entryCandle.Symbol,
                entryCandle.Timeframe,
                intent.Direction,
                canEvaluateEntryCandle ? entryCandle.OpenTimeUtc : entryCandle.CloseTimeUtc,
                exitCandle.CloseTimeUtc,
                entryPrice,
                exitPrice,
                intent.Quantity,
                grossPnl,
                netPnl,
                spreadCost,
                commissionCost,
                slippageCost,
                swapCost,
                netPnl / (riskPerUnit * intent.Quantity),
                mfeR,
                maeR,
                intent.StopPrice,
                intent.TargetPrice,
                intent.Session,
                intent.Regime)
            {
                SignalSequence = intent.SignalSequence,
                SignalTimeUtc = intent.SignalTimeUtc,
                EntrySequence = entryCandle.Sequence,
                ExitSequence = exitCandle.Sequence,
                EntryReferencePrice = entryReference,
                ExitReferencePrice = exitReference,
                EntryOrderType = intent.EntryOrderType,
                RequestedLimitPrice = intent.LimitPrice,
                EntryExpiryBars = intent.EntryExpiryBars,
                ExitReason = exitReason,
                AmbiguityPolicy = ambiguityPolicy,
                AmbiguityResolution = ambiguityResolution,
                HoldingBars = holdingBars
            });
        }

        return trades;
    }

    private static int FindSequence(IReadOnlyList<ResearchCandle> candles, long sequence)
    {
        for (var index = 0; index < candles.Count; index++)
        {
            if (candles[index].Sequence == sequence)
            {
                return index;
            }
        }

        throw new ArgumentException("Signal sequence does not exist in the candle stream.", nameof(sequence));
    }
}
