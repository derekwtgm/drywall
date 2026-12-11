namespace Drywall;

// Vector linework read from a PDF page, in drawing units (1,000 across the page width,
// y downwards). Used to snap clicks to line ends and corners, and to find dimension lines.
public enum SnapKind { End, Corner }
public readonly record struct Snap(Pt At, SnapKind Kind);

public sealed class Linework
{
    // Four numbers per segment: x1, y1, x2, y2.
    readonly float[] xy;
    // Per segment: bit 0 = the start is a real end, bit 1 = the end is a real end,
    // bit 2 = piece of a curve (ends only at the curve's own ends; no corners).
    readonly byte[] flags;
    public const byte StartEnd = 1, FinishEnd = 2, Curve = 4, Line = StartEnd | FinishEnd;
    public int Count { get; }
    public double Height { get; }
    // True when the page held more segments than Linework keeps.
    public bool Truncated { get; }
    public const int MaxSegments = 3_000_000;
    const double Cell = 8;
    readonly int cols, rows;
    readonly int[] start, items;

    public Linework(float[] xy, byte[] flags, double height, bool truncated = false)
    {
        Rules.Require(xy.Length % 4 == 0 && xy.Length / 4 == flags.Length, "Linework arrays do not match.");
        Rules.Require(height is > 0 and <= 100000, "Invalid page height.");
        this.xy = xy; this.flags = flags; Count = flags.Length; Height = height; Truncated = truncated;
        cols = (int)Math.Ceiling(1000 / Cell) + 1;
        rows = (int)Math.Min(20000, Math.Ceiling(height / Cell) + 1);
        // Bucket every segment into the grid cells it crosses (compressed lists).
        var count = new int[cols * rows + 1];
        Walk((cell, _) => count[cell]++);
        start = new int[cols * rows + 1];
        for (int i = 0, sum = 0; i < cols * rows; i++) { start[i] = sum; sum += count[i]; start[i + 1] = sum; }
        items = new int[start[cols * rows]];
        var fill = (int[])start.Clone();
        Walk((cell, seg) => items[fill[cell]++] = seg);
    }
    public static readonly Linework Empty = new([], [], 1000);

    public (Pt A, Pt B) this[int i] => (new(xy[4 * i], xy[4 * i + 1]), new(xy[4 * i + 2], xy[4 * i + 3]));
    public byte Kind(int i) => flags[i];

    void Walk(Action<int, int> visit)
    {
        for (int s = 0; s < Count; s++)
        {
            double x1 = xy[4 * s], y1 = xy[4 * s + 1], x2 = xy[4 * s + 2], y2 = xy[4 * s + 3];
            int steps = (int)Math.Ceiling(Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1)) / (Cell / 2)) + 1;
            int last = -1;
            for (int k = 0; k <= steps; k++)
            {
                double t = (double)k / steps;
                int c = CellOf(x1 + (x2 - x1) * t, y1 + (y2 - y1) * t);
                if (c != last) { visit(c, s); last = c; }
            }
        }
    }
    int CellOf(double x, double y)
    {
        int cx = Math.Clamp((int)(x / Cell), 0, cols - 1), cy = Math.Clamp((int)(y / Cell), 0, rows - 1);
        return cy * cols + cx;
    }

    // Segments with any part within radius of p (each listed once).
    public List<int> Near(Pt p, double radius)
    {
        var found = new HashSet<int>();
        int x0 = Math.Clamp((int)((p.X - radius) / Cell) - 1, 0, cols - 1), x1 = Math.Clamp((int)((p.X + radius) / Cell) + 1, 0, cols - 1);
        int y0 = Math.Clamp((int)((p.Y - radius) / Cell) - 1, 0, rows - 1), y1 = Math.Clamp((int)((p.Y + radius) / Cell) + 1, 0, rows - 1);
        for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int c = cy * cols + cx;
                for (int k = start[c]; k < start[c + 1]; k++) found.Add(items[k]);
            }
        var list = new List<int>();
        foreach (var s in found)
        {
            var (a, b) = this[s];
            if (Distance(p, a, b) <= radius) list.Add(s);
        }
        return list;
    }

    public static double Distance(Pt p, Pt a, Pt b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
        double t = len == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len, 0, 1);
        return p.Distance(new(a.X + t * dx, a.Y + t * dy));
    }

    // The nearest line end or corner within tolerance of p, or null. A corner is where two
    // straight lines meet or cross, including lines that stop just short of each other.
    public Snap? Snap(Pt p, double tolerance)
    {
        if (Count == 0 || tolerance <= 0) return null;
        var near = Near(p, tolerance);
        if (near.Count == 0) return null;
        Snap? best = null; double bestDistance = double.MaxValue;
        void Offer(Pt q, SnapKind kind)
        {
            if (q.X < 0 || q.X > 1000 || q.Y < 0 || q.Y > Height) return;
            double d = p.Distance(q);
            if (d > tolerance) return;
            // Prefer a real line end over a corner at (almost) the same spot.
            double score = d + (kind == SnapKind.Corner ? 1e-6 : 0);
            if (score < bestDistance) { bestDistance = score; best = new(q, kind); }
        }
        foreach (var s in near)
        {
            var (a, b) = this[s];
            if ((flags[s] & StartEnd) != 0) Offer(a, SnapKind.End);
            if ((flags[s] & FinishEnd) != 0) Offer(b, SnapKind.End);
        }
        // Corners: only among the straight lines closest to the click, to keep this fast on dense hatching.
        var lines = near.Where(s => (flags[s] & Curve) == 0)
                        .OrderBy(s => { var (a, b) = this[s]; return Distance(p, a, b); }).Take(60).ToList();
        for (int i = 0; i < lines.Count; i++)
            for (int j = i + 1; j < lines.Count; j++)
                if (Cross(lines[i], lines[j], tolerance) is Pt q) Offer(q, SnapKind.Corner);
        return best;
    }

    // Where two straight segments (or their short extensions, up to `slack`) meet.
    Pt? Cross(int s, int t, double slack)
    {
        var (a, b) = this[s]; var (c, d) = this[t];
        double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
        double den = rx * sy - ry * sx;
        double lr = Math.Sqrt(rx * rx + ry * ry), ls = Math.Sqrt(sx * sx + sy * sy);
        if (lr == 0 || ls == 0 || Math.Abs(den) < 1e-9 * lr * ls || Math.Abs(den) / (lr * ls) < 0.02) return null; // parallel (within about 1°)
        double t1 = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / den, t2 = ((c.X - a.X) * ry - (c.Y - a.Y) * rx) / den;
        double e1 = slack / lr, e2 = slack / ls;
        if (t1 < -e1 || t1 > 1 + e1 || t2 < -e2 || t2 > 1 + e2) return null;
        return new(a.X + t1 * rx, a.Y + t1 * ry);
    }
}

