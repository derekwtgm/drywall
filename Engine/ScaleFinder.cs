using System.Text.RegularExpressions;
namespace Drywall;

public enum Confidence { Low, Medium, High }
// A scale note read from the page text, e.g. 1/4" = 1'-0" (ratio 48) or 1:50.
public sealed record ScaleNote(string Text, decimal Ratio, Pt At);
// A dimension string matched to the dimension line it labels.
public sealed record DimensionMatch(string Text, decimal Feet, Pt A, Pt B, decimal Ratio);
// The proposal shown to the user. Nothing is applied until the user confirms it.
public sealed record ScaleProposal(Calibration? Calibration, string Label, Confidence Confidence, IReadOnlyList<string> Reasons,
    IReadOnlyList<ScaleNote> Notes, IReadOnlyList<DimensionMatch> Dimensions, int Agree, bool NotToScale);

public static class ScaleText
{
    // Typographic quotes and primes become plain ' and ", one character for one, so positions still match the page text.
    public static string Normal(string s)
    {
        var c = s.Select(ch => ch switch
        {
            '’' or '‘' or '′' or '´' or '`' => '\'',
            '”' or '“' or '″' => '"',
            '–' or '—' or '‐' or '‑' => '-',
            _ => char.ToUpperInvariant(ch)
        }).ToArray();
        for (int i = 0; i + 1 < c.Length; i++)
            if (c[i] == '\'' && c[i + 1] == '\'') { c[i] = '"'; c[i + 1] = ' '; }
        return new string(c);
    }
    // Single-character fractions used by many CAD programs: ¼ ½ ¾ ⅛ ⅜ ⅝ ⅞ ⅙ ⅚ ⅓ ⅔.
    const string Vulgar = "¼½¾⅛⅜⅝⅞⅙⅚⅓⅔";
    static decimal VulgarValue(char c) => c switch
    {
        '¼' => .25m, '½' => .5m, '¾' => .75m, '⅛' => .125m, '⅜' => .375m, '⅝' => .625m, '⅞' => .875m,
        '⅙' => 1m / 6, '⅚' => 5m / 6, '⅓' => 1m / 3, '⅔' => 2m / 3, _ => 0
    };
    const string Paper = @"(?<p>\d+\s+\d+\s*/\s*\d+|\d+\s*/\s*\d+|\d*\s*[" + Vulgar + @"]|\d+(?:\.\d+)?)";
    static readonly Regex Imperial = new(Paper + @"\s*(?:""|IN\b\.?|INCH(?:ES)?\b)\s*=\s*(?<ft>\d+(?:\.\d+)?)\s*(?:'|FT\b\.?|FEET\b|FOOT\b)(?:\s*-?\s*(?<in>\d+)(?!\s*/)\s*(?:""|IN\b\.?)?)?", RegexOptions.CultureInvariant);
    static readonly Regex Metric = new(@"(?<!\d[\s.]*)(?<s>SCALE\s*:?\s*)?\b1\s*:\s*(?<n>\d{1,5})(?![\d.:])", RegexOptions.CultureInvariant);
    static readonly Regex NotToScale = new(@"\bN\.?\s?T\.?\s?S\b\.?|NOT\s+TO\s+SCALE", RegexOptions.CultureInvariant);
    // Common metric drawing ratios. A bare 1:n with another n needs the word SCALE before it,
    // so that sheet counts and grid references are not read as scales.
    internal static readonly HashSet<int> MetricRatios = [1, 2, 5, 10, 20, 25, 50, 75, 100, 125, 150, 200, 250, 300, 400, 500, 750, 1000, 1250, 1500, 2000, 2500, 5000];

