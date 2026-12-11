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
// A measured wall run or ceiling on one page of one drawing. Review is set when the
// drawing was replaced by a revision and the trace has not been re-checked yet.
public record Trace(Guid Id, int Page, bool Ceiling, Pt[] Points, decimal Height, int Sides, Opening[] Openings,
    Guid Drawing = default, bool Review = false)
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
// One imported PDF. A replaced drawing stays stored as Superseded so the earlier
// revision can still be viewed; its takeoff moves to the new revision.
public record DrawingFile(Guid Id, string Name, int Pages, int Revision = 1, Guid? Replaces = null, bool Superseded = false);

// A scale for a whole page (From and To null) or for a rectangular area of it,
// such as a detail drawn at a different scale. A measurement uses the area it lies
// completely inside, otherwise the page scale.
public record Scale(Guid Id, Guid Drawing, int Page, string Name, Calibration Calibration, Pt? From = null, Pt? To = null, bool Review = false)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool WholePage => From is null;
    public bool Contains(Pt p) => From is Pt a && To is Pt b
        && p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y);
    public bool Overlaps(Scale o) => From is Pt a && To is Pt b && o.From is Pt c && o.To is Pt d
        && Math.Min(a.X, b.X) < Math.Max(c.X, d.X) && Math.Min(c.X, d.X) < Math.Max(a.X, b.X)
        && Math.Min(a.Y, b.Y) < Math.Max(c.Y, d.Y) && Math.Min(c.Y, d.Y) < Math.Max(a.Y, b.Y);
}

