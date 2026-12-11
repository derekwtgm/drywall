using Drywall;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Trace = Drywall.Trace;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-CA");
if (args.Length > 0 && args[0] == "--survey") { await Survey.Run(args[1..]); return; }
var clock = Stopwatch.StartNew();
int count = 0;
void Test(string label, bool valid)
{
    if (!valid) throw new Exception("FAIL " + label);
    Console.WriteLine($"PASS  {label}"); count++;
}
void Eq(string label, decimal? actual, decimal expected) => Test($"{label} = {actual:G29}", actual == expected);
void Reject(string label, Action action)
{
    try { action(); } catch (ArgumentException) { Test("Reject " + label, true); return; }
    Test(label, false);
}
Guid D(Project x) => x.Drawings[0].Id;
Calibration S(Project x, int page) => x.PageScale(D(x), page)!.Calibration;
var folder = Path.Combine(Path.GetTempPath(), "dep-tests-" + Guid.NewGuid());
Directory.CreateDirectory(folder);
try
{
    string path = Path.Combine(folder, "test.db"), copy = path + ".backup", pdf = Path.Combine(folder, "Practice.pdf");
    Documents.WriteSample(pdf);
    if (args.Contains("--sample")) File.Copy(pdf, "Samples/Practice.pdf", true);
    var p = Documents.Sample(true);
    var e = p.Calculate();
    Eq("feet per drawing unit", S(p, 1).Factor, .025m);
    Eq("wall perimeter ft", e.Area.Length, 44);
    Eq("gross wall sq ft", e.Area.Gross, 352);
    Eq("door deduction sq ft", e.Area.Deduction, 21);
    Eq("net walls sq ft", e.Area.Net, 331);
    Eq("ceiling sq ft", e.Area.Ceiling, 120);
    Eq("installed sq ft", e.Area.Installed, 451);
    Eq("Level 4 labour sale CAD", e.FinishSale, 383.35m);
    Eq("selling subtotal", e.Subtotal, 383.35m);
    Test("unentered costs stay unknown", e.Labour == null && e.Profit == null && e.Boards == null);
    Test("unset tax blocks total", e.Total == null);
    Eq("4x8 with 10% preliminary", e.Sheets, 16);
    Eq("purchasable area", e.Purchase, 512);
    Eq("4x12 at 0%", (p with { Terms = new(4, 12, 0) }).Calculate().Sheets, 10);
    Eq("exact sheet multiple", Estimate.For(new(0, 0, 0, 96), new(Waste: 0), new()).Sheets, 3);
    var wall = p.Traces[0];
    var two = (wall with { Sides = 2 }).Quantify(S(p, 1));
    Eq("two faces opening", two.Deduction, 42);
    Eq("two faces net", two.Net, 662);
    Eq("wall height", (wall with { Height = 9 }).Quantify(S(p, 1)).Gross, 396);
    Eq("recalibrated ceiling", p.Calibrate(D(p), 2, S(p, 2) with { Feet = 6 }).Calculate().Area.Ceiling, 30);
    Calibration one = new(new(0, 0), new(1, 0), 1);
    Eq("diagonal", Geometry.Measure([new(0, 0), new(3, 4)], false, one), 5);
    Eq("concave polygon", Geometry.Measure([new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2)], true, one), 3);
    Reject("crossing polygon", () => Geometry.Measure([new(0, 0), new(2, 2), new(0, 2), new(2, 0)], true, one));
    Reject("zero calibration", () => { _ = new Calibration(new(), new(), 12).Factor; });
    Reject("missing scale", () => (p with { Scales = [] }).Calculate());
    Reject("reversed duplicate", () => p.Add(wall with { Id = Guid.NewGuid(), Points = wall.Points.Reverse().ToArray() }).Calculate());
    Reject("oversized door", () => (wall with { Openings = [new(3, 9, 1)] }).Quantify(one));
    Reject("excessive area", () => (wall with { Openings = [new(4, 8, 12)] }).Quantify(S(p, 1)));
    Reject("three faces", () => (wall with { Sides = 3 }).Quantify(one));
    Reject("negative price", () => new Terms(SheetCost: -1).Validate());
    Reject("100% margin", () => new Terms(Profit: 100, Method: Pricing.TargetMargin).Validate());
    Reject("rate plus material", () => new Terms(Supply: true).Validate());
    Reject("export without tax", () => Documents.Export(p, path + ".pdf"));
    var t = new Terms(4, 8, 10, 10, .40m, 10, 20, 5, Pricing.TargetMargin, true);
    var q = p with { Terms = t };
    var m = q.Calculate();
    Eq("labour cost", m.Labour, 180.40m);
    Eq("board cost", m.Boards, 160);
    Eq("direct cost", m.Direct, 340.40m);
    Eq("overhead", m.Overhead, 34.04m);
    Eq("cost", m.Cost, 374.44m);
    Eq("target margin sale", m.Subtotal, 468.05m);
    Eq("profit", m.Profit, 93.61m);
    Eq("actual margin", m.Margin, 20);
    Eq("equivalent markup", m.Markup, 25);
    Eq("tax", m.Tax, 23.40m);
    Eq("customer total", m.Total, 491.45m);
    Eq("markup sale", (q with { Terms = t with { Method = Pricing.Markup } }).Calculate().Subtotal, 449.33m);
    Eq("round half up", Estimate.Money(1.005m), 1.01m);
    var store = new Store(path);
    using (var stream = File.OpenRead(pdf)) store.Save(q, (D(q), stream));
    var reopened = new Store(path);
    Test("reopen project and recalculate", reopened.Load(p.Id).Calculate() == m);
    Test("customer index", reopened.List().Single().Customer == p.Customer);
    using var memory = new MemoryStream(); reopened.Extract(p.Id, D(p), memory);
    Test("original PDF identical", File.ReadAllBytes(pdf).SequenceEqual(memory.ToArray()));
    store.Backup(copy);
    store.Save(q with { Name = "Changed" });
    Test("edit persists", store.Load(p.Id).Name == "Changed");
    var rollback = Store.Restore(copy, path);
    Test("restore project", store.Load(p.Id).Name == p.Name);
    Test("pre-restore safety copy", new Store(rollback).Load(q.Id).Name == "Changed");
    Reject("inconsistent save (drawing listed but never stored)", () => store.Save(q with { Name = "Not saved", Drawings = [.. q.Drawings, new(Guid.NewGuid(), "ghost.pdf", 1)] }));
    Test("transaction rolled back", store.Load(p.Id).Name == p.Name);
    var badBackup = path + ".broken";
    File.Copy(copy, badBackup);
    using (var db = new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+badBackup+";Pooling=False"))
    {
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE drawings SET sha='broken'";
        command.ExecuteNonQuery();
    }
    Reject("changed backup drawing", () => Store.Restore(badBackup, path));
    Test("damaged backup leaves projects intact", store.Load(p.Id).Calculate() == m);
    var fixedPrice = p with { Terms = new(SheetCost: 19, LabourCost: .33m, Overhead: 15, Tax: 0) };
    Eq("fixed selling rate unaffected by expense", fixedPrice.Calculate().Subtotal, 383.35m);
    Eq("labour-only excludes boards", fixedPrice.Calculate().Direct, 148.83m);
    Eq("custom 54 inch sheets", (p with { Terms = new(4.5m, 12, 10) }).Calculate().Sheets, 10);
    Eq("custom selling rate", (p with { Profile = new(FinishRate: .90m) }).Calculate().FinishSale, 405.90m);
    Test("missing board price blocks supply sale", (q with { Terms = t with { SheetCost = null } }).Calculate().Total == null);
    Test("missing labour blocks margin sale", (q with { Terms = t with { LabourCost = null } }).Calculate().Total == null);
    var sampleSale = path + ".sample.pdf";
    Documents.Export(fixedPrice, sampleSale);
    if (args.Contains("--sample")) File.Copy(sampleSale, "Samples/Level4-Example.pdf", true);
    var estimate = path + ".pdf";
    Documents.Export(q, estimate);
    Test("PDF output", File.ReadAllBytes(estimate).AsSpan(0, 5).SequenceEqual("%PDF-"u8));
    using (var doc = await Blueprint.Open(s => { using var file = File.OpenRead(pdf); file.CopyTo(s); }))
    {
        Test("PDFium sees two pages", doc.Count == 2);
        var plan = await doc.Render(1);
        var ceiling = await doc.Render(2);
        Test("4:3 aspect ratio", plan.Ratio == 0.75 && ceiling.Ratio == 0.75);
        Test("raster budget", plan.Width * plan.Height <= 14000000 && plan.Width <= 4800 && plan.Height <= 4800);
        bool Dark(Raster r, int x, int y)
        {
            int i = ((int)Math.Round(y * r.Height / 750.0) * r.Width + (int)Math.Round(x * r.Width / 1000.0)) * 4;
            return r.Pixels[i + 2] < 70 && r.Pixels[i + 1] < 160;
        }
        Test("pixel locations of four reference dots", wall.Points.Take(4).All(v => Dark(plan, (int)v.X, (int)v.Y)));
        Test("door gap on floor plan only", !Dark(plan, 490, 580) && Dark(ceiling, 490, 580));
        Test("interior blank", !Dark(plan, 350, 290));
        bool rejected = false;
        try { await doc.Render(3); } catch (ArgumentException) { rejected = true; }
        Test("out of range page blocked", rejected);
    }
    bool corrupt = false;
    try { using var invalid = await Blueprint.Open(s => s.Write("invalid bytes"u8)); }
    catch (ArgumentException) { corrupt = true; }
    Test("corrupt PDF blocked", corrupt);
    using (var bid = await Blueprint.Open(s => { using var file = File.OpenRead(estimate); file.CopyTo(s); }))
    {
        Test("PDF estimate reopens as one page", bid.Count == 1 && (await bid.Render(1)).Height > 0);
    }
    if (args.Contains("--sample")) File.Copy(estimate, "Results/TestEstimate.pdf", true);

    // ───────────── 0.2.1: crew size drives the schedule ─────────────
    Measure room = new(0, 0, 0, 451);
    Test("blank production leaves schedule unknown", e.FastWeeks == null && e.SlowWeeks == null);
    var two2 = Estimate.For(room, new(), new(2, 100, 200));
    Eq("2 people at 200 sq ft/person/week, fast weeks", two2.FastWeeks, 1.1275m);
    Eq("2 people at 100 sq ft/person/week, slow weeks", two2.SlowWeeks, 2.255m);
    var four = Estimate.For(room, new(), new(4, 100, 200));
    Test("doubling the crew halves the weeks", four.FastWeeks * 2 == two2.FastWeeks && four.SlowWeeks * 2 == two2.SlowWeeks);
    Test("crew size does not change the price", four.Subtotal == two2.Subtotal && four.Sheets == two2.Sheets);
    Reject("only one production figure", () => Estimate.For(room, new(), new(2, 100, null)));
    Reject("low production above high", () => Estimate.For(room, new(), new(2, 300, 200)));
    Reject("zero crew", () => Estimate.For(room, new(), new(0, 100, 200)));
    Reject("zero production", () => Estimate.For(room, new(), new(2, 0, 200)));

    // ───────────── 0.2.1: move a point (Engine) ─────────────
    var w0 = Documents.Sample(true);
    var closedWall = w0.Traces[0]; var ceil = w0.Traces[1];
    Test("worked wall is closed", closedWall.Closed && !ceil.Closed);
    Test("nearest point finds the first corner, not its closing copy", closedWall.NearestPoint(new(255, 182), 12) == 0);
    Test("nearest point ignores clicks beyond tolerance", closedWall.NearestPoint(new(300, 300), 12) == null);
    Test("nearest point picks the closer of two corners", closedWall.NearestPoint(new(726, 577), 12) == 2);
    var movedFirst = w0.MovePoint(closedWall.Id, 0, new(550, 180));
    var mf = movedFirst.Traces[0];
    Test("closed wall: moving first point also moves closing point", mf.Points[0] == new Pt(550, 180) && mf.Points[^1] == new Pt(550, 180) && mf.Points.Length == 5);
    Test("closed wall: other corners untouched", mf.Points[1] == closedWall.Points[1] && mf.Points[2] == closedWall.Points[2] && mf.Points[3] == closedWall.Points[3]);
    Test("closed wall: opening deduction kept", mf.Openings.SequenceEqual(closedWall.Openings) && mf.Height == 8 && mf.Sides == 1);
    var mq = movedFirst.Calculate();
    Eq("moved closed wall perimeter (4.5 + 10 + 12 + 12.5)", mq.Area.Length, 39);
    Eq("moved closed wall gross", mq.Area.Gross, 312);
    Eq("moved closed wall still deducts the door", mq.Area.Deduction, 21);
    Eq("moved closed wall net", mq.Area.Net, 291);
    Test("ceiling untouched by wall move", movedFirst.Traces[1] == ceil && mq.Area.Ceiling == 120);
    var movedLast = w0.MovePoint(closedWall.Id, 4, new(550, 180));
    Test("closed wall: moving closing point also moves first point", movedLast.Traces[0].Points.SequenceEqual(mf.Points));
    Test("move returns a copy, original unchanged", closedWall.Points[0] == new Pt(250, 180) && w0.Calculate().Area.Installed == 451);
    Eq("moved ceiling corner area", w0.MovePoint(ceil.Id, 0, new(250, 100)).Calculate().Area.Ceiling, 132);
    var open = new Trace(Guid.NewGuid(), 1, false, [new(250, 300), new(500, 300), new(500, 450)], 8, 2, [new(3, 7, 1)], D(w0));
    var withOpen = w0.Add(open);
    Test("open wall is not closed", !open.Closed);
    var movedEnd = withOpen.MovePoint(open.Id, 2, new(500, 600));
    var oq = movedEnd.Traces[2].Quantify(S(w0, 1));
    Eq("open wall: moved end point length (6.25 + 7.5)", oq.Length, 13.75m);
    Eq("open wall with opening, both sides: deduction kept", oq.Deduction, 42);
    Test("open wall: first point stays put", movedEnd.Traces[2].Points[0] == open.Points[0]);
    Eq("open wall: moved middle point length (3.75 + 6.25)", withOpen.MovePoint(open.Id, 1, new(250, 450)).Traces[2].Quantify(S(w0, 1)).Length, 10);
    var shortRun = new Trace(Guid.NewGuid(), 1, false, [new(250, 300), new(500, 300)], 8, 1, [new(5, 7, 1)], D(w0));
    Reject("move making wall shorter than its opening", () => w0.Add(shortRun).MovePoint(shortRun.Id, 1, new(300, 300)));
    Reject("move making the wall cross itself", () => w0.MovePoint(closedWall.Id, 0, new(800, 400)));
    Reject("move onto the neighbouring point", () => w0.MovePoint(closedWall.Id, 0, closedWall.Points[1]));
    Reject("move to a point index that does not exist", () => w0.MovePoint(closedWall.Id, 5, new(300, 300)));
    Reject("move outside the drawing", () => w0.MovePoint(closedWall.Id, 1, new(1200, 300)));
    Reject("move on a removed trace", () => w0.MovePoint(Guid.NewGuid(), 0, new(300, 300)));

    // ───────────── 0.2.1: undo and redo ─────────────
    var history = new History();
    Test("new history has nothing to undo", !history.CanUndo && !history.CanRedo);
    var removedWall = w0.Remove(closedWall.Id);
    history.Record("Remove wall", w0, removedWall, 1);
    Eq("after removing the wall", removedWall.Calculate().Area.Installed, 120);
    var undo1 = history.Undo(removedWall);
    Test("undo label", undo1.Label == "Remove wall" && undo1.Page == 1);
    Eq("undo remove wall restores 451", undo1.Before.Calculate().Area.Installed, 451);
    Test("undo restores the same wall and its opening", undo1.Before.Traces.Single(t => t.Id == closedWall.Id).Openings.Single() == new Opening(3, 7, 1));
    Test("redo is available after undo", history.CanRedo && history.RedoLabel == "Remove wall" && !history.CanUndo);
    var redo1 = history.Redo(undo1.Before);
    Eq("redo removes the wall again", redo1.After.Calculate().Area.Installed, 120);
    var noCeiling = w0.Remove(ceil.Id);
    var h2 = new History();
    h2.Record("Remove ceiling", w0, noCeiling, 2);
    Eq("undo remove ceiling", h2.Undo(noCeiling).Before.Calculate().Area.Ceiling, 120);
    h2.Record("Move point", w0, movedFirst, 1);
    Test("a new change clears redo", !h2.CanRedo && h2.UndoLabel == "Move point");
    Reject("undo when the open project changed outside history", () => h2.Undo(w0));
    Test("mismatched history is cleared, not applied", !h2.CanUndo && !h2.CanRedo);
    var h3 = new History(3);
    var chain = w0;
    for (int i = 0; i < 5; i++) { var next = chain with { Name = "Step " + i }; h3.Record("Rename", chain, next); chain = next; }
    Test("history keeps only the newest steps", h3.Count == 3);
    var u = h3.Undo(chain); h3.Revert(u, true);
    Test("revert puts a failed undo back", h3.Count == 3 && !h3.CanRedo);
    Reject("history across two projects", () => new History().Record("x", w0, Documents.Sample(true)));
    // Undo through the real store, as the app does it.
    var undoDb = new Store(Path.Combine(folder, "undo.db"));
    using (var s0 = File.OpenRead(pdf)) undoDb.Save(w0, (D(w0), s0));
    var h4 = new History();
    undoDb.Save(removedWall); h4.Record("Remove wall", w0, removedWall, 1);
    Eq("saved removal", undoDb.Load(w0.Id).Calculate().Area.Installed, 120);
    undoDb.Save(h4.Undo(removedWall).Before);
    Eq("saved undo brings the wall back", undoDb.Load(w0.Id).Calculate().Area.Installed, 451);
    undoDb.Save(h4.Redo(w0).After);
    Eq("saved redo removes it again", undoDb.Load(w0.Id).Calculate().Area.Installed, 120);

    // ───────────── 0.2.1: overwrite existing files safely ─────────────
    var existing = Path.Combine(folder, "existing.pdf");
    File.WriteAllText(existing, "old estimate");
    Documents.Export(fixedPrice, existing, path);
    Test("export replaces an existing file", File.ReadAllBytes(existing).AsSpan(0, 5).SequenceEqual("%PDF-"u8));
    Test("no temporary files left behind", !Directory.GetFiles(folder, "*.tmp").Any());
    Reject("export over the project database", () => Documents.Export(fixedPrice, path, path));
    Reject("export over the database journal", () => Documents.Export(fixedPrice, path + "-journal", path));
    Test("database intact after refused export", store.Load(p.Id).Calculate() == m);
    File.WriteAllText(existing, "old estimate");
    Reject("failed write", () => SafeFile.Write(existing, t => { File.WriteAllText(t, "half"); throw new ArgumentException("simulated disk full"); }));
    Test("failed write leaves the old file untouched", File.ReadAllText(existing) == "old estimate" && !Directory.GetFiles(folder, "*.tmp").Any());
    Reject("empty write", () => SafeFile.Write(existing, t => File.WriteAllBytes(t, [])));
    Test("empty write leaves the old file untouched", File.ReadAllText(existing) == "old estimate");
    var backupFile = Path.Combine(folder, "again.depbackup");
    store.Backup(backupFile);
    store.Save(q with { Name = "Second backup" });
    store.Backup(backupFile);
    Test("backup replaces an existing backup with current data", new Store(backupFile).Load(p.Id).Name == "Second backup");
    Reject("backup over the live database", () => store.Backup(path));
    Test("database intact after refused backup", store.Load(p.Id).Name == "Second backup");
    if (OperatingSystem.IsWindows())
    {
        File.WriteAllText(existing, "old estimate");
        using (var held = new FileStream(existing, FileMode.Open, FileAccess.Read, FileShare.None))
            Reject("Windows: replace a file another program has open", () => Documents.Export(fixedPrice, existing, path));
        Test("Windows: open file left untouched, no temp files", File.ReadAllText(existing) == "old estimate" && !Directory.GetFiles(folder, "*.tmp").Any());
        File.SetAttributes(existing, FileAttributes.ReadOnly);
        Reject("Windows: replace a read-only file", () => Documents.Export(fixedPrice, existing, path));
        Test("Windows: read-only file left untouched", File.ReadAllText(existing) == "old estimate");
        File.SetAttributes(existing, FileAttributes.Normal);
    }
    else Console.WriteLine("SKIP  open-file and read-only overwrite checks run on Windows only");

    // ───────────── 0.2.1: database migrations ─────────────
    var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "projects-0.2.0.db");
    object? Raw(string db, string sql)
    {
        using var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + db + ";Pooling=False;Mode=ReadOnly");
        c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; return cmd.ExecuteScalar();
    }
    string Rows(string db)
    {
        using var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + db + ";Pooling=False;Mode=ReadOnly");
        c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id||name||customer||modified||data FROM projects ORDER BY id";
        using var rd = cmd.ExecuteReader(); var all = new System.Text.StringBuilder();
        while (rd.Read()) all.Append(rd.GetString(0)).Append('\n');
        return all.ToString();
    }
    bool HasFormat(string db) => (long)Raw(db, "SELECT count(*) FROM pragma_table_info('projects') WHERE name='format'")! == 1;
    Test("fixture is a real 0.2.0 database (version 1, 3 projects)", (long)Raw(fixture, "PRAGMA user_version")! == 1 && (long)Raw(fixture, "SELECT count(*) FROM projects")! == 3);
    var originalRows = Rows(fixture);
    Guid fullId = Guid.Parse("11111111-1111-1111-1111-111111111111"), plainId = Guid.Parse("22222222-2222-2222-2222-222222222222"), bareId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    var upgraded = Path.Combine(folder, "upgrade.db"); File.Copy(fixture, upgraded);
    var up = new Store(upgraded);
    Test("0.2.0 database upgraded from version 1", up.UpgradedFrom == 1 && (long)Raw(upgraded, "PRAGMA user_version")! == Store.Version);
    Test("copy kept before upgrading", up.UpgradeCopy != null && File.Exists(up.UpgradeCopy) && (long)Raw(up.UpgradeCopy, "PRAGMA user_version")! == 1 && Rows(up.UpgradeCopy) == originalRows);
    Test("every project row has the new record format", (long)Raw(upgraded, $"SELECT count(*) FROM projects WHERE format={Store.Format}")! == 3);
    Test("all three projects listed", up.List().Select(x => x.Id).Order().SequenceEqual(new[] { fullId, plainId, bareId }.Order()));
    var plain = up.Load(plainId).Calculate();
    Eq("upgraded worked example installed sq ft", plain.Area.Installed, 451);
    Eq("upgraded worked example sheets", plain.Sheets, 16);
    Eq("upgraded worked example price", plain.Subtotal, 383.35m);
    Eq("upgraded worked example total at 0% tax", plain.Total, 383.35m);
    var full = up.Load(fullId); var fq = full.Calculate();
    Test("upgraded project keeps all 3 traces and IDs", full.Traces.Length == 3 && full.Traces.Any(t => t.Id == Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")));
    Eq("upgraded richer project installed (0.2.0: 563.5)", fq.Area.Installed, 563.5m);
    Eq("upgraded richer project sheets (0.2.0: 20)", fq.Sheets, 20);
    Eq("upgraded richer project subtotal (0.2.0: 584.93)", fq.Subtotal, 584.93m);
    Eq("upgraded richer project total (0.2.0: 614.18)", fq.Total, 614.18m);
    Test("crew 3 at 10,000-15,000 per crew-week becomes 3,333.33-5,000 per person", full.Profile == new Profile(3, 3333.33m, 5000m, .85m));
    Test("upgraded schedule matches 0.2.0 (0.0376 - 0.0564 weeks) within rounding",
        Math.Abs(fq.FastWeeks!.Value - 0.0375666666666666666666666667m) < 0.000001m && Math.Abs(fq.SlowWeeks!.Value - 0.056350m) < 0.000001m);
    var bare = up.Load(bareId);
    Test("project without drawing keeps its details", bare.Customer == "Client Ltd" && bare.Contact == "555-0100" && bare.Address == "1 Main St" && bare.Company == "Example Drywall" && bare.Drawings.Length == 0);
    using (var drawingCopy = new MemoryStream())
    {
        up.Extract(fullId, D(full), drawingCopy);
        Test("upgraded drawing passes checksum, byte length unchanged", drawingCopy.Length == 36351
            && Convert.ToHexString(SHA256.HashData(drawingCopy.ToArray())) == "DFFE79728C43FC38104908987FB55478B0A67E1273457F3CD8CC9CBB4204F779");
    }
    var again = new Store(upgraded);
    Test("second open does not upgrade or copy again", again.UpgradedFrom == 0 && again.UpgradeCopy == null && Directory.GetFiles(folder, "upgrade.db.before-*").Length == 1);
    again.Save(full with { Name = "Edited after upgrade" });
    Test("upgraded project saves and reopens", new Store(upgraded).Load(fullId).Name == "Edited after upgrade");
    Test("fresh database starts at the current version without a copy", (long)Raw(Path.Combine(folder, "undo.db"), "PRAGMA user_version")! == Store.Version && !Directory.GetFiles(folder, "undo.db.before-*").Any());
    Test("fixture file itself never modified", Rows(fixture) == originalRows && (long)Raw(fixture, "PRAGMA user_version")! == 1);

    // Rollback: failed upgrade steps must leave the 0.2.0 database exactly as it was.
    void RollsBack(string label, IReadOnlyList<Migration> steps)
    {
        var db = Path.Combine(folder, Guid.NewGuid() + ".db"); File.Copy(fixture, db);
        Reject(label, () => new Store(db, steps, true));
        Test(label + ": still version 1, no new column, rows identical",
            (long)Raw(db, "PRAGMA user_version")! == 1 && !HasFormat(db) && Rows(db) == originalRows);
        Test(label + ": database still upgrades normally afterwards", new Store(db).Load(plainId).Calculate().Area.Installed == 451);
    }
    RollsBack("upgrade interrupted after changing data", [new(2, "interrupted", (db, tx) => { Migrations.ToVersion2(db, tx); throw new InvalidOperationException("simulated crash"); })]);
    RollsBack("upgrade producing an unreadable project", [new(2, "damaging", (db, tx) =>
    {
        Migrations.ToVersion2(db, tx);
        using var c = db.CreateCommand(); c.Transaction = tx; c.CommandText = "UPDATE projects SET data='{}' WHERE id='11111111-1111-1111-1111-111111111111'"; c.ExecuteNonQuery();
    })]);
    RollsBack("upgrade with a missing step", []);
    RollsBack("upgrade that forgets the record format", [new(2, "real", Migrations.ToVersion2), new(3, "incomplete", (db, tx) =>
    {
        using var c = db.CreateCommand(); c.Transaction = tx; c.CommandText = "CREATE TABLE drawings(id TEXT PRIMARY KEY,project TEXT,sha TEXT,bytes BLOB)"; c.ExecuteNonQuery();
    })]);
    RollsBack("upgrade interrupted in the drawings step", [new(2, "real", Migrations.ToVersion2), new(3, "interrupted", (db, tx) => { Migrations.ToVersion3(db, tx); throw new InvalidOperationException("simulated crash"); })]);

    // A database from a newer version must be refused without changes.
    var newer = Path.Combine(folder, "newer.db"); File.Copy(upgraded, newer);
    using (var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + newer + ";Pooling=False")) { c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "PRAGMA user_version=99"; cmd.ExecuteNonQuery(); }
    Reject("database from a newer version", () => new Store(newer));
    Test("newer database left untouched", (long)Raw(newer, "PRAGMA user_version")! == 99);
    Reject("restore a backup from a newer version", () => Store.Restore(newer, path));
    Test("projects intact after refused newer restore", store.Load(p.Id).Name == "Second backup");

    // Restoring a 0.2.0 backup into this version upgrades it on the way in.
    var oldBackup = Path.Combine(folder, "from-0.2.0.depbackup"); File.Copy(fixture, oldBackup);
    Store.Restore(oldBackup, path);
    var restored = new Store(path);
    Eq("restored 0.2.0 backup: worked example installed", restored.Load(plainId).Calculate().Area.Installed, 451);
    Test("restored 0.2.0 backup: all projects present", restored.List().Count == 3 && restored.UpgradedFrom == 0);
    Test("restore leaves the 0.2.0 backup file unchanged", Rows(oldBackup) == originalRows && (long)Raw(oldBackup, "PRAGMA user_version")! == 1);
    Test("restore leaves no stray upgrade copies", !Directory.GetFiles(folder, "test.db.*.new*").Any() && !Directory.GetFiles(folder, "*.new.before-*").Any());

    // ───────────── 0.3.0: feet-and-inches and metric input ─────────────
    const UnitSystem Imp = UnitSystem.Imperial, Met = UnitSystem.Metric;
    foreach (var (text, feet) in new (string, decimal)[] {
        ("8.5", 8.5m), ("8'", 8), ("8' 6\"", 8.5m), ("8'6", 8.5m), ("8'-6\"", 8.5m), ("8-6", 8.5m), ("8 ft 6 in", 8.5m),
        ("8 feet 6 inches", 8.5m), ("102\"", 8.5m), ("102 in", 8.5m), (".5", .5m), ("8′ 6″", 8.5m), ("8' 0\"", 8), ("0' 6\"", .5m) })
        Eq($"parse {text}", Units.Parse(text, Imp), feet);
    foreach (var text in new[] { "8' 6 1/2\"", "8-6-1/2", "8-6 1/2", "8'6-1/2\"", "8 ft 6 1/2 in" })
        Eq($"parse {text}", decimal.Round(Units.Parse(text, Imp), 10), decimal.Round(8 + 6.5m / 12, 10));
    Eq("parse 6 1/2\"", Units.Parse("6 1/2\"", Imp), 6.5m / 12);
    Eq("parse 1/2\"", Units.Parse("1/2\"", Imp), .5m / 12);
    Eq("parse 8'' (two single quotes = inches)", Units.Parse("8''", Imp), 8m / 12);
    decimal m26 = 2.6m / 0.3048m;
    foreach (var (text, system) in new[] { ("2.6 m", Imp), ("2600 mm", Imp), ("260 cm", Imp), ("2.6", Met), ("2.6m", Met) })
        Eq($"parse {text} ({system})", Units.Parse(text, system), m26);
    Eq("bare number is decimal feet in an imperial project", Units.Parse("2.6", Imp), 2.6m);
    Test("metric project still reads feet-and-inches", Units.Parse("8' 6\"", Met) == 8.5m);
    foreach (var bad in new[] { "", "abc", "8 6", "8' 14\"", "-3", "0", "1/0\"", "3/2\"", "8,5", "8' 6\" 2", "m" })
        Reject($"length \"{bad}\"", () => Units.Parse(bad, Imp));
    Test("8.5 ft shows as 8' 6\"", Units.Length(8.5m, Imp) == "8' 6\"");
    Test("44 ft shows as 44' 0\"", Units.Length(44, Imp) == "44' 0\"");
    Test("8' 6 1/2\" shows to the 1/16\"", Units.Length(8 + 6.5m / 12, Imp) == "8' 6 1/2\"");
    Test("1/16\" shows as 0' 0 1/16\"", Units.Length(1m / 192, Imp) == "0' 0 1/16\"");
    Test("8' 11.99\" rounds to 9' 0\"", Units.Length(8 + 11.99m / 12, Imp) == "9' 0\"");
    Test("8.5 ft shows as 2.59 m", Units.Length(8.5m, Met) == "2.59 m");
    Test("451 sq ft shows as 41.90 m²", Units.Area(451, Met) == "41.90 m²");
    Test("imperial area unchanged", Units.Area(451, Imp) == "451.00 sq ft");
    foreach (var x in new[] { 8.5m, 0.25m, 12.345m, 44m, 7.0625m })
        Test($"{x} ft round-trips through {Units.Length(x, Imp)} within 1/32\"", Math.Abs(Units.Parse(Units.Length(x, Imp), Imp) - x) <= 1m / 384);
    var metricExample = (p with { Units = Met }).Calculate();
    Test("metric display does not change quantities or price (451, 16, 383.35)",
        metricExample.Area.Installed == 451 && metricExample.Sheets == 16 && metricExample.FinishSale == 383.35m);

    // ───────────── 0.3.0: scale presets and verification ─────────────
    Test("1/4\" = 1'-0\" is 1:48", ScalePresets.All.Single(x => x.Label == "1/4\" = 1'-0\"").Ratio == 48 && ScalePresets.Describe(48) == "1/4\" = 1'-0\"");
    Test("1:50 listed", ScalePresets.All.Any(x => x.Ratio == 50) && ScalePresets.Describe(50) == "1:50");
    Reject("preset with unknown page size", () => ScalePresets.Calibration(48, 0));
    var scaled = Path.Combine(folder, "scaled.pdf");
    using (var doc = new PdfSharp.Pdf.PdfDocument())
    {
        var letter = doc.AddPage(); letter.Width = PdfSharp.Drawing.XUnit.FromPoint(612); letter.Height = PdfSharp.Drawing.XUnit.FromPoint(792);
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(letter))
            g.DrawLine(new PdfSharp.Drawing.XPen(PdfSharp.Drawing.XColors.Black, 3), 72, 400, 72 + 180, 400); // 2.5" = 10 ft at 1/4"
        var a4 = doc.AddPage(); a4.Width = PdfSharp.Drawing.XUnit.FromMillimeter(210); a4.Height = PdfSharp.Drawing.XUnit.FromMillimeter(297);
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(a4))
            g.DrawLine(new PdfSharp.Drawing.XPen(PdfSharp.Drawing.XColors.Black, 3), 72, 400, 72 + 100 / 25.4 * 72, 400); // 100 mm = 5 m at 1:50
        doc.Save(scaled);
    }
    using (var sheet = await Blueprint.Open(x => { using var f = File.OpenRead(scaled); f.CopyTo(x); }))
    {
        var (lw, lh) = sheet.PageInches(1);
        Test("PDFium reports letter page as 8.5 × 11 in", lw == 8.5m && lh == 11m);
        var aw = sheet.PageInches(2).Width;
        Test("PDFium reports A4 width as 210 mm", Math.Abs(aw * 25.4m - 210) < 0.01m);
        var quarter = ScalePresets.Calibration(48, lw);
        Pt At(double xPts, double pageWidthPts) => new(xPts / pageWidthPts * 1000, 400 / pageWidthPts * 1000);
        decimal tenFeet = Geometry.Measure([At(72, 612), At(252, 612)], false, quarter);
        Test($"1/4\" preset measures the 10 ft line as {tenFeet:0.####} ft", Math.Abs(tenFeet - 10) < 0.0001m);
        double a4pts = (double)aw * 72;
        decimal fiveMetres = Geometry.Measure([At(72, a4pts), At(72 + 100 / 25.4 * 72, a4pts)], false, ScalePresets.Calibration(50, aw));
        Test($"1:50 preset measures the 5 m line as {Units.Length(fiveMetres, Met)}", Math.Abs(fiveMetres * 0.3048m - 5) < 0.001m);
        var page1 = await sheet.Render(1);
        Test("test line is where the preset check expects it", page1.Pixels[((int)(400.0 / 792 * page1.Height) * page1.Width + (int)(150.0 / 612 * page1.Width)) * 4] < 80);
        var check = ScaleCheck.Of(quarter, At(72, 612), At(252, 612), 10);
        Test("scale check against the printed 10 ft: 0% off", check.PercentOff == 0);
        var wrong = ScaleCheck.Of(quarter, At(72, 612), At(252, 612), 9.5m);
        Test($"scale check against a wrong 9' 6\": {wrong.PercentOff}% off", wrong.PercentOff == 5.26m);
        Reject("scale check with no known length", () => ScaleCheck.Of(quarter, At(72, 612), At(252, 612), 0));
    }

    // ───────────── 0.3.0: several scales on one page ─────────────
    Guid sd = D(p);
    Scale detail = new(Guid.NewGuid(), sd, 1, "Detail 3", new(new(800, 600), new(900, 600), 2), new(800, 600), new(990, 740));
    var withArea = p.AddScaleArea(detail);
    var inDetail = new Trace(Guid.NewGuid(), 1, false, [new(820, 620), new(920, 620)], 8, 1, [], sd);
    var dq = withArea.Add(inDetail).Calculate();
    Eq("wall inside the detail area uses its scale (2 ft × 8 = 16 sq ft): installed", dq.Area.Installed, 467);
    Eq("wall outside still uses the page scale: wall runs", dq.Area.Length, 46);
    Test("scale chosen by containment", withArea.ScaleFor(inDetail).Id == detail.Id && withArea.ScaleFor(p.Traces[0]).WholePage);
    Reject("trace crossing the area edge", () => withArea.Add(new Trace(Guid.NewGuid(), 1, false, [new(700, 620), new(850, 620)], 8, 1, [], sd)).Calculate());
    Reject("overlapping scale areas", () => withArea.AddScaleArea(detail with { Id = Guid.NewGuid(), Name = "Other", From = new(900, 700), To = new(995, 745) }));
    Reject("area cutting through an existing wall", () => p.AddScaleArea(detail with { From = new(700, 500), To = new(990, 740) }));
    Reject("unnamed scale area", () => p.AddScaleArea(detail with { Name = " " }));
    var placedA = withArea.Add(inDetail);
    Reject("remove an area that still has a wall inside", () => placedA.RemoveScaleArea(detail.Id));
    Test("remove an empty area", withArea.RemoveScaleArea(detail.Id).Scales.Length == 2);
    Eq("recalibrate the area changes only the wall inside it",
        placedA.Recalibrate(detail.Id, detail.Calibration with { Feet = 4 }).Calculate().Area.Installed, 483);
    Reject("move a point across the area edge", () => placedA.MovePoint(inDetail.Id, 1, new(700, 620)));
    var areaOnly = p with { Scales = [detail], Traces = [inDetail] };
    Eq("area works on a page with no page scale", areaOnly.Calculate().Area.Gross, 16);
    Reject("trace outside any area on a page with no page scale", () => areaOnly.Add(p.Traces[0]).Calculate());
    Reject("overlapping areas in saved data", () => (p with { Scales = [.. p.Scales, detail, detail with { Id = Guid.NewGuid() }] }).Calculate());

    // ───────────── 0.3.0: several PDFs per project, revisions ─────────────
    var second = new DrawingFile(Guid.NewGuid(), "Addendum.pdf", 3);
    var multi = p.AddDrawing(second).Calibrate(second.Id, 3, new(new(250, 180), new(730, 180), 12))
        .Add(p.Traces[1] with { Id = Guid.NewGuid(), Drawing = second.Id, Page = 3 });
    Eq("second drawing's ceiling adds to the total", multi.Calculate().Area.Installed, 571);
    Reject("trace on a drawing that is not in the project", () => p.Add(p.Traces[0] with { Id = Guid.NewGuid(), Drawing = Guid.NewGuid() }).Calculate());
    Reject("trace on a page beyond the drawing", () => multi.Add(p.Traces[1] with { Id = Guid.NewGuid(), Drawing = second.Id, Page = 4 }).Calculate());
    Reject("removing a drawing that has measurements", () => multi.RemoveDrawing(second.Id));
    var revision = new DrawingFile(Guid.NewGuid(), "Practice rev B.pdf", 2);
    var revised = p.ReplaceDrawing(sd, revision, _ => 999);
    var rq = revised.Calculate();
    Test("revision: old drawing kept as superseded, new one live", revised.FindDrawing(sd)!.Superseded && !revised.FindDrawing(revision.Id)!.Superseded
        && revised.FindDrawing(revision.Id)!.Revision == 2 && revised.FindDrawing(revision.Id)!.Replaces == sd);
    Test("revision: every measurement and scale moved and marked for re-check", revised.Traces.All(t => t.Drawing == revision.Id && t.Review)
        && revised.Scales.All(x => x.Drawing == revision.Id && x.Review) && revised.NeedsReview == 4);
    Test("revision: quantities unchanged until re-checked (451, 16, 383.35)", rq.Area.Installed == 451 && rq.Sheets == 16 && rq.FinishSale == 383.35m);
    Test("revision: two-click calibrations are kept as they were", S(revised with { Drawings = [revised.FindDrawing(revision.Id)!] }, 1) == S(p, 1));
    var checkedOne = revised.MarkChecked(revised.Traces[0].Id);
    Test("mark one measurement checked", checkedOne.NeedsReview == 3 && !checkedOne.Traces[0].Review);
    Reject("revision with too few pages for the takeoff", () => p.ReplaceDrawing(sd, revision with { Pages = 1 }, _ => 1));
    Reject("replacing a superseded drawing", () => revised.ReplaceDrawing(sd, new(Guid.NewGuid(), "x.pdf", 2), _ => 1));
    Reject("measuring on a superseded drawing (its scales moved to the revision)", () => revised.Add(p.Traces[0] with { Id = Guid.NewGuid() }).Calculate());
    Reject("a scale on a superseded drawing in saved data", () => (revised with { Scales = [.. revised.Scales, new Scale(Guid.NewGuid(), sd, 1, "Page", S(p, 1))] }).Calculate());
    Test("a superseded drawing can be removed", revised.RemoveDrawing(sd).Drawings.Length == 1 && revised.RemoveDrawing(sd).Calculate().Area.Installed == 451);
    var presetPage = p.Calibrate(sd, 1, ScalePresets.Calibration(48, 8.5m));
    var presetRevised = presetPage.ReplaceDrawing(sd, revision, page => page == 1 ? 11 : 8.5m);
    Eq("revision on larger paper: 1/4\" preset recalculated (11 in × 48 / 12)", presetRevised.PageScale(revision.Id, 1)!.Calibration.Feet, 44);
    Test("revision keeps the preset ratio", presetRevised.PageScale(revision.Id, 1)!.Calibration.Ratio == 48);
    // Through the real store: two PDFs, a revision, removing a drawing.
    var multiDb = new Store(Path.Combine(folder, "multi.db"));
    long Blobs() => (long)Raw(multiDb.FileName, "SELECT count(*) FROM drawings")!;
    using (var a = File.OpenRead(pdf)) using (var b = File.OpenRead(scaled))
        multiDb.Save(multi with { Drawings = [p.Drawings[0], second with { Pages = 2 }], Traces = [.. p.Traces], Scales = [.. p.Scales] }, (sd, a), (second.Id, b));
    var two2Db = multiDb.Load(p.Id);
    Test("two PDFs saved and reopened", two2Db.Drawings.Length == 2 && Blobs() == 2);
    using (var copy2 = new MemoryStream()) { multiDb.Extract(p.Id, second.Id, copy2); Test("second PDF identical", copy2.ToArray().SequenceEqual(File.ReadAllBytes(scaled))); }
    var revisedDb = two2Db.ReplaceDrawing(sd, revision, _ => 1000m / 72);
    using (var r2 = File.OpenRead(pdf)) multiDb.Save(revisedDb, (revision.Id, r2));
    Test("revision stored alongside the superseded original", Blobs() == 3 && multiDb.Load(p.Id).NeedsReview == 4);
    multiDb.Save(multiDb.Load(p.Id).RemoveDrawing(sd));
    Test("removing the superseded original deletes its PDF", Blobs() == 2 && multiDb.Load(p.Id).Calculate().Area.Installed == 451);
    Reject("saving a PDF for a drawing the project does not list", () => { using var x = File.OpenRead(pdf); multiDb.Save(multiDb.Load(p.Id), (Guid.NewGuid(), x)); });
    Test("refused save left the drawings alone", Blobs() == 2);
    var multiBackup = Path.Combine(folder, "multi.depbackup");
    multiDb.Backup(multiBackup);
    var multiRestoreTarget = Path.Combine(folder, "multi-restored.db");
    Store.Restore(multiBackup, multiRestoreTarget);
    Test("backup and restore keep every PDF", new Store(multiRestoreTarget).Load(p.Id).Drawings.Length == 2);

    // ───────────── 0.3.0: upgrading 0.2.1 databases ─────────────
    var fixture021 = Path.Combine(AppContext.BaseDirectory, "Fixtures", "projects-0.2.1.db");
    Test("fixture is a real 0.2.1 database (version 2)", (long)Raw(fixture021, "PRAGMA user_version")! == 2 && HasFormat(fixture021));
    var rows021 = Rows(fixture021);
    var up021Path = Path.Combine(folder, "upgrade021.db"); File.Copy(fixture021, up021Path);
    var up021 = new Store(up021Path);
    Test("0.2.1 database upgraded from version 2, copy kept", up021.UpgradedFrom == 2 && up021.UpgradeCopy != null && Rows(up021.UpgradeCopy) == rows021);
    Test("old single-drawing table replaced", (long)Raw(up021Path, "SELECT count(*) FROM sqlite_master WHERE name='drawing'")! == 0);
    Guid id021 = Guid.Parse("44444444-4444-4444-4444-444444444444");
    var p021 = up021.Load(id021); var q021 = p021.Calculate();
    Eq("0.2.1 project wall runs (0.2.1: 39)", q021.Area.Length, 39);
    Eq("0.2.1 project installed (0.2.1: 411)", q021.Area.Installed, 411);
    Eq("0.2.1 project sheets (0.2.1: 10)", q021.Sheets, 10);
    Eq("0.2.1 project subtotal (0.2.1: 468.93)", q021.Subtotal, 468.93m);
    Eq("0.2.1 project total (0.2.1: 529.89)", q021.Total, 529.89m);
    Test("0.2.1 project schedule unchanged", q021.FastWeeks == 411m / (4 * 3500) && q021.SlowWeeks == 411m / (4 * 2500));
    Test("0.2.1 project: one drawing, two page scales, imperial, nothing to re-check", p021.Drawings.Single().Name == "Practice.pdf" && p021.Drawings[0].Pages == 2
        && p021.Scales.Length == 2 && p021.Scales.All(x => x.WholePage && x.Drawing == D(p021)) && p021.Units == Imp && p021.NeedsReview == 0);
    Test("0.2.1 project: vertical page 2 calibration kept", S(p021, 2) == new Calibration(new(250, 180), new(250, 580), 10));
    Test("0.2.1 project: moved corner kept", p021.Traces.Any(t => t.Points[0] == new Pt(550, 180) && t.Closed));
    using (var c021 = new MemoryStream())
    {
        up021.Extract(id021, D(p021), c021);
        Test("0.2.1 drawing bytes unchanged", Convert.ToHexString(SHA256.HashData(c021.ToArray())) == "DFFE79728C43FC38104908987FB55478B0A67E1273457F3CD8CC9CBB4204F779");
    }
    var blank021 = up021.Load(Guid.Parse("55555555-5555-5555-5555-555555555555"));
    Test("0.2.1 project without drawing: blank production and 5% tax kept", blank021.Drawings.Length == 0 && blank021.Profile.LowPerPerson == null && blank021.Terms.Tax == 5);
    var fail021 = Path.Combine(folder, "fail021.db"); File.Copy(fixture021, fail021);
    Reject("0.2.1 upgrade interrupted", () => new Store(fail021, [Migrations.Steps[0], new(3, "interrupted", (db, tx) => { Migrations.ToVersion3(db, tx); throw new InvalidOperationException("simulated crash"); })], true));
    Test("interrupted 0.2.1 upgrade left version 2, old table and rows untouched", (long)Raw(fail021, "PRAGMA user_version")! == 2
        && (long)Raw(fail021, "SELECT count(*) FROM sqlite_master WHERE name='drawing'")! == 1 && Rows(fail021) == rows021);
    var restored021 = Path.Combine(folder, "restored021.db");
    Store.Restore(fixture021, restored021);
    Eq("restore a 0.2.1 backup", new Store(restored021).Load(id021).Calculate().Area.Installed, 411);

    // ───────────── 0.3.0: sharp zoom (render only the visible region) ─────────────
    using (var sharp = await Blueprint.Open(x => { using var f = File.OpenRead(pdf); f.CopyTo(x); }))
    {
        var whole = await sharp.Render(1);
        var part = await sharp.RenderRegion(1, whole.Width, 200, 150, 300, 200);
        int same = 0;
        for (int y = 0; y < 200; y++)
            for (int x = 0; x < 300; x++)
            {
                int a = ((150 + y) * whole.Width + 200 + x) * 4, b = (y * 300 + x) * 4;
                if (Math.Abs(whole.Pixels[a] - part.Pixels[b]) <= 8 && Math.Abs(whole.Pixels[a + 1] - part.Pixels[b + 1]) <= 8) same++;
            }
        Test($"region matches the same part of a full render ({100.0 * same / 60000:0.0}% of pixels)", same >= 0.99 * 60000);
        // At 20,000 px across, the 5 pt wall line is 100 px thick; the full-page render shows it at about 24 px.
        var zoomed = await sharp.RenderRegion(1, 20000, 9700, 3500, 200, 200);
        bool Ink(Raster r, int x, int y) => r.Pixels[(y * r.Width + x) * 4] < 120;
        Test("deep zoom: wall line solid across its 100 px thickness", Ink(zoomed, 100, 100) && Ink(zoomed, 100, 60) && Ink(zoomed, 100, 140));
        Test("deep zoom: crisp edges, white just outside the line", !Ink(zoomed, 100, 30) && !Ink(zoomed, 100, 170));
        Test("deep zoom uses only the region's memory", zoomed.Pixels.Length == 200 * 200 * 4);
        bool capped = false;
        try { await sharp.RenderRegion(1, 20000, 0, 0, 5000, 4000); } catch (ArgumentException) { capped = true; }
        Test("region larger than 16 million pixels refused", capped);
    }

    // ───────────── 0.4.0: reading scale notes and dimension strings ─────────────
    foreach (var (text, ratio) in new (string, decimal)[] {
        ("1/4\" = 1'-0\"", 48), ("SCALE: 3/16\"=1'-0\"", 64), ("1 1/2\" = 1'-0\"", 8), ("1\" = 20'", 240), ("1\"=20'-0\"", 240),
        ("¼\" = 1'-0\"", 48), ("1/8 ” = 1 ’ - 0 ”", 96), ("1/4'' = 1'-0''", 48), ("3/4 IN = 1 FT", 16), ("2\" = 1'-0\"", 6),
        ("1:50", 50), ("SCALE 1:75", 75), ("SCALE: 1 : 200", 200), ("1 : 200@A1", 200), ("Scale 1:208", 208) })
    {
        var found = ScaleText.Notes(text);
        Test($"scale note \"{text}\" reads as 1:{ratio:G29}", found.Count == 1 && found[0].Ratio == ratio);
    }
    foreach (var text in new[] { "RAMP UP 1:4", "6/02/2024 11:31:27 AM", "1:208", "SHEET 3 OF 12", "1/4\" PLYWOOD", "12'-6\"" })
        Test($"not a scale note: \"{text}\"", ScaleText.Notes(text).Count == 0);
    Test("NOT TO SCALE and N.T.S. recognised", ScaleText.SaysNotToScale("DETAIL - NOT TO SCALE") && ScaleText.SaysNotToScale("SCALE: N.T.S.") && !ScaleText.SaysNotToScale("INSTALLATIONS"));
    Test("2\" = 1'-0\" (1:6) named as on drawings", ScalePresets.Describe(6) == "2\" = 1'-0\"" && ScalePresets.Describe(100) == "1:100" && ScalePresets.Describe(64) == "3/16\" = 1'-0\"");
    foreach (var (text, feet) in new (string, decimal)[] {
        ("12'-6\"", 12.5m), ("12' 6 1/2\"", 12.541667m), ("8'-0\"", 8), ("14'", 14), ("41'-0¾\"", 41.0625m), ("5'-7¼\"", 5.604167m),
        ("10’-2”", 10.166667m), ("9'-6 3/4\"", 9.5625m), ("3600", 11.811024m), ("12 ft", 12) })
    {
        var found = ScaleText.Dimensions(text);
        Test($"dimension \"{text}\" = {feet:G29} ft", found.Count == 1 && found[0].Feet == feet);
    }
    foreach (var text in new[] { "6\"", "1/4\" = 1'-0\"", "ROOM 101", "12'-13\"", "SCALE: 3/16\"=1'-0\"", "250", "3600 MM WIDE" })
        Test($"not a dimension: \"{text}\"", ScaleText.Dimensions(text).Count == 0);
    var pair = ScaleText.Dimensions("Coat closet, 6'-3\" × 2'-0\"");
    Test("two dimensions in one label", pair.Count == 2 && pair[0].Feet == 6.25m && pair[1].Feet == 2);
    var runs = TextRun.Group([new('1', 0, 0, 1, 2, 0, 2), new('2', 1, 0, 2, 2, 1, 2), new('\n', 0, 0, 0, 0), new('A', 50, 0, 51, 2, 50, 2), new('B', 90, 0, 91, 2, 90, 2)]);
    Test("text split at line breaks and large gaps", runs.Count == 3 && runs[0].Text == "12" && runs[1].Text == "A" && runs[2].Text == "B");
    var vertical = new TextRun("10", [new('1', 0, 10, 2, 11, 2, 11), new('0', 0, 9, 2, 10, 2, 10)]).Box(0, 2);
    Test("vertical text direction from baseline origins", Math.Abs(vertical.Uy + 1) < 1e-9 && Math.Abs(vertical.Ux) < 1e-9);

    // ───────────── 0.4.0: snapping to line ends and corners ─────────────
    {
        // A 100 × 60 rectangle, a cross whose lines do not end at the crossing, two lines that stop
        // 0.5 short of meeting, two parallel lines and a curve split into pieces.
        float[] xy = [100, 100, 200, 100, 200, 100, 200, 160, 200, 160, 100, 160, 100, 160, 100, 100,
                      300, 300, 400, 300, 350, 250, 350, 350,
                      500, 500, 599.5f, 500, 600, 500.5f, 600, 600,
                      100, 700, 300, 700, 100, 702, 300, 702,
                      700, 100, 710, 110, 710, 110, 720, 112];
        byte[] kinds = [Linework.Line, Linework.Line, Linework.Line, Linework.Line, Linework.Line, Linework.Line, Linework.Line, Linework.Line,
                        Linework.Line, Linework.Line, Linework.Curve | Linework.StartEnd, Linework.Curve | Linework.FinishEnd];
        var lw = new Linework(xy, kinds, 800);
        Test("snap to a line end (rectangle corner)", lw.Snap(new(203, 98), 5) is { Kind: SnapKind.End } s1 && s1.At == new Pt(200, 100));
        Test("snap to a crossing where neither line ends", lw.Snap(new(352, 298), 5) is { Kind: SnapKind.Corner } s2 && s2.At.Distance(new(350, 300)) < 1e-6);
        Test("snap to the corner of lines that stop just short", lw.Snap(new(601, 499), 5) is { } s3 && s3.At.Distance(new(600, 500)) < 1e-4);
        Test("no snap when nothing is within tolerance", lw.Snap(new(150, 130), 5) == null);
        Test("tolerance respected: 4.9 away snaps, 5.1 away does not", lw.Snap(new(204.9, 100), 5) != null && lw.Snap(new(205.1, 100), 5) is not { At.X: 200 });
        Test("parallel lines make no corner", lw.Snap(new(200, 701), 5) == null);
        Test("curve: its own ends snap, its inside points do not", lw.Snap(new(701, 101), 5)?.At == new Pt(700, 100) && lw.Snap(new(710, 111), 3) == null);
        Test("nearest of several candidates wins", lw.Snap(new(101, 159), 50) is { } s4 && s4.At == new Pt(100, 160));
        Reject("linework arrays that do not match", () => new Linework([1, 2, 3], [Linework.Line], 100));
        // Dense page: 300,000 random segments, then 2,000 snaps.
        var rnd = new Random(7);
        var many = new float[1_200_000];
        for (int i = 0; i < many.Length; i += 4) { many[i] = rnd.NextSingle() * 1000; many[i + 1] = rnd.NextSingle() * 700; many[i + 2] = many[i] + rnd.NextSingle() * 20 - 10; many[i + 3] = many[i + 1] + rnd.NextSingle() * 20 - 10; }
        var watch = Stopwatch.StartNew();
        var dense = new Linework(many, Enumerable.Repeat(Linework.Line, 300_000).ToArray(), 700);
        long build = watch.ElapsedMilliseconds;
        int snapped = 0;
        for (int i = 0; i < 2000; i++) if (dense.Snap(new(rnd.NextDouble() * 1000, rnd.NextDouble() * 700), 1.5) != null) snapped++;
        Test($"300,000 segments: index {build} ms, 2,000 snaps {watch.ElapsedMilliseconds - build} ms ({snapped} snapped)", watch.ElapsedMilliseconds < 20000 && snapped > 1000);
    }

    // A generated 17 × 11 in plan set: a room at 1/4" = 1'-0" with dimension lines, a crossing,
    // a curve, a reused block, a rotated page, a half-size copy, an empty page, a metric page and
    // a page marked not to scale.
    var vector = Path.Combine(folder, "vector.pdf");
    const double Q = 72 / 48.0 * 12; // points per foot at 1/4" = 1'-0" (18)
    using (var doc = new PdfSharp.Pdf.PdfDocument())
    {
        var pen = new PdfSharp.Drawing.XPen(PdfSharp.Drawing.XColors.Black, 0.7);
        var font = new PdfSharp.Drawing.XFont("Liberation Sans", 7);
        void Dim(PdfSharp.Drawing.XGraphics g, double x1, double x2, double y, string text, bool broken = false)
        {
            // Extension lines, a dimension line running 3 pt past them, ticks, and the text.
            g.DrawLine(pen, x1, y - 10, x1, y + 12); g.DrawLine(pen, x2, y - 10, x2, y + 12);
            if (broken) { g.DrawLine(pen, x1 - 3, y, (x1 + x2) / 2 - 16, y); g.DrawLine(pen, (x1 + x2) / 2 + 16, y, x2 + 3, y); }
            else g.DrawLine(pen, x1 - 3, y, x2 + 3, y);
            g.DrawLine(pen, x1 - 3, y + 3, x1 + 3, y - 3); g.DrawLine(pen, x2 - 3, y + 3, x2 + 3, y - 3);
            var size = g.MeasureString(text, font);
            g.DrawString(text, font, PdfSharp.Drawing.XBrushes.Black, (x1 + x2) / 2 - size.Width / 2, broken ? y + 2.5 : y - 2);
        }
        void Plan(PdfSharp.Drawing.XGraphics g, string note)
        {
            g.DrawRectangle(pen, 144, 144, 10 * Q, 6 * Q);             // 10' × 6' room
            Dim(g, 144, 144 + 10 * Q, 120, "10'-0\"");
            Dim(g, 144, 144 + 10 * Q, 330, "10'-0\"", true);
            Dim(g, 400, 400 + 12.5 * Q, 120, "12'-6\"");
            g.DrawLine(pen, 410, 112, 410, 128);                          // another line crossing just inside the dimension's end
            g.Save(); g.RotateAtTransform(-90, new(120, 144 + 3 * Q));    // vertical dimension, text reading upwards
            Dim(g, 120 - 3 * Q, 120 + 3 * Q, 144 + 3 * Q - 0, "6'-0\"");
            g.Restore();
            g.DrawLine(pen, 500, 300, 700, 300); g.DrawLine(pen, 600, 250, 600, 350);     // a crossing
            g.DrawBezier(pen, 800, 300, 820, 260, 860, 260, 880, 300);                  // a curve
            g.DrawPolygon(pen, new PdfSharp.Drawing.XPoint[] { new(800, 400), new(900, 400), new(850, 480) });   // closed by the PDF "close" operator
            g.DrawString(note, font, PdfSharp.Drawing.XBrushes.Black, 144, 700);
        }
        PdfSharp.Pdf.PdfPage Tabloid(int rotate = 0)
        {
            var pg = doc.AddPage(); pg.Width = PdfSharp.Drawing.XUnit.FromPoint(1224); pg.Height = PdfSharp.Drawing.XUnit.FromPoint(792);
            if (rotate != 0) pg.Rotate = rotate;
            return pg;
        }
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid()))
        {
            Plan(g, "FLOOR PLAN   SCALE: 1/4\" = 1'-0\"");
            g.Save(); g.IntersectClip(new PdfSharp.Drawing.XRect(901, 51, 150, 30)); g.DrawLine(pen, 0, 0, 1, 1); g.Restore(); // an invisible clipping outline
            var block = new PdfSharp.Drawing.XForm(doc, PdfSharp.Drawing.XUnit.FromPoint(40), PdfSharp.Drawing.XUnit.FromPoint(40));
            using (var bg = PdfSharp.Drawing.XGraphics.FromForm(block)) bg.DrawLine(pen, 0, 0, 40, 40);
            g.DrawImage(block, 1000, 500); g.DrawImage(block, 1000, 600, 80, 80);       // a reused block, once at double size
        }
        // Written directly as PDF operators: a triangle closed only by "h" (no line back to the start).
        doc.Pages[0].Contents.AppendContent().CreateStream("q 0.7 w 950 392 m 1050 392 l 1000 312 l h S Q"u8.ToArray());
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid(90))) Plan(g, "FLOOR PLAN   SCALE: 1/4\" = 1'-0\"");
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid())) { g.ScaleTransform(0.5); Plan(g, "FLOOR PLAN   SCALE: 1/4\" = 1'-0\""); }
        Tabloid();
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid()))
        {
            const double M = 72 / 25.4 / 50; // points per millimetre at 1:50
            g.DrawRectangle(pen, 144, 144, 3000 * M, 2400 * M);
            Dim(g, 144, 144 + 3000 * M, 120, "3000"); Dim(g, 144, 144 + 3000 * M, 330, "3000", true); Dim(g, 400, 400 + 4500 * M, 120, "4500");
            g.DrawString("GROUND FLOOR  1:50", font, PdfSharp.Drawing.XBrushes.Black, 144, 700);
        }
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid()))
        {
            g.DrawRectangle(pen, 144, 144, 200, 100);
            g.DrawString("STAIR DETAIL - NOT TO SCALE   RAMP 1:4", font, PdfSharp.Drawing.XBrushes.Black, 144, 700);
        }
        using (var g = PdfSharp.Drawing.XGraphics.FromPdfPage(Tabloid()))
        {
            g.DrawRectangle(pen, 144, 144, 10 * Q, 6 * Q);
            Dim(g, 144, 144 + 10 * Q, 120, "10'-0\"");                  // one dimension, no scale note
        }
        doc.Save(vector);
    }
    using (var plans = await Blueprint.Open(x => { using var f = File.OpenRead(vector); f.CopyTo(x); }))
    {
        Pt U(double x, double y) => new(x / 1224 * 1000, y / 1224 * 1000); // points to drawing units on a 17" wide page
        var c1 = await plans.Content(1);
        Test($"page 1: {c1.Lines.Count} vector segments and {c1.Text.Count} text runs read", c1.Lines.Count >= 30 && c1.Text.Count >= 5 && !c1.LooksScanned);
        Test("page 1 is 17 in wide", c1.PaperWidthInches == 17);
        Test("room corner snaps exactly to the drawn corner", c1.Lines.Snap(U(146, 142), 3)?.At is Pt k && k.Distance(U(144, 144)) < 0.01);
        Test("closed outlines are closed: the room's left side and the triangle's closing side are read",
            c1.Lines.Near(U(144, 144 + 3 * Q), 0.01).Count > 0 && c1.Lines.Near(U(825, 440), 0.01).Count > 0 && c1.Lines.Near(U(975, 440), 0.01).Count > 0);
        Test("invisible clipping outlines are not read as lines", c1.Lines.Snap(U(902, 52), 3) == null && c1.Lines.Near(U(976, 51), 0.5).Count == 0);
        Test("crossing found where neither line ends", c1.Lines.Snap(U(602, 298), 3) is { Kind: SnapKind.Corner } x1 && x1.At.Distance(U(600, 300)) < 0.01);
        Test("curve end snaps, middle of curve does not", c1.Lines.Snap(U(881, 301), 2)?.At.Distance(U(880, 300)) < 0.01 && c1.Lines.Snap(U(840, 270), 1) == null);
        Test("reused block found at both placements, one drawn double size",
            c1.Lines.Snap(U(1001, 501), 2)?.At.Distance(U(1000, 500)) < 0.01 && c1.Lines.Snap(U(1039, 539), 2)?.At.Distance(U(1040, 540)) < 0.01 &&
            c1.Lines.Snap(U(1079, 679), 2)?.At.Distance(U(1080, 680)) < 0.01 && c1.Lines.Snap(U(1041, 541), 2)?.At.Distance(U(1040, 540)) < 0.01);
        var quarterInch = ScalePresets.Calibration(48, c1.PaperWidthInches);
        var a = c1.Lines.Snap(U(145, 145), 2)!.Value.At; var b = c1.Lines.Snap(U(144 + 10 * Q - 1, 145), 2)!.Value.At;
        Test($"wall between snapped corners measures {Geometry.Measure([a, b], false, quarterInch):0.####} ft (drawn 10')", Math.Abs(Geometry.Measure([a, b], false, quarterInch) - 10) < 0.001m);
        var p1 = ScaleFinder.Propose(c1);
        Test($"page 1 proposes 1/4\" = 1'-0\" with high confidence ({p1.Agree} of {p1.Dimensions.Count} dimensions agree)",
            p1.Calibration?.Ratio == 48 && p1.Confidence == Confidence.High && p1.Agree == 4 && p1.Dimensions.Count == 4 && p1.Notes.Count == 1);
        Test("matched dimension lines run between the extension lines, not past them",
            p1.Dimensions.All(d => Math.Abs((double)d.Ratio - 48) < 0.05) && p1.Dimensions.Any(d => d.A.Distance(U(144, 120)) < 0.05));
        Test("the broken dimension line (text in the gap) is matched", p1.Dimensions.Count(d => Math.Abs(d.A.Y - U(0, 330).Y) < 0.05) == 1);
        Test("the vertical dimension is matched", p1.Dimensions.Any(d => d.Feet == 6 && Math.Abs(d.A.X - d.B.X) < 0.01));

        var c2 = await plans.Content(2);
        var r2 = await plans.Render(2);
        Test("rotated page: read as 11 in wide, matching the rendered page", c2.PaperWidthInches == 11 && r2.Height > r2.Width);
        int inked = 0, tested = 0;
        for (int i = 0; i < c2.Lines.Count; i++)
        {
            if ((c2.Lines.Kind(i) & Linework.Curve) != 0) continue; // a curve piece's chord leaves the curve
            var (s0, s1) = c2.Lines[i]; var mid = new Pt((s0.X + s1.X) / 2, (s0.Y + s1.Y) / 2);
            int px = (int)(mid.X / 1000 * r2.Width), py = (int)(mid.Y / 1000 * r2.Width);
            bool dark = false;
            for (int dy = -2; dy <= 2 && !dark; dy++) for (int dx = -2; dx <= 2 && !dark; dx++)
            {
                int qx = px + dx, qy = py + dy;
                if (qx >= 0 && qy >= 0 && qx < r2.Width && qy < r2.Height && r2.Pixels[(qy * r2.Width + qx) * 4] < 128) dark = true;
            }
            tested++; if (dark) inked++;
        }
        Test($"rotated page: {inked} of {tested} lines read sit on ink in the rendered page", tested > 10 && inked == tested);
        var p2 = ScaleFinder.Propose(c2);
        Test("rotated page proposes 1/4\" = 1'-0\" too", p2.Calibration?.Ratio == 48 && p2.Confidence == Confidence.High);

        var p3 = ScaleFinder.Propose(await plans.Content(3));
        Test($"half-size print: dimensions win over the printed note ({p3.Label}, {p3.Confidence})",
            p3.Calibration?.Ratio == 96 && p3.Confidence == Confidence.Medium && p3.Reasons[0].Contains("0.5 ×"));
        var p4 = ScaleFinder.Propose(await plans.Content(4));
        Test("empty page: no proposal, explained as a possible scan", p4.Calibration == null && (await plans.Content(4)).LooksScanned && p4.Reasons.Any(r => r.Contains("scan")));
        var p5 = ScaleFinder.Propose(await plans.Content(5));
        Test($"metric page: 1:50 note confirmed by millimetre dimensions ({p5.Agree} agree)", p5.Calibration?.Ratio == 50 && p5.Confidence == Confidence.High && p5.Agree == 3);
        var p6 = ScaleFinder.Propose(await plans.Content(6));
        Test("not-to-scale page: no proposal; the ramp slope 1:4 is not read as a scale", p6.Calibration == null && p6.NotToScale && p6.Notes.Count == 0);
        var p7 = ScaleFinder.Propose(await plans.Content(7));
        Test("one matched dimension and no note: too little to propose a scale", p7.Calibration == null && p7.Dimensions.Count == 1);
        Reject("content of a page outside the drawing", () => plans.ContentOf(8));
    }
    using (var practice = await Blueprint.Open(x => { using var f = File.OpenRead(pdf); f.CopyTo(x); }))
    {
        var sample = Documents.Sample(true);
        var traced = sample.Traces.SelectMany(t => t.Points).Distinct().ToList();
        var content = await practice.Content(1);
        int onCorner = traced.Count(pt => content.Lines.Snap(pt, 1.5)?.At.Distance(pt) < 1.5);
        Test($"practice drawing: {content.Lines.Count} lines read; snapping finds the drawn corner at {onCorner} of {traced.Count} worked-example points", content.Lines.Count > 0 && onCorner == traced.Count);
        Eq("worked example unchanged: installed sq ft", sample.Calculate().Area.Installed, 451);
    }
    Console.WriteLine($"{count} checks passed | {clock.ElapsedMilliseconds} ms | process peak working set {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576.0:F1} MiB");
    Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.OSDescription} | .NET {Environment.Version} | synthetic fixture only");
}
finally { Directory.Delete(folder, true); }
