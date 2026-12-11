using Drywall;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Trace = Drywall.Trace;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-CA");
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
var folder = Path.Combine(Path.GetTempPath(), "dep-tests-" + Guid.NewGuid());
Directory.CreateDirectory(folder);
try
{
    string path = Path.Combine(folder, "test.db"), copy = path + ".backup", pdf = Path.Combine(folder, "Practice.pdf");
    Documents.WriteSample(pdf);
    if (args.Contains("--sample")) File.Copy(pdf, "Samples/Practice.pdf", true);
    var p = Documents.Sample(true);
    var e = p.Calculate();
    Eq("feet per drawing unit", p.Scales[1].Factor, .025m);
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
    var two = (wall with { Sides = 2 }).Quantify(p.Scales[1]);
    Eq("two faces opening", two.Deduction, 42);
    Eq("two faces net", two.Net, 662);
    Eq("wall height", (wall with { Height = 9 }).Quantify(p.Scales[1]).Gross, 396);
    Eq("recalibrated ceiling", p.Calibrate(2, p.Scales[2] with { Feet = 6 }).Calculate().Area.Ceiling, 30);
    Calibration one = new(new(0, 0), new(1, 0), 1);
    Eq("diagonal", Geometry.Measure([new(0, 0), new(3, 4)], false, one), 5);
    Eq("concave polygon", Geometry.Measure([new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2)], true, one), 3);
    Reject("crossing polygon", () => Geometry.Measure([new(0, 0), new(2, 2), new(0, 2), new(2, 0)], true, one));
    Reject("zero calibration", () => { _ = new Calibration(new(), new(), 12).Factor; });
    Reject("missing scale", () => (p with { Scales = [] }).Calculate());
    Reject("reversed duplicate", () => p.Add(wall with { Id = Guid.NewGuid(), Points = wall.Points.Reverse().ToArray() }).Calculate());
    Reject("oversized door", () => (wall with { Openings = [new(3, 9, 1)] }).Quantify(one));
    Reject("excessive area", () => (wall with { Openings = [new(4, 8, 12)] }).Quantify(p.Scales[1]));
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
    using (var stream = File.OpenRead(pdf)) store.Save(q, stream);
    var reopened = new Store(path);
    Test("reopen project and recalculate", reopened.Load(p.Id).Calculate() == m);
    Test("customer index", reopened.List().Single().Customer == p.Customer);
    using var memory = new MemoryStream(); reopened.Extract(p.Id, memory);
    Test("original PDF identical", File.ReadAllBytes(pdf).SequenceEqual(memory.ToArray()));
    store.Backup(copy);
    store.Save(q with { Name = "Changed" });
    Test("edit persists", store.Load(p.Id).Name == "Changed");
    var rollback = Store.Restore(copy, path);
    Test("restore project", store.Load(p.Id).Name == p.Name);
    Test("pre-restore safety copy", new Store(rollback).Load(q.Id).Name == "Changed");
    Reject("inconsistent save", () => store.Save(q with { Name = "Not saved", Pages = 0, Scales = [], Drawing = null, Traces = [] }));
    Test("transaction rolled back", store.Load(p.Id).Name == p.Name);
    var badBackup = path + ".broken";
    File.Copy(copy, badBackup);
    using (var db = new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+badBackup+";Pooling=False"))
    {
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE drawing SET sha='broken'";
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
    var open = new Trace(Guid.NewGuid(), 1, false, [new(250, 300), new(500, 300), new(500, 450)], 8, 2, [new(3, 7, 1)]);
    var withOpen = w0.Add(open);
    Test("open wall is not closed", !open.Closed);
    var movedEnd = withOpen.MovePoint(open.Id, 2, new(500, 600));
    var oq = movedEnd.Traces[2].Quantify(w0.Scales[1]);
    Eq("open wall: moved end point length (6.25 + 7.5)", oq.Length, 13.75m);
    Eq("open wall with opening, both sides: deduction kept", oq.Deduction, 42);
    Test("open wall: first point stays put", movedEnd.Traces[2].Points[0] == open.Points[0]);
    Eq("open wall: moved middle point length (3.75 + 6.25)", withOpen.MovePoint(open.Id, 1, new(250, 450)).Traces[2].Quantify(w0.Scales[1]).Length, 10);
    var shortRun = new Trace(Guid.NewGuid(), 1, false, [new(250, 300), new(500, 300)], 8, 1, [new(5, 7, 1)]);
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
    using (var s0 = File.OpenRead(pdf)) undoDb.Save(w0, s0);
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
    Test("project without drawing keeps its details", bare.Customer == "Client Ltd" && bare.Contact == "555-0100" && bare.Address == "1 Main St" && bare.Company == "Example Drywall" && bare.Pages == 0);
    using (var drawingCopy = new MemoryStream())
    {
        up.Extract(fullId, drawingCopy);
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
    RollsBack("upgrade that forgets the record format", [new(2, "incomplete", (db, tx) =>
    {
        using var c = db.CreateCommand(); c.Transaction = tx; c.CommandText = "ALTER TABLE projects ADD COLUMN format INTEGER NOT NULL DEFAULT 1"; c.ExecuteNonQuery();
    })]);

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
    Console.WriteLine($"{count} checks passed | {clock.ElapsedMilliseconds} ms | process peak working set {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576.0:F1} MiB");
    Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.OSDescription} | .NET {Environment.Version} | synthetic fixture only");
}
finally { Directory.Delete(folder, true); }