    static decimal Number(string s)
    {
        s = Regex.Replace(s.Trim(), @"\s*/\s*", "/");
        decimal total = 0;
        foreach (var raw in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = raw;
            if (part.Length > 0 && Vulgar.Contains(part[^1])) { total += VulgarValue(part[^1]); part = part[..^1]; if (part.Length == 0) continue; }
            if (part.Contains('/'))
            {
                var f = part.Split('/');
                decimal den = decimal.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture);
                if (den == 0) return 0;
                total += decimal.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture) / den;
            }
            else total += decimal.Parse(part, System.Globalization.CultureInfo.InvariantCulture);
        }
        return total;
    }

    // Scale notes in a piece of text: (ratio, index, length). Ratios outside 1 to 20,000 are ignored.
    public static List<(decimal Ratio, int Index, int Length)> Notes(string text)
    {
        var s = Normal(text);
        var found = new List<(decimal, int, int)>();
        foreach (Match m in Imperial.Matches(s))
        {
            decimal paper = Number(m.Groups["p"].Value);
            decimal real = Number(m.Groups["ft"].Value) * 12 + (m.Groups["in"].Success ? Number(m.Groups["in"].Value) : 0);
            if (m.Groups["in"].Success && Number(m.Groups["in"].Value) >= 12) continue;
            if (paper <= 0 || real <= 0) continue;
            decimal ratio = decimal.Round(real / paper, 4);
            if (ratio is >= 1 and <= 20000) found.Add((ratio, m.Index, m.Length));
        }
        foreach (Match m in Metric.Matches(s))
        {
            if (!int.TryParse(m.Groups["n"].Value, out int n)) continue;
            if (!m.Groups["s"].Success && !MetricRatios.Contains(n)) continue;
            if (n is >= 1 and <= 20000 && !found.Any(f => m.Index < f.Item2 + f.Item3 && f.Item2 < m.Index + m.Length)) found.Add((n, m.Index, m.Length));
        }
        return found.OrderBy(f => f.Item2).ToList();
    }
    public static bool SaysNotToScale(string text) => NotToScale.IsMatch(Normal(text));

    // Feet-and-inch dimension strings such as 12'-6", 12' 6 1/2", 8'-0", 14' or 12 FT. A foot mark (or FT) is required,
    // so plain numbers (room numbers, notes) are not read as dimensions.
    static readonly Regex Dimension = new(@"(?<![\d/.=\w])(?<ft>\d{1,3})(?:\s*'|\s?FT\b\.?)(?:\s*-?\s*(?:(?<in>\d{1,2})(?:\s*(?<vf>[" + Vulgar + @"])|\s+(?<num>\d{1,2})\s*/\s*(?<den>\d{1,2}))?|(?<num>\d{1,2})\s*/\s*(?<den>\d{1,2})|(?<vf>[" + Vulgar + @"]))\s*""|(?![\s-]*\d))", RegexOptions.CultureInvariant);
    static readonly Regex Millimetres = new(@"^\s*(?<mm>\d{3,6})\s*$", RegexOptions.CultureInvariant);
    public static List<(decimal Feet, int Index, int Length)> Dimensions(string text)
    {
        var s = Normal(text).ToCharArray();
        // Blank out scale notes first: the 1'-0" in 1/4" = 1'-0" is not a dimension.
        foreach (var n in Notes(text)) for (int i = n.Index; i < n.Index + n.Length; i++) s[i] = ' ';
        var found = new List<(decimal, int, int)>();
        foreach (Match m in Dimension.Matches(new string(s)))
        {
            decimal feet = int.Parse(m.Groups["ft"].Value);
            decimal inches = m.Groups["in"].Success ? int.Parse(m.Groups["in"].Value) : 0;
            if (inches >= 12) continue;
            if (m.Groups["vf"].Success) inches += VulgarValue(m.Groups["vf"].Value[0]);
            if (m.Groups["num"].Success)
            {
                int num = int.Parse(m.Groups["num"].Value), den = int.Parse(m.Groups["den"].Value);
                if (den is not (2 or 4 or 8 or 16 or 32) || num <= 0 || num >= den) continue;
                inches += (decimal)num / den;
            }
            decimal total = feet + inches / 12;
            if (total >= 1) found.Add((decimal.Round(total, 6), m.Index, m.Length));
        }
        // Metric drawings print dimensions as whole millimetres with nothing else in the text, e.g. 3600.
        var mm = Millimetres.Match(new string(s));
        if (found.Count == 0 && mm.Success && int.TryParse(mm.Groups["mm"].Value, out int value) && value is >= 300 and <= 200000)
            found.Add((decimal.Round(value / 304.8m, 6), mm.Groups["mm"].Index, mm.Groups["mm"].Length));
        return found;
    }
}

