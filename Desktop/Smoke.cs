using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
namespace Drywall;

// --smoke: drives the real window on a temporary database in CI. Each step checks
// what was saved to the database, not just what is on screen.
public partial class Main
{
    void SelectedTraceIs(Guid id) => Rules.Require(SelectedTrace?.Id == id, "Unexpected selection in smoke test.");
    static void Sample(Stream s) { using var f = App.SampleStream(); f.CopyTo(s); }
    internal async Task Smoke(string home)
    {
        var sample = Documents.Sample(true);
        await AddPdf(sample, sample.Drawings[0], Sample, fresh: true);
        Rules.Require(Plan.Source != null && Rows.Items.Count == 1 && current.Calculate().Area.Installed == 451, "First page smoke failed.");
        Commit(current with { Terms = current.Terms with { Tax = 0 } }, "Set tax", pageless: true);
        var id = current.Id; Reset();
        await LoadProject(store.Load(id));
        await Turn(2);
        Rules.Require(page == 2 && SelectedTrace?.Ceiling == true && Plan.Source != null, "Second page smoke failed.");
        var ceiling = SelectedTrace!;
        Pt corner = ceiling.Points[0];
        Pt moved = corner with { X = corner.X + 20 };
        SaveMovedPoint(ceiling, 0, moved);
        var updated = store.Load(id);
        Rules.Require(updated.Traces.Single(t => t.Id == ceiling.Id).Points[0] == moved
            && updated.Calculate().Area.Ceiling != 120, "Ceiling point edit was not saved.");
        await Turn(1);
        var wall = SelectedTrace!;
        var opening = wall.Openings.Single();
        SaveMovedPoint(wall, 0, wall.Points[0] with { X = wall.Points[0].X + 10 });
        var updatedWall = store.Load(id).Traces.Single(t => t.Id == wall.Id);
        Rules.Require(updatedWall.Points[0] == updatedWall.Points[^1] && updatedWall.Points[0] != wall.Points[0]
            && updatedWall.Openings.Single() == opening, "Closed wall point edit lost closure or opening deductions.");
        // Undo and redo a removal, as a user would, and confirm what is saved.
        var before = store.Load(id).Calculate().Area.Installed;
        SelectedTraceIs(wall.Id);
        Commit(current.Remove(wall.Id), "Remove wall");
        Rules.Require(store.Load(id).Traces.All(t => t.Id != wall.Id) && history.UndoLabel == "Remove wall", "Removing the wall was not saved.");
        await Step(true);
        Rules.Require(store.Load(id).Calculate().Area.Installed == before && current.Traces.Any(t => t.Id == wall.Id), "Undo did not restore the removed wall.");
        await Step(false);
        Rules.Require(store.Load(id).Traces.All(t => t.Id != wall.Id), "Redo did not remove the wall again.");
        await Step(true);

        // 0.3.0 • units: display changes, quantities do not.
        var reference = current.Calculate();
        Commit(current with { Units = UnitSystem.Metric }, "Units", pageless: true);
        Rules.Require(Headline.Text.EndsWith(" m²") && store.Load(id).Units == UnitSystem.Metric && store.Load(id).Calculate() == reference, "Metric display failed.");
        Commit(current with { Units = UnitSystem.Imperial }, "Units", pageless: true);
        Rules.Require(Headline.Text.EndsWith(" sq ft"), "Imperial display failed.");

        // 0.3.0 • sharp zoom: zoomed in, the visible part is re-rendered at screen resolution.
        FitPage(); Work.UpdateLayout();
        Zoom(10, new Point(Viewport.ViewportWidth / 2, Viewport.ViewportHeight / 2)); Work.UpdateLayout();
        Rules.Require(await Sharpen() && Detail.Source is BitmapSource sharp && sharp.PixelWidth > 0 && Detail.Width < Sheet.Width, "Sharp zoom did not render the visible region.");
        FitPage();
        Rules.Require(Detail.Source == null, "Sharp zoom detail not cleared when zooming out.");

        // 0.3.0 • scale preset from the PDF's page size (the practice sheet is 1000 × 750 pt).
        var (w, h) = drawing!.PageInches(2);
        Rules.Require(Math.Abs(w - 1000m / 72) < 0.001m && Math.Abs(h - 750m / 72) < 0.001m, "PDF page size not read on Windows.");
        await Turn(2);
        var beforePreset = current.Calculate().Area.Ceiling;
        Commit(current.Calibrate(sheet, 2, ScalePresets.Calibration(48, w)), "Scale preset, page 2", null, true);
        Rules.Require(store.Load(id).PageScale(sheet, 2)!.Calibration.Ratio == 48 && current.Calculate().Area.Ceiling != beforePreset, "Scale preset was not saved.");
        await Step(true);
        Rules.Require(store.Load(id).Calculate().Area.Ceiling == beforePreset, "Undo of scale preset failed.");

        // 0.3.0 • scale area: a detail at another scale on page 1.
        await Turn(1);
        var area = new Scale(Guid.NewGuid(), sheet, 1, "Detail 3", new(new(800, 600), new(900, 600), 2), new(800, 600), new(990, 740));
        Commit(current.AddScaleArea(area), "Add scale area", area.Id, true);
        var inside = new Trace(Guid.NewGuid(), 1, false, [new(820, 620), new(920, 620)], 8, 1, [], sheet);
        var withDetail = current.Calculate().Area.Installed;
        Commit(current.Add(inside), "Add wall", inside.Id, true);
        Rules.Require(store.Load(id).Calculate().Area.Installed == withDetail + 16 && Rows.Items.Count >= 3, "Scale area measurement failed.");
        await Step(true); await Step(true);
        Rules.Require(store.Load(id).Scales.All(s => s.Id != area.Id), "Undo of scale area failed.");

        // 0.4.0 • the page's vector lines and text, snapping, and the proposed scale.
        for (int i = 0; i < 200 && content == null; i++) await Task.Delay(50);
        Rules.Require(content != null && content.Lines.Count > 0 && content.Text.Count > 0, "Page lines and text were not read on Windows.");
        Begin(Mode.Wall);
        Rules.Require(Snapped(new(252, 182)).Distance(new(250, 180)) < 0.01, "Click did not snap to the drawn wall corner.");
        Hover(new Point(252 * zoom, 182 * zoom));
        Rules.Require(hover is { Kind: SnapKind.End } && Overlay.Children.Count > 0, "Snap marker not shown.");
        SnapBox.IsChecked = false;
        Rules.Require(Snapped(new(252, 182)) == new Pt(252, 182), "Snap off still moved the click.");
        SnapBox.IsChecked = true; ClearDraft();
        var proposal = ScaleFinder.Propose(content!);
        evidence = proposal; Draw(); evidence = null; Draw();
        Rules.Require(proposal.Dimensions.Any(d => d.Feet == 12) && proposal.Calibration == null, "Practice drawing proposal not as expected.");

        // 0.3.0 • several PDFs and a revision.
        var first = sheet;
        var totals = current.Calculate();
        await AddPdf(current, null, Sample, name: "Second set.pdf");
        Rules.Require(current.Drawings.Length == 2 && sheet != first && Sheets.Items.Count == 2 && store.Load(id).Drawings.Length == 2, "Adding a second PDF failed.");
        await Show(first, 1);
        Rules.Require(sheet == first && current.On(sheet, 1).Any(), "Switching drawings failed.");
        await ReviseWith(Sample, "Practice rev B.pdf", confirm: false);
        var saved = store.Load(id);
        Rules.Require(saved.FindDrawing(first)!.Superseded && saved.NeedsReview > 0 && saved.Calculate() == totals && sheet != first
            && Sheets.Items.Count == 3, "Replacing with a revision failed.");
        Rules.Require(Rows.Items.Cast<System.Windows.Controls.ListBoxItem>().Any(r => r.Content?.ToString()?.StartsWith("⚠") == true), "Re-check marks not shown.");
        var revision = sheet;
        await Show(first, 1);
        Rules.Require(ViewOnly && !WallButton.IsEnabled && !current.On(sheet, 1).Any(), "Superseded drawing is not view-only.");
        await Show(revision, 1);
        foreach (var item in current.Traces.Where(t => t.Review).Select(t => t.Id).Concat(current.Scales.Where(s => s.Review).Select(s => s.Id)).ToList())
            Commit(current.MarkChecked(item), "Mark checked");
        Rules.Require(store.Load(id).NeedsReview == 0, "Mark checked was not saved.");

        // Export and back up twice to the same names: the second time must replace the file.
        string pdf = Path.Combine(home, "estimate.pdf"), backup = Path.Combine(home, "smoke.depbackup");
        Documents.Export(current, pdf, store.FileName);
        var stamp = File.GetLastWriteTimeUtc(pdf);
        File.SetLastWriteTimeUtc(pdf, stamp.AddDays(-1));
        Documents.Export(current, pdf, store.FileName);
        Rules.Require(File.GetLastWriteTimeUtc(pdf) > stamp.AddDays(-1), "Export did not replace the existing PDF.");
        store.Backup(backup);
        Commit(current with { Name = "Smoke backup two" }, "Rename", pageless: true);
        store.Backup(backup);
        var fromBackup = new Store(backup).Load(id);
        Rules.Require(fromBackup.Name == "Smoke backup two" && fromBackup.Drawings.Length == 3, "Backup did not replace the existing file with every drawing.");
    }
}
