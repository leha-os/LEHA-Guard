namespace LEHA.Guard.Core.Services;

public readonly record struct NormalizedRegion(double Left, double Top, double Right, double Bottom)
{
    public static NormalizedRegion Full => new(0.0, 0.0, 1.0, 1.0);
}

public static class MotionAnalyzer
{
    public static double ComputeMotionScore(
        ReadOnlySpan<byte> previousGray,
        ReadOnlySpan<byte> currentGray,
        int width,
        int height,
        NormalizedRegion region,
        int pixelDiffThreshold = 25)
    {
        if (width <= 0 || height <= 0 || previousGray.Length < width * height || currentGray.Length < width * height)
        {
            return 0.0;
        }

        int x0 = Math.Clamp((int)Math.Floor(region.Left * width), 0, width - 1);
        int y0 = Math.Clamp((int)Math.Floor(region.Top * height), 0, height - 1);
        int x1 = Math.Clamp((int)Math.Ceiling(region.Right * width), x0 + 1, width);
        int y1 = Math.Clamp((int)Math.Ceiling(region.Bottom * height), y0 + 1, height);

        int changed = 0;
        int sampled = 0;

        for (int y = y0; y < y1; y += 2)
        {
            int rowOffset = y * width;
            for (int x = x0; x < x1; x += 2)
            {
                int idx = rowOffset + x;
                int diff = Math.Abs(currentGray[idx] - previousGray[idx]);
                if (diff >= pixelDiffThreshold)
                {
                    changed++;
                }
                sampled++;
            }
        }

        if (sampled == 0) return 0.0;
        return (double)changed / sampled * 100.0;
    }

    public static bool IsMotionTriggered(double motionScorePercent, int sensitivity)
    {
        int clamped = Math.Clamp(sensitivity, 1, 100);
        double requiredPercent = 15.0 - ((clamped - 1) / 99.0 * 14.2);
        return motionScorePercent >= requiredPercent;
    }
}
