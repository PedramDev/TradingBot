namespace TradingBot.Strategy;

public sealed class TradePlanOptions
{
    public TradePlanOptions(
        decimal stopBufferPrice,
        decimal targetRMultiple,
        decimal minimumGrossRR)
    {
        if (stopBufferPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(stopBufferPrice));
        }

        if (targetRMultiple <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(targetRMultiple));
        }

        if (minimumGrossRR <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumGrossRR));
        }

        StopBufferPrice = stopBufferPrice;
        TargetRMultiple = targetRMultiple;
        MinimumGrossRR = minimumGrossRR;
        ConfigurationFingerprint = CanonicalTradePlanIdentity.ConfigurationFingerprint(this);
    }

    public decimal StopBufferPrice { get; }

    public decimal TargetRMultiple { get; }

    public decimal MinimumGrossRR { get; }

    public string ConfigurationFingerprint { get; }
}

public sealed class TradePlanSizingInput
{
    public TradePlanSizingInput(
        decimal riskCapital,
        decimal riskValuePerPriceUnitPerQuantity,
        decimal? quantityStep)
    {
        if (riskCapital <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(riskCapital));
        }

        if (riskValuePerPriceUnitPerQuantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(riskValuePerPriceUnitPerQuantity));
        }

        if (quantityStep <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityStep));
        }

        RiskCapital = riskCapital;
        RiskValuePerPriceUnitPerQuantity = riskValuePerPriceUnitPerQuantity;
        QuantityStep = quantityStep;
        InputFingerprint = CanonicalTradePlanIdentity.SizingInputFingerprint(this);
    }

    public decimal RiskCapital { get; }

    public decimal RiskValuePerPriceUnitPerQuantity { get; }

    public decimal? QuantityStep { get; }

    public string InputFingerprint { get; }
}
