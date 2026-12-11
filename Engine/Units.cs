using System.Globalization;
using System.Text.RegularExpressions;

namespace Drywall;

public enum UnitSystem { Imperial, Metric }

// Everything is stored in decimal feet and square feet. Units only change what
// the user types and sees, so pricing and quantities never depend on them.
public static partial class Units
{
    public const decimal MetresPerFoot = 0.3048m; // exact by definition
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Accepts, in feet:  8.5   8'   8' 6"   8'6   8'-6"   8-6   8 ft 6 in   8' 6 1/2"   8-6-1/2   102"   6 1/2"
    // and metric:        2.6 m   2600 mm   260 cm
    // A bare number is decimal feet in an imperial project and metres in a metric one.
    public static decimal Parse(string? text, UnitSystem system)
    {
        var s = Normalize(text);
        Rules.Require(s.Length > 0, "Enter a length.");
        Match m;
        if ((m = Metric().Match(s)).Success)
        {
            decimal n = Number(m.Groups["n"].Value);
            decimal metres = m.Groups["u"].Value switch { "mm" => n / 1000, "cm" => n / 100, _ => n };
            return Positive(metres / MetresPerFoot);
        }
        if ((m = Bare().Match(s)).Success)
            return Positive(system == UnitSystem.Metric ? Number(m.Groups["n"].Value) / MetresPerFoot : Number(m.Groups["n"].Value));
        if ((m = InchesOnly().Match(s)).Success)
            return Positive(Inches(m) / 12);
        if ((m = FeetInches().Match(s)).Success)
        {
            decimal feet = Number(m.Groups["f"].Value);
            decimal inches = Inches(m);
            Rules.Require(inches < 12, "Inches must be less than 12 when feet are given, e.g. 8' 6\".");
            Rules.Require(m.Groups["fu"].Success || m.Groups["h"].Success, "Write feet and inches as 8' 6\" or 8-6.");
            return Positive(feet + inches / 12);
        }
        throw new ArgumentException($"Could not read \"{text?.Trim()}\" as a length. Examples: 8' 6\", 8-6, 8.5, 2.6 m, 2600 mm.");
    }
    static decimal Inches(Match m)
    {
        decimal inches = m.Groups["w"].Success ? Number(m.Groups["w"].Value) : 0;
        if (m.Groups["fr"].Success)
        {
            decimal num = Number(m.Groups["num"].Value), den = Number(m.Groups["den"].Value);
            Rules.Require(den > 0 && num < den, "Check the fraction of an inch, e.g. 6 1/2\".");
            inches += num / den;
        }
        return inches;
    }
    static decimal Number(string s)
    {
        Rules.Require(decimal.TryParse(s, NumberStyles.AllowDecimalPoint, Inv, out var n), "Use a decimal point, e.g. 8.5.");
        return n;
    }
    static decimal Positive(decimal feet)
    {
        Rules.Require(feet is > 0 and <= 100000, "Length must be greater than zero.");
        return feet;
    }
    static string Normalize(string? text) => (text ?? "").Trim().ToLowerInvariant()
        .Replace('′', '\'').Replace('’', '\'').Replace('‘', '\'').Replace('″', '"').Replace('”', '"').Replace('“', '"')
        .Replace("''", "\"").Replace('–', '-').Replace('‑', '-');

    [GeneratedRegex(@"^(?<n>\d+(\.\d+)?|\.\d+)\s*(?<u>mm|cm|m)$")] private static partial Regex Metric();
    [GeneratedRegex(@"^(?<n>\d+(\.\d+)?|\.\d+)$")] private static partial Regex Bare();
    [GeneratedRegex(@"^(?:(?<w>\d+(\.\d+)?)(?:\s+|\s*-\s*)?)?(?<fr>(?<num>\d+)/(?<den>\d+))?\s*(""|in|inch|inches)$")] private static partial Regex InchesOnly();
    [GeneratedRegex(@"^(?<f>\d+)\s*(?<fu>'|ft|feet|foot)?\s*(?<h>-\s*)?(?:(?<w>\d+(\.\d+)?)?(?:(?:\s+|\s*-\s*)(?<fr>(?<num>\d+)/(?<den>\d+))|(?<fr>(?<num>\d+)/(?<den>\d+)))?\s*(""|in|inch|inches)?)?$")] private static partial Regex FeetInches();

    // 8' 6 1/2" to the nearest 1/16 inch, or 2.59 m.
    public static string Length(decimal feet, UnitSystem system)
    {
        if (system == UnitSystem.Metric) return (feet * MetresPerFoot).ToString("N2", Inv) + " m";
        bool negative = feet < 0; feet = Math.Abs(feet);
        long sixteenths = (long)decimal.Round(feet * 12 * 16, 0, MidpointRounding.AwayFromZero);
        long ft = sixteenths / (12 * 16), rest = sixteenths % (12 * 16);
        long inch = rest / 16, frac = rest % 16;
        string fraction = "";
        if (frac > 0)
        {
            long den = 16;
            while (frac % 2 == 0) { frac /= 2; den /= 2; }
            fraction = $" {frac}/{den}";
        }
        return (negative ? "−" : "") + $"{ft:N0}' {inch}{fraction}\"";
    }
    public static string Area(decimal squareFeet, UnitSystem system) => system == UnitSystem.Metric
        ? (squareFeet * MetresPerFoot * MetresPerFoot).ToString("N2", Inv) + " m²"
        : squareFeet.ToString("N2", Inv) + " sq ft";
    public static string Name(UnitSystem system) => system == UnitSystem.Metric ? "metres" : "feet and inches";
}
