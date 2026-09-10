using Research.Domain.Pivots;

namespace Research.Domain.Tests;

public sealed class PivotParametersTests
{
    [Fact]
    public void Defaults_MatchJtPivot001VersionOne()
    {
        var parameters = PivotParameters.Default;

        Assert.Equal(3, parameters.LeftWindow);
        Assert.Equal(3, parameters.RightWindow);
        Assert.Equal(0.38m, parameters.MinimumRetracement);
        Assert.Equal((12, 26, 9), (parameters.MacdFast, parameters.MacdSlow, parameters.MacdSignal));
        Assert.Equal(TiePolicy.RejectTies, parameters.TiePolicy);
        Assert.Equal(OutsideBarPolicy.Reject, parameters.OutsideBarPolicy);
    }

    [Theory]
    [InlineData(1, 3, 12, 26, 9)]
    [InlineData(3, 6, 12, 26, 9)]
    [InlineData(3, 3, 26, 12, 9)]
    [InlineData(3, 3, 12, 26, 0)]
    public void Constructor_WhenParameterIsOutsideVersionOneConstraints_Throws(
        int left, int right, int fast, int slow, int signal)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PivotParameters(left, right, 0.38m, fast, slow, signal));
    }

    [Theory]
    [InlineData("0.29")]
    [InlineData("0.51")]
    public void Constructor_WhenRetracementIsOutsideExperimentRange_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PivotParameters(3, 3, decimal.Parse(value), 12, 26, 9));
    }
}
