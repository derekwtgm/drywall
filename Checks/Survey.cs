using System.Diagnostics;
namespace Drywall;

// dotnet Checks.dll --survey [--overlay folder] file.pdf ...
// Reports, page by page, what the app can read from real drawings: vector lines, text,
// scale notes, matched dimension strings and the scale it would propose. The drawings
// themselves are not part of the repository; this mode only reads the files given.
static class Survey
{
    public static async Task Run(string[] args)
    {
        string? overlay = null;
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--overlay" && i + 1 < args.Length) overlay = args[++i];
            else files.Add(args[i]);
        foreach (var file in files)
        {
            using var doc = await Blueprint.Open(s => { using var f = File.OpenRead(file); f.CopyTo(s); });
            Console.WriteLine($"### {Path.GetFileName(file)}   pages={doc.Count}");
            for (int page = 1; page <= doc.Count; page++)
            {
                var clock = Stopwatch.StartNew();
                var c = doc.ContentOf(page);
                long read = clock.ElapsedMilliseconds;
                var proposal = ScaleFinder.Propose(c);
                long total = clock.ElapsedMilliseconds;
                var (w, h) = doc.PageInches(page);
                int curves = Enumerable.Range(0, c.Lines.Count).Count(i => (c.Lines.Kind(i) & Linework.Curve) != 0);
                var notes = string.Join(" | ", proposal.Notes.GroupBy(n => n.Ratio).Select(g => $"{ScalePresets.Describe(g.Key)}×{g.Count()}"));
                var (count, ratio, second, _) = ScaleFinder.Consensus(proposal.Dimensions);
                Console.WriteLine($"  p{page}: {w:0.#}x{h:0.#}in  lines={c.Lines.Count - curves} curvepieces={curves}{(c.Lines.Truncated ? " TRUNCATED" : "")} runs={c.Text.Count}" +
                                  $"{(c.LooksScanned ? " SCAN?" : "")}  notes=[{notes}]  dims={proposal.Dimensions.Count} top={count}@1:{ratio:0.##} next={second}" +
                                  $"  => {proposal.Label} ({proposal.Confidence})  read {read} ms, total {total} ms");
                if (overlay != null) await Overlay(doc, page, c, proposal, Path.Combine(overlay, $"{Path.GetFileNameWithoutExtension(file)}-p{page}.bmp"));
            }
        }
    }

    // Draws the extracted lines (red) and matched dimension lines (green) over the rendered page,
    // to check by eye that the lines sit exactly on the drawing.
    static async Task Overlay(Blueprint doc, int page, PageContent c, ScaleProposal p, string path)
    {
        var r = await doc.Render(page);
        double k = r.Width / 1000.0;
        void Line(Pt a, Pt b, byte red, byte green)
        {
            int steps = (int)Math.Ceiling(a.Distance(b) * k) + 1;
            for (int i = 0; i <= steps; i++)
            {
                int x = (int)(k * (a.X + (b.X - a.X) * i / steps)), y = (int)(k * (a.Y + (b.Y - a.Y) * i / steps));
                if (x < 0 || y < 0 || x >= r.Width || y >= r.Height) continue;
                int o = 4 * (y * r.Width + x);
                r.Pixels[o] = 0; r.Pixels[o + 1] = green; r.Pixels[o + 2] = red;
            }
        }
        for (int i = 0; i < c.Lines.Count; i++) { var (a, b) = c.Lines[i]; Line(a, b, 255, 0); }
        foreach (var d in p.Dimensions)
            for (int t = -2; t <= 2; t++) Line(d.A with { Y = d.A.Y + t / k }, d.B with { Y = d.B.Y + t / k }, 0, 200);
        using var f = File.Create(path);
        using var bw = new BinaryWriter(f);
        int size = r.Width * r.Height * 4;
        bw.Write((byte)'B'); bw.Write((byte)'M'); bw.Write(54 + size); bw.Write(0); bw.Write(54);
        bw.Write(40); bw.Write(r.Width); bw.Write(-r.Height); bw.Write((short)1); bw.Write((short)32); bw.Write(0); bw.Write(size);
        bw.Write(2835); bw.Write(2835); bw.Write(0); bw.Write(0);
        bw.Write(r.Pixels);
    }
}
