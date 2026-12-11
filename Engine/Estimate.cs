namespace Drywall;

public static class Rules
{
    public static void Require(bool ok, string message)
    {
        if (!ok) throw new ArgumentException(message);
    }
    public static void Rate(decimal? value, string label) =>
        Require(value is null or >= 0 and <= 1000000, label + " must be between 0 and 1,000,000.");
}
public record Opening(decimal Width, decimal Height, int Count);
public record Trace(Guid Id, int Page, bool Ceiling, Pt[] Points, decimal Height, int Sides, Opening[] Openings)
{
    public Measure Quantify(Calibration scale)
    {
        var qty = Geometry.Measure(Points, Ceiling, scale);
        if (Ceiling)
        {
            Rules.Require(Openings.Length == 0, "Attach openings to a wall.");
            return new(0, 0, 0, qty);
        }
        Rules.Require(Height is > 0 and <= 500 && Sides is 1 or 2, "Set the wall height and choose one or two faces.");
        decimal gross = qty * Height * Sides, deduction = 0;
        foreach (var o in Openings)
        {
            Rules.Require(o.Width > 0 && o.Width <= qty && o.Height > 0 && o.Height <= Height && o.Count is > 0 and <= 10000,
                "Check opening width, height and count against this wall run.");
            deduction += o.Width * o.Height * o.Count * Sides;
        }
        Rules.Require(deduction <= gross, "Openings exceed the wall area.");
        return new(qty, gross, deduction, 0);
    }
    // A wall whose last point repeats its first is a closed room. The repeat is
    // one corner stored twice, so both copies always move together.
    public bool Closed => !Ceiling && Points.Length > 2 && Points[0] == Points[^1];
    // Index of the corner nearest to the click, within tolerance (drawing units), or null.
    public int? NearestPoint(Pt click, double tolerance)
    {
        int? best = null;
        double nearest = tolerance;
        int last = Closed ? Points.Length - 1 : Points.Length;
        for (int i = 0; i < last; i++)
        {
            double d = Points[i].Distance(click);
            if (d >= nearest) continue;
            nearest = d; best = i;
        }
        return best;
    }
    // Returns a copy with one corner moved. Openings, height and faces are kept.
    // Geometry is validated when the project is recalculated.
    public Trace MovePoint(int index, Pt to)
    {
        Rules.Require(index >= 0 && index < Points.Length, "Choose a point on the selected trace.");
        to.Check();
        var points = (Pt[])Points.Clone();
        bool closed = Closed;
        points[index] = to;
        if (closed && index == 0) points[^1] = to;
        if (closed && index == Points.Length - 1) points[0] = to;
        return this with { Points = points };
    }
}
public record Measure(decimal Length, decimal Gross, decimal Deduction, decimal Ceiling)
{
    public decimal Net => Gross - Deduction;
    public decimal Installed => Net + Ceiling;
    public static Measure operator +(Measure a, Measure b) => new(a.Length + b.Length, a.Gross + b.Gross, a.Deduction + b.Deduction, a.Ceiling + b.Ceiling);
}
public enum Pricing { FinishRate, TargetMargin, Markup }
// Production is square feet finished per person per week. Blank means unknown:
// the schedule is then not estimated. Weeks = installed area / (crew × rate).
public record Profile(int Crew = 2, decimal? LowPerPerson = null, decimal? HighPerPerson = null, decimal FinishRate = 0.85m);
public record Terms(decimal Width = 4, decimal Length = 8, decimal Waste = 10,
    decimal? SheetCost = null, decimal? LabourCost = null, decimal Overhead = 0, decimal Profit = 0,
    decimal? Tax = null, Pricing Method = Pricing.FinishRate, bool Supply = false)
{
    public void Validate()
    {
        Rules.Require(Width is >= 1 and <= 20 && Length is >= 1 and <= 50, "Check board size in feet.");
        Rules.Require(Waste is >= 0 and <= 100 && Overhead is >= 0 and <= 1000 && Profit is >= 0 and <= 1000
            && Tax is null or >= 0 and <= 100 && Enum.IsDefined(Method), "Check percentages and pricing method.");
        Rules.Require(Method != Pricing.TargetMargin || Profit < 100, "Target margin must be below 100%.");
        Rules.Require(Method != Pricing.FinishRate || !Supply, "The Level 4 rate excludes all materials.");
        Rules.Rate(LabourCost, "Labour cost"); Rules.Rate(SheetCost, "Board cost");
    }
}
public record Project
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string Customer { get; init; } = "";
    public string Contact { get; init; } = "";
    public string Address { get; init; } = "";
    public string Company { get; init; } = "";
    public string? Drawing { get; init; }
    public int Pages { get; init; }
    public Dictionary<int, Calibration> Scales { get; init; } = new();
    public Trace[] Traces { get; init; } = [];
    public Terms Terms { get; init; } = new();
    public Profile Profile { get; init; } = new();
    public Project Add(Trace t) => this with { Traces = [.. Traces, t] };
    public Project Replace(Trace t)
    {
        Rules.Require(Traces.Any(x => x.Id == t.Id), "That measurement is no longer in the project.");
        return this with { Traces = Traces.Select(x => x.Id == t.Id ? t : x).ToArray() };
    }
    public Project Remove(Guid id)
    {
        Rules.Require(Traces.Any(x => x.Id == id), "That measurement is no longer in the project.");
        return this with { Traces = Traces.Where(x => x.Id != id).ToArray() };
    }
    // Moves one corner of a saved trace and checks the whole project still measures.
    public Project MovePoint(Guid id, int index, Pt to)
    {
        var t = Traces.FirstOrDefault(x => x.Id == id) ?? throw new ArgumentException("That measurement is no longer in the project.");
        var moved = Replace(t.MovePoint(index, to));
        moved.Calculate();
        return moved;
    }
    public Project Calibrate(int page, Calibration scale) => this with { Scales = new(Scales) { [page] = scale } };
    public Estimate Calculate()
    {
        Rules.Require(Id != Guid.Empty && !string.IsNullOrWhiteSpace(Name), "Enter the project name.");
        Rules.Require(Pages >= 0 && (Pages == 0) == (Drawing == null), "Check the drawing page count.");
        foreach (var (page, scale) in Scales)
        {
            Rules.Require(page >= 1 && page <= Pages, "Invalid calibration page.");
            _ = scale.Factor;
        }
        Measure total = new(0, 0, 0, 0);
        HashSet<Guid> seen = new();
        HashSet<string> shapes = new();
        foreach (var t in Traces)
        {
            Rules.Require(t.Id != Guid.Empty && seen.Add(t.Id), "Repeated measurement ID.");
            Rules.Require(Scales.ContainsKey(t.Page), "Calibrate this page first.");
            var q = t.Quantify(Scales[t.Page]);
            // Canonical undirected edges catch reversed and rotated copies.
            var edges = t.Points.Zip(t.Points.Skip(1).Concat(t.Ceiling ? t.Points.Take(1) : []),
                (a, b) => string.Join("/", new[] { a.ToString(), b.ToString() }.Order(StringComparer.Ordinal)));
            Rules.Require(shapes.Add($"{t.Page}|{t.Ceiling}|" + string.Join("|", edges.Order(StringComparer.Ordinal))), "This exact trace is already on this page.");
            total += q;
        }
        return Estimate.For(total, Terms, Profile);
    }
}
public record Estimate(Measure Area, decimal Sheets, decimal Purchase, decimal FinishSale, decimal? Labour, decimal? Boards,
    decimal? Direct, decimal? Overhead, decimal? Cost, decimal? Subtotal, decimal? Tax, decimal? Total, decimal? FastWeeks, decimal? SlowWeeks)
{
    public decimal? Profit => Subtotal - Cost;
    public decimal? Margin => Subtotal > 0 ? 100 * Profit / Subtotal : null;
    public decimal? Markup => Cost > 0 ? 100 * Profit / Cost : null;
    public static decimal Money(decimal x) => decimal.Round(x, 2, MidpointRounding.AwayFromZero);
    static decimal? Maybe(decimal? x) => x.HasValue ? Money(x.Value) : null;
    public static Estimate For(Measure area, Terms t, Profile p)
    {
        t.Validate();
        Rules.Require(p.Crew is > 0 and <= 1000, "Crew size must be a whole number from 1 to 1,000.");
        Rules.Require(p.LowPerPerson.HasValue == p.HighPerPerson.HasValue, "Enter both low and high production, or leave both blank.");
        Rules.Require(p.LowPerPerson is null || p.LowPerPerson > 0 && p.HighPerPerson >= p.LowPerPerson && p.HighPerPerson <= 1000000,
            "Production must be positive, with high at least equal to low.");
        Rules.Rate(p.FinishRate, "Selling rate");
        decimal a = area.Installed, size = t.Width * t.Length;
        Rules.Require(a >= 0 && area.Net >= 0 && area.Ceiling >= 0, "Check measured area.");
        var sheets = decimal.Ceiling(a * (1 + t.Waste / 100) / size);
        var rate = Money(p.FinishRate * a);
        var labour = Maybe(t.LabourCost * a);
        var boards = Maybe(t.SheetCost * sheets);
        var direct = labour + (t.Supply ? boards : 0m);
        var oh = Maybe(direct * t.Overhead / 100);
        var cost = direct + oh;
        var sale = t.Method switch
        {
            Pricing.FinishRate => rate,
            Pricing.TargetMargin => Maybe(cost / (1 - t.Profit / 100)),
            _ => Maybe(cost * (1 + t.Profit / 100))
        };
        var tax = Maybe(sale * t.Tax / 100);
        return new(area, sheets, size * sheets, rate, labour, boards, direct, oh, cost, sale, tax, sale + tax,
            a / (p.Crew * p.HighPerPerson), a / (p.Crew * p.LowPerPerson));
    }
}