public record Project
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string Customer { get; init; } = "";
    public string Contact { get; init; } = "";
    public string Address { get; init; } = "";
    public string Company { get; init; } = "";
    public UnitSystem Units { get; init; } = UnitSystem.Imperial;
    public DrawingFile[] Drawings { get; init; } = [];
    public Scale[] Scales { get; init; } = [];
    public Trace[] Traces { get; init; } = [];
    public Terms Terms { get; init; } = new();
    public Profile Profile { get; init; } = new();

    public DrawingFile? FindDrawing(Guid id) => Drawings.FirstOrDefault(d => d.Id == id);
    public IEnumerable<DrawingFile> Live => Drawings.Where(d => !d.Superseded);
    public Scale? PageScale(Guid drawing, int page) => Scales.FirstOrDefault(s => s.Drawing == drawing && s.Page == page && s.WholePage);
    public IEnumerable<Scale> Areas(Guid drawing, int page) => Scales.Where(s => s.Drawing == drawing && s.Page == page && !s.WholePage);
    public IEnumerable<Trace> On(Guid drawing, int page) => Traces.Where(t => t.Drawing == drawing && t.Page == page);
    public int NeedsReview => Traces.Count(t => t.Review) + Scales.Count(s => s.Review);

    // The scale for a set of points: the one area that contains them all, otherwise
    // the page scale. Points split across an area edge are refused, never guessed.
    public Scale ScaleFor(Guid drawing, int page, IReadOnlyCollection<Pt> points)
    {
        foreach (var area in Areas(drawing, page))
        {
            int inside = points.Count(area.Contains);
            if (inside == points.Count) return area;
            Rules.Require(inside == 0, $"This trace crosses the edge of the scale area \"{area.Name}\". Keep each trace inside one scale area or outside all of them.");
        }
        return PageScale(drawing, page) ?? throw new ArgumentException(Areas(drawing, page).Any()
            ? "This part of the page has no scale. Calibrate the page, or trace inside a scale area."
            : "Calibrate this page first.");
    }
    public Scale ScaleFor(Trace t) => ScaleFor(t.Drawing, t.Page, t.Points);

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

    // Sets the whole-page scale, keeping its identity if the page already had one.
    public Project Calibrate(Guid drawing, int page, Calibration scale)
    {
        _ = scale.Factor;
        var old = PageScale(drawing, page);
        var next = new Scale(old?.Id ?? Guid.NewGuid(), drawing, page, "Page", scale);
        return this with { Scales = old == null ? [.. Scales, next] : Scales.Select(s => s.Id == old.Id ? next : s).ToArray() };
    }
    public Project AddScaleArea(Scale area)
    {
        Rules.Require(!area.WholePage && area.To != null, "Draw the scale area as a rectangle.");
        Rules.Require(!string.IsNullOrWhiteSpace(area.Name), "Name the scale area, e.g. Detail 3.");
        Rules.Require(!Areas(area.Drawing, area.Page).Any(a => a.Overlaps(area)), "Scale areas on a page cannot overlap.");
        var straddles = On(area.Drawing, area.Page).Where(t => t.Points.Any(area.Contains) && !t.Points.All(area.Contains)).ToList();
        Rules.Require(straddles.Count == 0, $"{straddles.Count} existing measurement(s) cross this area's edge. Draw the area around them or move them first.");
        return this with { Scales = [.. Scales, area] };
    }
    public Project Recalibrate(Guid scaleId, Calibration scale)
    {
        _ = scale.Factor;
        Rules.Require(Scales.Any(s => s.Id == scaleId), "That scale is no longer in the project.");
        return this with { Scales = Scales.Select(s => s.Id == scaleId ? s with { Calibration = scale, Review = false } : s).ToArray() };
    }
    // Removing an area would silently re-measure the traces inside it with the page
    // scale, so it is refused while any trace sits inside.
    public Project RemoveScaleArea(Guid scaleId)
    {
        var area = Scales.FirstOrDefault(s => s.Id == scaleId && !s.WholePage) ?? throw new ArgumentException("Select a scale area.");
        int inside = On(area.Drawing, area.Page).Count(t => t.Points.All(area.Contains));
        Rules.Require(inside == 0, $"Remove or move the {inside} measurement(s) inside \"{area.Name}\" first.");
        return this with { Scales = Scales.Where(s => s.Id != scaleId).ToArray() };
    }
    public Project MarkChecked(Guid id)
    {
        Rules.Require(Traces.Any(t => t.Id == id) || Scales.Any(s => s.Id == id), "That item is no longer in the project.");
        return this with
        {
            Traces = Traces.Select(t => t.Id == id ? t with { Review = false } : t).ToArray(),
            Scales = Scales.Select(s => s.Id == id ? s with { Review = false } : s).ToArray()
        };
    }

    public Project AddDrawing(DrawingFile d)
    {
        Rules.Require(d.Id != Guid.Empty && FindDrawing(d.Id) == null && d.Pages > 0, "Invalid drawing.");
        return this with { Drawings = [.. Drawings, d] };
    }
    public Project RemoveDrawing(Guid id)
    {
        Rules.Require(FindDrawing(id) != null, "That drawing is no longer in the project.");
        int used = Traces.Count(t => t.Drawing == id);
        Rules.Require(used == 0, $"Remove the {used} measurement(s) on this drawing first, or replace it with a revision.");
        return this with
        {
            Drawings = Drawings.Where(d => d.Id != id).Select(d => d.Replaces == id ? d with { Replaces = null } : d).ToArray(),
            Scales = Scales.Where(s => s.Drawing != id).ToArray()
        };
    }
    // Moves the takeoff and scales from a drawing to its revision and marks every
    // moved item for re-checking. Preset scales are recalculated for the new paper
    // size. paperWidthInches(page) gives the printed width of each new page.
    public Project ReplaceDrawing(Guid oldId, DrawingFile next, Func<int, decimal> paperWidthInches)
    {
        var old = FindDrawing(oldId) ?? throw new ArgumentException("That drawing is no longer in the project.");
        Rules.Require(!old.Superseded, "Replace the current revision, not an earlier one.");
        Rules.Require(next.Id != Guid.Empty && FindDrawing(next.Id) == null && next.Pages > 0, "Invalid revision.");
        int used = Traces.Where(t => t.Drawing == oldId).Select(t => t.Page)
            .Concat(Scales.Where(s => s.Drawing == oldId).Select(s => s.Page)).DefaultIfEmpty(0).Max();
        Rules.Require(used <= next.Pages, $"The revision has {next.Pages} page(s) but your takeoff uses page {used}. Choose the full revised set.");
        var revision = next with { Revision = old.Revision + 1, Replaces = oldId, Superseded = false };
        return this with
        {
            Drawings = [.. Drawings.Select(d => d.Id == oldId ? d with { Superseded = true } : d), revision],
            Traces = Traces.Select(t => t.Drawing == oldId ? t with { Drawing = revision.Id, Review = true } : t).ToArray(),
            Scales = Scales.Select(s => s.Drawing != oldId ? s : s with
            {
                Drawing = revision.Id, Review = true,
                Calibration = s.Calibration.Ratio is decimal r ? ScalePresets.Calibration(r, paperWidthInches(s.Page)) : s.Calibration
            }).ToArray()
        };
    }

    public Estimate Calculate()
    {
        Rules.Require(Id != Guid.Empty && !string.IsNullOrWhiteSpace(Name), "Enter the project name.");
        Rules.Require(Enum.IsDefined(Units), "Choose imperial or metric units.");
        Rules.Require(Drawings.Select(d => d.Id).Distinct().Count() == Drawings.Length
            && Drawings.All(d => d.Id != Guid.Empty && d.Pages > 0 && d.Revision > 0), "Check the drawing list.");
        HashSet<Guid> scaleIds = new();
        foreach (var s in Scales)
        {
            var d = FindDrawing(s.Drawing);
            Rules.Require(scaleIds.Add(s.Id) && d != null && !d.Superseded && s.Page >= 1 && s.Page <= d.Pages, "Invalid calibration page.");
            _ = s.Calibration.Factor;
            if (!s.WholePage)
            {
                Rules.Require(s.To is Pt b && s.From!.Value.Distance(b) > 0, "Invalid scale area.");
                s.From!.Value.Check(); s.To!.Value.Check();
            }
        }
        foreach (var g in Scales.GroupBy(s => (s.Drawing, s.Page)))
        {
            Rules.Require(g.Count(s => s.WholePage) <= 1, "A page can have only one page scale.");
            var areas = g.Where(s => !s.WholePage).ToList();
            for (int i = 0; i < areas.Count; i++)
                for (int j = i + 1; j < areas.Count; j++)
                    Rules.Require(!areas[i].Overlaps(areas[j]), "Scale areas on a page cannot overlap.");
        }
        Measure total = new(0, 0, 0, 0);
        HashSet<Guid> seen = new();
        HashSet<string> shapes = new();
        foreach (var t in Traces)
        {
            Rules.Require(t.Id != Guid.Empty && seen.Add(t.Id), "Repeated measurement ID.");
            var d = FindDrawing(t.Drawing);
            Rules.Require(d != null && !d.Superseded && t.Page >= 1 && t.Page <= d.Pages, "A measurement refers to a missing drawing page.");
            var q = t.Quantify(ScaleFor(t).Calibration);
            // Canonical undirected edges catch reversed and rotated copies.
            var edges = t.Points.Zip(t.Points.Skip(1).Concat(t.Ceiling ? t.Points.Take(1) : []),
                (a, b) => string.Join("/", new[] { a.ToString(), b.ToString() }.Order(StringComparer.Ordinal)));
            Rules.Require(shapes.Add($"{t.Drawing}|{t.Page}|{t.Ceiling}|" + string.Join("|", edges.Order(StringComparer.Ordinal))), "This exact trace is already on this page.");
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
