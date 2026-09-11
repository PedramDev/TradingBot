using Research.Application.Configuration;

namespace Research.Application.Tests;

public sealed class DeterministicConfigurationHasherTests
{
    [Fact]
    public void Compute_WhenObjectPropertyOrderDiffers_ProducesIdenticalCanonicalJsonAndHash()
    {
        const string first = "{\"seed\":7,\"parameters\":{\"right\":3,\"left\":3},\"symbols\":[\"BTCUSDT\"]}";
        const string second = "{\"symbols\":[\"BTCUSDT\"],\"parameters\":{\"left\":3,\"right\":3},\"seed\":7}";

        var firstResult = DeterministicConfigurationHasher.Compute(first);
        var secondResult = DeterministicConfigurationHasher.Compute(second);

        Assert.Equal(firstResult, secondResult);
        Assert.Equal(64, firstResult.Hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", firstResult.Hash);
    }

    [Fact]
    public void Compute_WhenConfigurationChanges_ChangesHash()
    {
        var first = DeterministicConfigurationHasher.Compute("{\"seed\":7}");
        var second = DeterministicConfigurationHasher.Compute("{\"seed\":8}");

        Assert.NotEqual(first.Hash, second.Hash);
    }

    [Fact]
    public void Compute_WhenJsonIsInvalid_Throws()
    {
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => DeterministicConfigurationHasher.Compute("not-json"));
    }
}