// Text read from a PDF page: one character with its box in drawing units.
// The origin is the point on the text baseline where the character starts; it gives the text direction.
public readonly record struct Glyph(char Char, float Left, float Top, float Right, float Bottom, float OriginX = float.NaN, float OriginY = float.NaN)
{
    public bool HasOrigin => !float.IsNaN(OriginX) && !float.IsNaN(OriginY);
    public bool HasBox => Right > Left || Bottom > Top;
    public Pt Centre => new((Left + Right) / 2.0, (Top + Bottom) / 2.0);
    public double Size => Math.Max(Right - Left, Bottom - Top);
}

// A run of characters on one line, as PDFium reports them in reading order.
public sealed record TextRun(string Text, Glyph[] Glyphs)
{
    // Box around characters [from, from + length).
    public (Pt Centre, double Height, double Length, double Ux, double Uy) Box(int from, int length)
    {
        var g = Glyphs.Skip(from).Take(length).Where(x => x.HasBox).ToList();
        Rules.Require(g.Count > 0, "Text has no position.");
        double l = g.Min(x => x.Left), r = g.Max(x => x.Right), t = g.Min(x => x.Top), b = g.Max(x => x.Bottom);
        // Direction along the baseline from the first to the last character origin (box centres
        // when origins are missing: less exact, as ' and " sit higher than digits).
        // A single character is taken as horizontal.
        double ux = 1, uy = 0;
        if (g.Count >= 2)
        {
            var (p, q) = g[0].HasOrigin && g[^1].HasOrigin
                ? (new Pt(g[0].OriginX, g[0].OriginY), new Pt(g[^1].OriginX, g[^1].OriginY)) : (g[0].Centre, g[^1].Centre);
            double len = p.Distance(q);
            if (len > 0) { ux = (q.X - p.X) / len; uy = (q.Y - p.Y) / len; }
        }
        // Height across the text direction, length along it.
        double w = r - l, h = b - t;
        double across = Math.Abs(uy) > Math.Abs(ux) ? w : h;
        double along = Math.Abs(uy) > Math.Abs(ux) ? h : w;
        if (Math.Abs(ux) > 0.2 && Math.Abs(uy) > 0.2) { across = g.Average(x => Math.Min(x.Right - x.Left, x.Bottom - x.Top)); along = g[0].Centre.Distance(g[^1].Centre) + across; }
        return (new((l + r) / 2, (t + b) / 2), across, along, ux, uy);
    }

    // Splits a page's characters into runs at line breaks and at large jumps between characters.
    public static List<TextRun> Group(IReadOnlyList<Glyph> glyphs)
    {
        var runs = new List<TextRun>();
        var cur = new List<Glyph>();
        Glyph? last = null;
        void Flush()
        {
            while (cur.Count > 0 && char.IsWhiteSpace(cur[^1].Char)) cur.RemoveAt(cur.Count - 1);
            if (cur.Count > 0 && cur.Any(g => g.HasBox)) runs.Add(new(new string(cur.Select(g => g.Char).ToArray()), cur.ToArray()));
            cur = []; last = null;
        }
        foreach (var g in glyphs)
        {
            if (g.Char is '\r' or '\n' or '\u0002' or '\0') { Flush(); continue; }
            if (g.HasBox && last is Glyph prev && prev.HasBox)
            {
                double size = Math.Max(prev.Size, g.Size);
                if (prev.Centre.Distance(g.Centre) > 3 * Math.Max(size, 0.01)) Flush();
            }
            if (cur.Count == 0 && char.IsWhiteSpace(g.Char)) continue;
            cur.Add(g);
            if (g.HasBox) last = g;
        }
        Flush();
        return runs;
    }
}

// What a page offers for automatic help: its lines, its text and its printed size.
public sealed record PageContent(Linework Lines, IReadOnlyList<TextRun> Text, decimal PaperWidthInches, double Height)
{
    public bool LooksScanned => Lines.Count < 20 && Text.Count == 0;
}
