using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class P13ScoreMappingTests
{
    [Fact]
    public void Map_ExplicitConstantRangesOwnSharedBoundaryExactlyOnce()
    {
        var mapping = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 0m, false, 10m),
            ScoreRange.Constant(0m, true, null, false, 90m),
        ]);

        Assert.Equal(10m, mapping.Map(-1m));
        Assert.Equal(90m, mapping.Map(0m));
        Assert.Equal(90m, mapping.Map(1m));
    }

    [Fact]
    public void Map_ExplicitInterpolationUsesConfiguredEndpointAndInteriorScores()
    {
        var mapping = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 0m, false, 5m),
            ScoreRange.Interpolate(0m, true, 10m, true, 20m, 80m),
            ScoreRange.Constant(10m, false, null, false, 95m),
        ]);

        Assert.Equal(20m, mapping.Map(0m));
        Assert.Equal(50m, mapping.Map(5m));
        Assert.Equal(80m, mapping.Map(10m));
        Assert.Equal(95m, mapping.Map(11m));
    }

    [Fact]
    public void Constructor_RejectsIncompleteOverlappingOrUnsupportedMappings()
    {
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            ScoreRange.Constant(-1m, true, null, false, 50m),
        ]));
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 0m, true, 10m),
            ScoreRange.Constant(0m, true, null, false, 90m),
        ]));
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 0m, false, 10m),
            ScoreRange.Constant(1m, true, null, false, 90m),
        ]));
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            new ScoreRange(
                null,
                false,
                null,
                false,
                ScoreRangeMode.LinearInterpolation,
                0m,
                100m),
        ]));
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            ScoreRange.Constant(null, false, null, false, 101m),
        ]));
        Assert.Throws<ArgumentException>(() => new ScoreMapping(
        [
            ScoreRange.Constant(null, false, decimal.MinValue, false, 0m),
            ScoreRange.Interpolate(
                decimal.MinValue,
                true,
                decimal.MaxValue,
                true,
                0m,
                100m),
            ScoreRange.Constant(decimal.MaxValue, false, null, false, 100m),
        ]));
    }

    [Fact]
    public void Options_RequireExplicitValidWeightsThresholdAndImmutableMappings()
    {
        var ranges = new List<ScoreRange>
        {
            ScoreRange.Constant(null, false, null, false, 50m),
        };
        var mapping = new ScoreMapping(ranges);
        ranges.Clear();

        Assert.Single(mapping.Ranges);
        Assert.Throws<ArgumentException>(() => CreateOptions(mapping, 50m, 25m, 24m, 50m));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateOptions(mapping, -1m, 51m, 50m, 50m));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateOptions(mapping, 50m, 25m, 25m, 101m));

        var options = CreateOptions(mapping, 50m, 25m, 25m, 50m);
        Assert.Equal(100m, options.ZoneWeight + options.ReactionWeight + options.ApproachWeight);
    }

    [Fact]
    public void ConfigurationFingerprint_NormalizesDecimalScaleAndChangesForMaterialMappingMutation()
    {
        var first = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 1.0m, false, 20.0m),
            ScoreRange.Constant(1.00m, true, null, false, 80.00m),
        ]);
        var equivalent = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 1m, false, 20m),
            ScoreRange.Constant(1m, true, null, false, 80m),
        ]);
        var changed = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, 1m, false, 21m),
            ScoreRange.Constant(1m, true, null, false, 80m),
        ]);

        Assert.Equal(
            CreateOptions(first, 50m, 25m, 25m, 50m).ConfigurationFingerprint,
            CreateOptions(equivalent, 50m, 25m, 25m, 50m).ConfigurationFingerprint);
        Assert.NotEqual(
            CreateOptions(first, 50m, 25m, 25m, 50m).ConfigurationFingerprint,
            CreateOptions(changed, 50m, 25m, 25m, 50m).ConfigurationFingerprint);
    }

    private static DecisionScoringOptions CreateOptions(
        ScoreMapping mapping,
        decimal zoneWeight,
        decimal reactionWeight,
        decimal approachWeight,
        decimal threshold) => new(
            TradingBot.Domain.Timeframe.M15,
            ZoneMetricSelector.DepartureBodyAtr,
            mapping,
            ReactionMetricSelector.DirectionalWickRange,
            mapping,
            ApproachMetricSelector.NetMovementAtr,
            mapping,
            zoneWeight,
            reactionWeight,
            approachWeight,
            threshold);
}
