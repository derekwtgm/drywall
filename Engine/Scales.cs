namespace Drywall;

// A drawing scale written as 1:Ratio. 1/4" = 1'-0" is 1:48 (one paper inch is 48 real inches).
public sealed record ScalePreset(string Label, decimal Ratio);

public static class ScalePresets
{
    // Standard architectural, engineering and metric drawing scales. These are
    // definitions, not estimates: each ratio follows exactly from its label.
    public static readonly IReadOnlyList<ScalePreset> All =
    [
        new("1/16\" = 1'-0\"", 192), new("3/32\" = 1'-0\"", 128), new("1/8\" = 1'-0\"", 96),
        new("3/16\" = 1'-0\"", 64), new("1/4\" = 1'-0\"", 48), new("3/8\" = 1'-0\"", 32),
        new("1/2\" = 1'-0\"", 24), new("3/4\" = 1'-0\"", 16), new("1\" = 1'-0\"", 12),
        new("1 1/2\" = 1'-0\"", 8), new("3\" = 1'-0\"", 4),
        new("1\" = 10'", 120), new("1\" = 20'", 240), new("1\" = 30'", 360), new("1\" = 40'", 480),
        new("1\" = 50'", 600), new("1\" = 60'", 720), new("1\" = 100'", 1200),
        new("1:10", 10), new("1:20", 20), new("1:25", 25), new("1:50", 50), new("1:75", 75),
        new("1:100", 100), new("1:200", 200), new("1:250", 250), new("1:500", 500),
    ];
    public static string Describe(decimal ratio)
    {
        if (All.FirstOrDefault(p => p.Ratio == ratio)?.Label is string label) return label;
        // Other architectural scales, e.g. 2" = 1'-0" (1:6) or 1 1/4" = 1'-0", written as found on drawings.
        if (ratio > 0 && 12 / ratio * 32 is var n && n == decimal.Round(n) && n is > 0 and < 32 * 6)
        {
            int whole = (int)(n / 32), num = (int)(n % 32), den = 32;
            while (num > 0 && num % 2 == 0) { num /= 2; den /= 2; }
            string inch = num == 0 ? $"{whole}" : whole == 0 ? $"{num}/{den}" : $"{whole} {num}/{den}";
            return $"{inch}\" = 1'-0\"";
        }
        return $"1:{ratio:G29}";
    }

    // A preset scale for a page whose printed width is paperWidthInches. The page is
    // 1,000 drawing units wide, so its full width represents paper inches × ratio.
    public static Calibration Calibration(decimal ratio, decimal paperWidthInches)
    {
        Rules.Require(ratio is > 0 and <= 100000, "Choose a drawing scale.");
        Rules.Require(paperWidthInches is > 0 and <= 2000, "Unknown page size. Calibrate with two clicks instead.");
        return new(new(0, 0), new(1000, 0), paperWidthInches * ratio / 12, ratio);
    }
}

// Result of checking a scale against a dimension printed on the drawing.
public sealed record ScaleCheck(decimal Measured, decimal Known, decimal PercentOff)
{
    // Measures between two clicks with the given scale and compares with the known length (feet).
    public static ScaleCheck Of(Calibration scale, Pt a, Pt b, decimal knownFeet)
    {
        Rules.Require(knownFeet > 0, "Enter the dimension printed on the drawing.");
        decimal measured = Geometry.Measure([a, b], false, scale);
        return new(measured, knownFeet, decimal.Round(100 * (measured - knownFeet) / knownFeet, 2, MidpointRounding.AwayFromZero));
    }
}