public static class ScaleFinder
{
    // Ratios within 1% are taken as the same scale.
    const double Agreement = 0.01;
    static bool Same(decimal a, decimal b) => a > 0 && b > 0 && Math.Abs((double)(a / b) - 1) <= Agreement;
    // Within 3%: drafting and rounding, not a resized print (half size is 50% off, 11×17 from 24×36 about 29%).
    static bool Close(decimal a, decimal b) => a > 0 && b > 0 && Math.Abs((double)(a / b) - 1) <= 0.03;

    public static List<ScaleNote> Notes(PageContent page)
    {
        var list = new List<ScaleNote>();
        foreach (var run in page.Text)
            foreach (var (ratio, index, length) in ScaleText.Notes(run.Text))
                list.Add(new(run.Text.Substring(index, length).Trim(), ratio, run.Box(index, length).Centre));
        return list;
    }

    // Each dimension string is paired with the line it labels: a straight segment parallel to the
    // text, just beside it, running past the text (or broken around it), with a tick, arrow or
    // extension line at each end. The printed length divided by the measured paper length gives a scale.
    public static List<DimensionMatch> Dimensions(PageContent page)
    {
        var list = new List<DimensionMatch>();
        if (page.Lines.Count == 0 || page.PaperWidthInches <= 0) return list;
        double inchesPerUnit = (double)page.PaperWidthInches / 1000;
        foreach (var run in page.Text)
            foreach (var (feet, index, length) in ScaleText.Dimensions(run.Text))
            {
                var (c, h, len, ux, uy) = run.Box(index, length);
                if (h <= 0 || len <= 0) continue;
                if (Line(page.Lines, c, h, len, ux, uy) is not (Pt a, Pt b)) continue;
                double paper = a.Distance(b) * inchesPerUnit;
                if (paper <= 0) continue;
                decimal ratio = decimal.Round((decimal)((double)feet * 12 / paper), 4);
                if (ratio is >= 1 and <= 20000)
                    list.Add(new(run.Text.Substring(index, length).Trim(), feet, a, b, ratio));
            }
        return list;
    }

    static (Pt, Pt)? Line(Linework lines, Pt c, double h, double len, double ux, double uy)
    {
        double nx = -uy, ny = ux;
        var near = lines.Near(c, len / 2 + 3 * h);
        var parallel = new List<(int S, double Off, double Lo, double Hi)>();
        foreach (var s in near)
        {
            if ((lines.Kind(s) & Linework.Curve) != 0) continue;
            var (a, b) = lines[s];
            double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
            if (l <= 0 || Math.Abs(dx * uy - dy * ux) > 0.01 * l) continue; // not parallel within about 0.6°
            double off = (a.X - c.X) * nx + (a.Y - c.Y) * ny;
            if (Math.Abs(off) > 2.5 * h) continue;
            double ta = (a.X - c.X) * ux + (a.Y - c.Y) * uy, tb = (b.X - c.X) * ux + (b.Y - c.Y) * uy;
            parallel.Add((s, off, Math.Min(ta, tb), Math.Max(ta, tb)));
        }
        (double Off, double Lo, double Hi)? best = null;
        void Consider(double off, double lo, double hi)
        {
            if (hi - lo < 0.5 * len) return;
            if (best == null || Math.Abs(off) < Math.Abs(best.Value.Off) - 1e-9) best = (off, lo, hi);
        }
        // A single line running under (or over) the whole text.
        foreach (var p in parallel)
            if (p.Lo <= -len / 2 + 1e-9 && p.Hi >= len / 2 - 1e-9) Consider(p.Off, p.Lo, p.Hi); // beside the text, or under it when the text sits on a white patch
        // A line broken around the text: the nearest piece on each side, on the same line.
        foreach (var left in parallel.Where(p => p.Hi <= 0))
        {
            var right = parallel.Where(p => p.Lo >= 0 && Math.Abs(p.Off - left.Off) <= 0.1 * h).OrderBy(p => p.Lo).FirstOrDefault();
            if (right.S == left.S || right == default) continue;
            if (parallel.Any(p => p.Hi <= 0 && p.Hi > left.Hi && Math.Abs(p.Off - left.Off) <= 0.1 * h)) continue;
            double gap = right.Lo - left.Hi;
            if (gap < 0.6 * len || gap > len + 4 * h) continue;
            // Here the text is inside the gap, so it is on the line itself: allow a zero offset.
            if (best == null || Math.Abs(left.Off) < Math.Abs(best.Value.Off) - 1e-9) best = (left.Off, left.Lo, right.Hi);
        }
        if (best is not var (o, lo2, hi2)) return null;
        // The measured length runs between the extension lines (or ticks, or arrow tips) nearest each
        // end. Many drawings run the dimension line a little past its extension lines.
        Pt origin = new(c.X + nx * o, c.Y + ny * o);
        double reach = Math.Min(4 * h, (hi2 - lo2) / 3);
        if (Stop(lines, origin, ux, uy, lo2, lo2 + reach, h, true) is not double from) return null;
        if (Stop(lines, origin, ux, uy, hi2 - reach, hi2, h, false) is not double to) return null;
        if (to - from < 0.5 * len) return null;
        return (new(origin.X + ux * from, origin.Y + uy * from), new(origin.X + ux * to, origin.Y + uy * to));
    }
    // Where a line that is not parallel (extension line, tick or arrow) meets the dimension line
    // between positions lo and hi along it: the one nearest the outer end, or null if none.
    static double? Stop(Linework lines, Pt origin, double ux, double uy, double lo, double hi, double h, bool left)
    {
        double slack = 0.3 * h;
        Pt mid = new(origin.X + ux * (lo + hi) / 2, origin.Y + uy * (lo + hi) / 2);
        double? found = null;
        foreach (var s in lines.Near(mid, (hi - lo) / 2 + slack))
        {
            var (a, b) = lines[s];
            double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
            if (l <= 0) continue;
            double cross = dx * uy - dy * ux;
            if (Math.Abs(cross) <= 0.2 * l) continue; // parallel or nearly so
            // Solve origin + u t = a + d k.
            double ax = a.X - origin.X, ay = a.Y - origin.Y;
            double k = (ax * uy - ay * ux) / -cross, t = ax * ux + ay * uy + k * (dx * ux + dy * uy);
            if (k < -slack / l || k > 1 + slack / l || t < lo - slack || t > hi + slack) continue;
            if (found == null || (left ? t < found : t > found)) found = t;
        }
        return found;
    }

