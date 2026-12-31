using LEHA.Guard.Core.Services;
using Xunit;

namespace LEHA.Guard.Tests;

public sealed class MotionAnalyzerTests
{
    [Fact]
    public void IdenticalFrames_ReturnZeroScore()
    {
        byte[] a = new byte[100 * 100];
        byte[] b = new byte[100 * 100];
        double score = MotionAnalyzer.ComputeMotionScore(a, b, 100, 100, NormalizedRegion.Full);
        Assert.Equal(0.0, score);
        Assert.False(MotionAnalyzer.IsMotionTriggered(score, 80));
    }

    [Fact]
    public void ChangedRegion_TriggersMotion()
    {
        byte[] a = new byte[100 * 100];
        byte[] b = new byte[100 * 100];
        for (int i = 0; i < b.Length; i++) b[i] = 200;
        double score = MotionAnalyzer.ComputeMotionScore(a, b, 100, 100, new NormalizedRegion(0.2, 0.2, 0.8, 0.8));
        Assert.True(score > 90.0);
        Assert.True(MotionAnalyzer.IsMotionTriggered(score, 50));
    }
}
