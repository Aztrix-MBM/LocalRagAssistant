using LocalRagAssistant.Services;

namespace LocalRagAssistant.Tests;

public sealed class CosineSimilarityCalculatorTests
{
    private readonly CosineSimilarityCalculator _calculator = new();

    [Fact]
    public void Compute_IdenticalVectors_ReturnsOne()
    {
        float[] vector = [1.5f, -2.0f, 3.25f, 0.75f];

        double similarity = _calculator.Compute(vector, vector);

        Assert.Equal(1.0, similarity, precision: 6);
    }

    [Fact]
    public void Compute_OppositeVectors_ReturnsMinusOne()
    {
        float[] vectorA = [1.0f, -2.0f, 3.0f];
        float[] vectorB = [-1.0f, 2.0f, -3.0f];

        double similarity = _calculator.Compute(vectorA, vectorB);

        Assert.Equal(-1.0, similarity, precision: 6);
    }

    [Fact]
    public void Compute_OrthogonalVectors_ReturnsZero()
    {
        float[] vectorA = [1.0f, 0.0f, 0.0f];
        float[] vectorB = [0.0f, 1.0f, 0.0f];

        double similarity = _calculator.Compute(vectorA, vectorB);

        Assert.Equal(0.0, similarity, precision: 6);
    }

    [Fact]
    public void Compute_ZeroVector_ReturnsZeroWithoutCrashing()
    {
        float[] zero = [0.0f, 0.0f, 0.0f];
        float[] nonZero = [1.0f, 2.0f, 3.0f];

        Assert.Equal(0.0, _calculator.Compute(zero, nonZero), precision: 6);
        Assert.Equal(0.0, _calculator.Compute(zero, zero), precision: 6);
    }

    [Fact]
    public void Compute_MismatchedVectorLengths_ThrowsArgumentException()
    {
        float[] vectorA = [1.0f, 2.0f];
        float[] vectorB = [1.0f, 2.0f, 3.0f];

        var ex = Assert.Throws<ArgumentException>(() => _calculator.Compute(vectorA, vectorB));

        Assert.Contains("dimensions must match", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