    // Groups the measured ratios; returns the largest group and the size of the runner-up.
    public static (int Count, decimal Ratio, int Second, List<DimensionMatch> Members) Consensus(IReadOnlyList<DimensionMatch> dims)
    {
        var groups = new List<List<DimensionMatch>>();
        foreach (var d in dims.OrderBy(d => d.Ratio))
        {
            if (groups.Count > 0 && Same(groups[^1][0].Ratio, d.Ratio)) groups[^1].Add(d);
            else groups.Add([d]);
        }
        var ordered = groups.OrderByDescending(g => g.Count).ToList();
        if (ordered.Count == 0) return (0, 0, 0, []);
        var top = ordered[0];
        var sorted = top.Select(m => m.Ratio).OrderBy(r => r).ToList();
        return (top.Count, sorted[sorted.Count / 2], ordered.Count > 1 ? ordered[1].Count : 0, top);
    }

    public static ScaleProposal Propose(PageContent page)
    {
        var notes = Notes(page);
        var dims = Dimensions(page);
        bool nts = page.Text.Any(t => ScaleText.SaysNotToScale(t.Text));
        var reasons = new List<string>();
        var distinct = notes.GroupBy(n => n.Ratio).OrderByDescending(g => g.Count()).ThenByDescending(g => dims.Count(d => Same(d.Ratio, g.Key))).ToList();
        var (count, measured, second, members) = Consensus(dims);
        bool consensus = count >= 3 && count >= 2 * second;
        int Support(decimal ratio) => dims.Count(d => Same(d.Ratio, ratio));
        string Plural(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";
        string NotesText() => string.Join(", ", distinct.Select(g => $"{ScalePresets.Describe(g.Key)} ({Plural(g.Count(), "time")})"));

        ScaleProposal Make(decimal ratio, Confidence confidence) =>
            new(ScalePresets.Calibration(ratio, page.PaperWidthInches), ScalePresets.Describe(ratio), confidence, reasons, notes, dims, Support(ratio), nts);
        ScaleProposal Measured(Confidence confidence)
        {
            // No standard scale fits: calibrate on the dimension closest to the group's middle.
            var d = members.OrderBy(m => Math.Abs(m.Ratio - measured)).First();
            Calibration c = new(d.A, d.B, d.Feet);
            return new(c, $"measured: about 1:{measured:0.#} ({d.Text} dimension)", confidence, reasons, notes, dims, count, nts);
        }
        decimal? Standard(decimal ratio) =>
            notes.Select(n => n.Ratio).Concat(ScalePresets.All.Select(p => p.Ratio)).Concat(ScaleText.MetricRatios.Select(r => (decimal)r)).Where(r => Same(r, ratio)).OrderBy(r => Math.Abs(r - ratio)).Cast<decimal?>().FirstOrDefault();

        if (consensus)
        {
            reasons.Add($"{count} of {Plural(dims.Count, "dimension string")} matched to dimension lines measure the same scale.");
            var note = distinct.FirstOrDefault(g => Same(g.Key, measured));
            if (note != null)
            {
                reasons.Insert(0, $"Scale note on the page: {NotesText()}.");
                if (distinct.Count > 1) reasons.Add("The page shows more than one scale. Details at another scale need a Scale area.");
                return Make(note.Key, distinct.Count == 1 ? Confidence.High : Confidence.Medium);
            }
            var close = distinct.FirstOrDefault(g => Close(g.Key, measured));
            if (close != null)
            {
                reasons.Insert(0, $"Scale note on the page: {NotesText()}.");
                reasons.Add($"The dimensions measure about 1:{measured:0.#}, {100 * Math.Abs((double)(measured / close.Key) - 1):0.#}% off the note: closer than a resized print, " +
                            "so the note is proposed. Use Check scale on a long dimension before relying on this page.");
                return Make(close.Key, Confidence.Medium);
            }
            if (distinct.Count > 0)
            {
                var n = distinct[0].Key;
                reasons.Insert(0, $"The printed note says {NotesText()}, but the dimensions measure about 1:{measured:0.#} " +
                                  $"({(double)(n / measured):0.##} × the note). The PDF may be reduced or enlarged from its printed size; the measured scale is proposed.");
            }
            else reasons.Insert(0, "No scale note was found on this page.");
            if (Standard(measured) is decimal std) return Make(std, distinct.Count == 0 && count >= 5 ? Confidence.High : Confidence.Medium);
            // A scale no drawing standard uses needs stronger evidence: a clear majority of what was matched.
            if (count >= 5 && count >= 3 * second && count * 10 >= 4 * dims.Count)
            {
                reasons.Add("No standard scale matches within 1%, so the scale is calibrated on one of the dimensions.");
                return Measured(Confidence.Medium);
            }
            reasons.Clear();
            reasons.Add($"{Plural(dims.Count, "dimension")} matched, but the largest group ({count}, about 1:{measured:0.#}) is not a standard scale and is not a clear majority. Calibrate with two clicks.");
            return new(null, "no proposal", Confidence.Low, reasons, notes, dims, 0, nts);
        }
        if (distinct.Count == 1)
        {
            var r = distinct[0].Key;
            int support = Support(r);
            reasons.Add($"Scale note on the page: {NotesText()}.");
            reasons.Add(support > 0
                ? $"{Plural(support, "dimension")} of {dims.Count} matched {(support == 1 ? "agrees" : "agree")}, too few to confirm it."
                : dims.Count > 0 ? $"None of the {Plural(dims.Count, "dimension")} matched agree, so check this scale before relying on it." : "No dimension lines could be matched to confirm it.");
            return Make(r, Confidence.Medium);
        }
        if (distinct.Count > 1)
        {
            var r = distinct[0].Key;
            reasons.Add($"Several scale notes on the page: {NotesText()}. The most frequent is proposed.");
            reasons.Add("Details drawn at the other scales need a Scale area each.");
            return Make(r, Confidence.Low);
        }
        if (nts) reasons.Add("The page is marked NOT TO SCALE.");
        if (page.LooksScanned) reasons.Add("The page has no readable text or lines. It looks like a scan, so calibrate with two clicks on a known dimension.");
        else if (page.Text.Count == 0) reasons.Add("The page has lines but no readable text (the text may be drawn as shapes). Calibrate with two clicks.");
        else reasons.Add(dims.Count > 0
            ? $"{Plural(dims.Count, "dimension")} matched but they do not agree on one scale. Calibrate with two clicks."
            : "No scale note or dimension string was found. Calibrate with two clicks or choose a Scale preset.");
        return new(null, "no proposal", Confidence.Low, reasons, notes, dims, 0, nts);
    }
}
