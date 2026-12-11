using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Drywall.Dialog;
namespace Drywall;

public partial class Main
{
    void Create(object sender, RoutedEventArgs e) => ProjectForm(new(), true);
    void Details(object sender, RoutedEventArgs e) => ProjectForm(current, false);
    void ProjectForm(Project p, bool fresh)
    {
        if (!Discard()) return;
        var dlg = new Dialog(this, fresh ? "New project" : "Project details");
        var name = dlg.Field("Project name  •  required", p.Name);
        var site = dlg.Field("Site address", p.Address, 105);
        var company = dlg.Field("Your business name", p.Company, 65);
        var customer = dlg.Field("Customer name", p.Customer);
        var contact = dlg.Field("Customer email or phone", p.Contact);
        var units = dlg.Choice("Show lengths and areas in", (int)p.Units, "Feet and inches, square feet", "Metres, square metres");
        dlg.Note("Units change only what you see and the customer PDF. Measurements are kept exactly, so switching back and forth changes nothing. Rates stay per square foot. You can type feet-and-inches or metric in either mode.");
        dlg.Note("Enter your business and customer names before PDF export. Each project stores its own customer details.");
        dlg.Run(() =>
        {
            var changed = p with { Name = name.Text.Trim(), Address = site.Text.Trim(), Customer = customer.Text.Trim(), Contact = contact.Text.Trim(), Company = company.Text.Trim(), Units = (UnitSystem)units.SelectedIndex };
            if (!fresh) { Commit(changed, "Edit project details", pageless: true); return; }
            store.Save(changed);
            Reset(); current = changed; Refresh();
        });
    }
    void PricingDialog(object sender, RoutedEventArgs e)
    {
        var t = current.Terms; var p = current.Profile;
        var d = new Dialog(this, "Board & pricing", "Apply", 555);
        var method = d.Choice("Selling method", (int)t.Method, "Level 4 selling rate  •  labour only", "Target margin on selling price", "Markup on cost");
        var scope = d.Choice("Include in price", t.Supply ? 1 : 0, "Finishing labour only", "Finishing labour + board supply");
        var rate = d.Field("Level 4 selling rate  /  installed sq ft, CAD", p.FinishRate);
        var profit = d.Field("Target margin or markup, %", t.Profit);
        var tax = d.Field("Tax, %  •  required to export, enter 0 if appropriate", t.Tax);
        var labour = d.Field("Internal finishing labour cost  /  installed sq ft, CAD", t.LabourCost);
        var cost = d.Field("Board cost  /  sheet, CAD", t.SheetCost);
        var overhead = d.Field("Overhead on included direct costs, %", t.Overhead);
        d.Note("Sheet count is preliminary. Verify cuts and layout before ordering.");
        var standard = d.Choice("Board size", 0, "Custom or current", "4 × 8", "4 × 9", "4 × 10", "4 × 12", "4 × 14", "4 × 16", "4.5 × 12");
        var width = d.LengthField("Board width", t.Width, U);
        var length = d.LengthField("Board length", t.Length, U);
        var waste = d.Field("Waste allowance, %", t.Waste);
        d.Note("Schedule: weeks = installed area ÷ (crew size × production per person). Leave both production figures blank to skip the schedule.");
        var crew = d.Field("Finishing crew size, people", p.Crew);
        var low = d.Field("Low production, sq ft per person per week", p.LowPerPerson);
        var high = d.Field("High production, sq ft per person per week", p.HighPerPerson);
        var preview = d.Note("");
        preview.Foreground = (Brush)FindResource("Teal");
        Project Read() => current with
        {
            Profile = new(Integer(crew), Optional(low), Optional(high), Number(rate)),
            Terms = new(Length(width), Length(length), Number(waste), Optional(cost), Optional(labour), Number(overhead),
                Number(profit), Optional(tax), (Pricing)method.SelectedIndex, scope.SelectedIndex == 1)
        };
        void Preview()
        {
            try
            {
                var q = Read().Calculate();
                preview.Text = $"{q.Sheets:N0} sheets   /   Subtotal {Cash(q.Subtotal)}   /   Total {Cash(q.Total)}";
            }
            catch (Exception ex) { preview.Text = ex.Message; }
        }
        void Mode()
        {
            bool fixedRate = method.SelectedIndex == 0;
            if (fixedRate) scope.SelectedIndex = 0;
            scope.IsEnabled = profit.IsEnabled = !fixedRate; rate.IsEnabled = fixedRate;
            Preview();
        }
        standard.SelectionChanged += (_, _) =>
        {
            int i = standard.SelectedIndex;
            if (i <= 0) return;
            // Board sizes are nominal feet even in metric projects, so they are written in feet.
            width.Text = i == 7 ? "4' 6\"" : "4'"; length.Text = new[] { "", "8'", "9'", "10'", "12'", "14'", "16'", "12'" }[i];
        };
        foreach (var box in new[] { rate, profit, tax, labour, cost, overhead, width, length, waste, crew, low, high })
            box.TextChanged += (_, _) => Preview();
        scope.SelectionChanged += (_, _) => Preview();
        method.SelectionChanged += (_, _) => Mode();
        Mode(); d.Run(() => Commit(Read(), "Change board & pricing", pageless: true));
    }
    void WallForm(Trace t, bool add)
    {
        var d = new Dialog(this, add ? "Wall run" : "Edit wall run");
        var height = d.LengthField("Wall height", add ? null : t.Height, U);
        var sides = d.Choice("Boarded faces", t.Sides - 1, "One side", "Both sides");
        var openings = t.Openings.ToList();
        d.Note("Openings are deducted from every boarded face. Add an opening after saving the run.");
        if (openings.Count > 0)
        {
            var list = new ListBox { Height = 110 };
            void Update() => list.ItemsSource = openings.Select(o => $"{o.Count} × opening    {Units.Length(o.Width, U)} by {Units.Length(o.Height, U)}").ToArray();
            Update(); d.Add(list);
            var remove = new Button { Content = "Remove selected opening" };
            remove.Click += (_, _) => { if (list.SelectedIndex >= 0) { openings.RemoveAt(list.SelectedIndex); Update(); } };
            d.Add(remove);
        }
        d.Run(() =>
        {
            var changed = t with { Height = Length(height), Sides = sides.SelectedIndex + 1, Openings = openings.ToArray() };
            if (add) Commit(current.Add(changed), "Add wall", changed.Id, true);
            else Commit(current.Replace(changed), "Edit wall", changed.Id);
        });
    }
    Trace GetWall()
    {
        var t = SelectedTrace;
        Rules.Require(t != null && !t.Ceiling, "Select a wall in the list for this page.");
        Rules.Require(!ViewOnly, "This is a superseded revision. Open the current revision to edit.");
        return t!;
    }
    void Edit(object sender, RoutedEventArgs e) => Guard(() => WallForm(GetWall(), false));
    void AddOpening(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var t = GetWall();
        var d = new Dialog(this, "Deduct openings", "Add");
        var w = d.LengthField("Opening width", null, U);
        var h = d.LengthField("Opening height", null, U);
        var n = d.Field("Number of identical openings", 1);
        d.Note($"Deducted on {t.Sides} face(s). Check that openings fit without overlapping.");
        d.Run(() => Commit(current.Replace(t with { Openings = [.. t.Openings, new(Length(w), Length(h), Integer(n))] }), "Add opening", t.Id));
    });
    void Remove(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (SelectedArea is Scale area)
        {
            var without = current.RemoveScaleArea(area.Id);
            if (Ask($"Remove the scale area \"{area.Name}\"?")) Commit(without, "Remove scale area");
            return;
        }
        var t = SelectedTrace ?? throw new ArgumentException("Select a trace on this page first.");
        if (Ask("Remove this measurement and its opening deductions? Undo (Ctrl+Z) brings it back."))
            Commit(current.Remove(t.Id), t.Ceiling ? "Remove ceiling" : "Remove wall");
    });
    void MarkChecked(object sender, RoutedEventArgs e) => Guard(() =>
    {
        Guid? id = SelectedTrace?.Review == true ? SelectedTrace.Id : SelectedArea?.Review == true ? SelectedArea.Id : null;
        Rules.Require(id != null, "Select an item marked ⚠ first.");
        Commit(current.MarkChecked(id!.Value), "Mark checked", id);
    });

    // Two-click calibration. Inside a scale area it sets that area's scale; outside
    // all areas it sets the page scale; a pair split across an area edge is refused.
    void Reference()
    {
        var a = draft[0]; var b = draft[1];
        Scale? target = pendingArea;
        if (target != null)
            Rules.Require(target.Contains(a) && target.Contains(b), $"Click both points inside \"{target.Name}\".");
        else
        {
            foreach (var area in current.Areas(sheet, page))
            {
                int inside = (area.Contains(a) ? 1 : 0) + (area.Contains(b) ? 1 : 0);
                if (inside == 2) target = area;
                Rules.Require(inside != 1, $"One point is inside \"{area.Name}\" and one is outside. Click both inside or both outside.");
            }
        }
        string what = target == null ? $"page {page}" : $"\"{target.Name}\"";
        var d = new Dialog(this, "Calibrate " + what, "Set scale");
        var length = d.LengthField("Actual distance between your two points", null, U);
        d.Note(target == null
            ? "Use a known dimension in the main view. For a detail at another scale, draw a Scale area first."
            : "This scale applies to measurements drawn completely inside the area.");
        if (!d.Run(() =>
        {
            Calibration c = new(a, b, Length(length));
            var f = c.Factor;
            if (pendingArea != null)
            {
                Commit(AddArea(pendingArea with { Calibration = c }), "Add scale area", pendingArea.Id, true);
                return;
            }
            var old = target?.Calibration ?? current.PageScale(sheet, page)?.Calibration;
            if (old != null)
            {
                var delta = 100 * (f / old.Factor - 1);
                Rules.Require(Ask($"Linear scale change {delta:+0.00;-0.00;0.00}%. Recalculate every measurement that uses the scale of {what}?"), "Scale unchanged.");
            }
            var next = target == null ? current.Calibrate(sheet, page, c) : current.Recalibrate(target.Id, c);
            Commit(next, $"Calibrate {what}", target?.Id, true);
        })) ClearDraft();
    }
    // Adding an area around existing measurements changes their scale, so ask first.
    Project AddArea(Scale area)
    {
        var next = current.AddScaleArea(area);
        int inside = current.On(sheet, page).Count(t => t.Points.All(area.Contains));
        Rules.Require(inside == 0 || Ask($"{inside} existing measurement(s) lie inside \"{area.Name}\" and will now use its scale. Continue?"), "Scale area not added.");
        return next;
    }
    void ScalePreset(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (drawing == null || ViewOnly || !Discard()) return;
        var (w, h) = drawing.PageInches(page);
        var areas = current.Areas(sheet, page).ToList();
        var d = new Dialog(this, $"Scale preset   •   page {page}", "Apply", 520);
        var target = d.Choice("Apply to", 0, [$"Whole page {page}", .. areas.Select(a => $"Scale area \"{a.Name}\"")]);
        var presets = ScalePresets.All.ToList();
        var choice = d.Choice("Drawing scale", Math.Max(0, presets.FindIndex(x => x.Ratio == 48)), presets.Select(x => x.Label).ToArray());
        d.Note($"This page is stored as {w:0.##} × {h:0.##} in ({w * 25.4m:0} × {h * 25.4m:0} mm). A preset is only right if the PDF is at its full printed size. " +
               "Sets printed half size, or reduced to fit, need two-click calibration instead. Use Check scale on a printed dimension afterwards.");
        d.Run(() =>
        {
            var c = ScalePresets.Calibration(presets[choice.SelectedIndex].Ratio, w);
            if (target.SelectedIndex == 0) Commit(current.Calibrate(sheet, page, c), $"Scale preset, page {page}", null, true);
            else Commit(current.Recalibrate(areas[target.SelectedIndex - 1].Id, c), "Scale preset, area", areas[target.SelectedIndex - 1].Id, true);
            Status.Text = $"Scale set to {presets[choice.SelectedIndex].Label}   •   Now use Check scale on a printed dimension";
        });
    });
    void AreaForm()
    {
        var (a, b) = (draft[0], draft[1]);
        var d = new Dialog(this, "New scale area", "Next", 520);
        var name = d.Field("Name, e.g. Detail 3 or Section A", $"Detail {current.Areas(sheet, page).Count() + 1}", 40);
        var presets = ScalePresets.All.ToList();
        var choice = d.Choice("Scale of this area", 0, ["Calibrate with two clicks inside the area", .. presets.Select(x => x.Label)]);
        d.Note("Measurements drawn completely inside this rectangle use its scale. Traces cannot cross its edge.");
        bool clicks = false;
        if (!d.Run(() =>
        {
            Rules.Require(Math.Abs(a.X - b.X) > 1 && Math.Abs(a.Y - b.Y) > 1, "Draw a larger rectangle.");
            var placeholder = new Calibration(a, b, 1);
            var area = new Scale(Guid.NewGuid(), sheet, page, name.Text.Trim(), placeholder, a, b);
            if (choice.SelectedIndex == 0)
            {
                _ = current.AddScaleArea(area); // check overlaps now, before asking for clicks
                pendingArea = area; clicks = true;
                return;
            }
            var c = ScalePresets.Calibration(presets[choice.SelectedIndex - 1].Ratio, drawing!.PageInches(page).Width);
            Commit(AddArea(area with { Calibration = c }), "Add scale area", area.Id, true);
        })) { ClearDraft(); return; }
        if (clicks)
        {
            var keep = pendingArea;
            draft.Clear(); mode = Mode.Scale; pendingArea = keep; Tools(); Draw();
        }
    }
    void VerifyScale()
    {
        var (a, b) = (draft[0], draft[1]);
        var scale = current.ScaleFor(sheet, page, [a, b]);
        var d = new Dialog(this, "Check scale", "Check", 500);
        var known = d.LengthField("Dimension printed on the drawing between your two points", null, U);
        d.Note($"Checking {(scale.WholePage ? $"the page {page} scale" : $"the scale of \"{scale.Name}\"")}: {Describe(scale.Calibration)}.");
        ScaleCheck? result = null;
        if (!d.Run(() => result = ScaleCheck.Of(scale.Calibration, a, b, Length(known)))) { ClearDraft(); return; }
        var r = result!;
        string summary = $"Measured {Units.Length(r.Measured, U)} against the printed {Units.Length(r.Known, U)}: {r.PercentOff:+0.00;-0.00;0.00}% off.";
        ClearDraft();
        if (Math.Abs(r.PercentOff) <= 0.5m)
        {
            MessageBox.Show(this, summary + "\n\nWithin 0.5%. Clicking accuracy at this zoom is usually the larger error.", "Scale check");
            Status.Text = "Scale check: " + summary;
            return;
        }
        if (Ask(summary + "\n\nRecalibrate this scale from these two points and the printed dimension? Every measurement that uses it will be recalculated."))
        {
            Calibration c = new(a, b, r.Known);
            Commit(scale.WholePage ? current.Calibrate(sheet, page, c) : current.Recalibrate(scale.Id, c), "Recalibrate from scale check", scale.WholePage ? null : scale.Id);
        }
        Status.Text = "Scale check: " + summary;
    }
}
