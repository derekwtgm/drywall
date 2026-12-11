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
        dlg.Note("Enter your business and customer names before PDF export. Each project stores its own customer details.");
        dlg.Run(() =>
        {
            var changed = p with { Name = name.Text.Trim(), Address = site.Text.Trim(), Customer = customer.Text.Trim(), Contact = contact.Text.Trim(), Company = company.Text.Trim() };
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
        var standard = d.Choice("Board size, ft", 0, "Custom or current", "4 × 8", "4 × 9", "4 × 10", "4 × 12", "4 × 14", "4 × 16", "4.5 × 12");
        var width = d.Field("Board width, ft", t.Width);
        var length = d.Field("Board length, ft", t.Length);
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
            Terms = new(Number(width), Number(length), Number(waste), Optional(cost), Optional(labour), Number(overhead),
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
            width.Text = i == 7 ? "4.5" : "4"; length.Text = new[] { "", "8", "9", "10", "12", "14", "16", "12" }[i];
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
        var height = d.Field("Wall height, decimal ft", add ? null : t.Height);
        var sides = d.Choice("Boarded faces", t.Sides - 1, "One side", "Both sides");
        var openings = t.Openings.ToList();
        d.Note("Openings are deducted from every boarded face. Add an opening after saving the run.");
        if (openings.Count > 0)
        {
            var list = new ListBox { Height = 110 };
            void Update() => list.ItemsSource = openings.Select(o => $"{o.Count} × opening    {o.Width:G29} by {o.Height:G29} ft").ToArray();
            Update(); d.Add(list);
            var remove = new Button { Content = "Remove selected opening" };
            remove.Click += (_, _) => { if (list.SelectedIndex >= 0) { openings.RemoveAt(list.SelectedIndex); Update(); } };
            d.Add(remove);
        }
        d.Run(() =>
        {
            var changed = t with { Height = Number(height), Sides = sides.SelectedIndex + 1, Openings = openings.ToArray() };
            if (add) Commit(current.Add(changed), "Add wall", changed.Id, true);
            else Commit(current.Replace(changed), "Edit wall", changed.Id);
        });
    }
    Trace GetWall()
    {
        var t = SelectedTrace;
        Rules.Require(t != null && !t.Ceiling, "Select a wall in the list for this page.");
        return t!;
    }
    void Edit(object sender, RoutedEventArgs e) => Guard(() => WallForm(GetWall(), false));
    void AddOpening(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var t = GetWall();
        var d = new Dialog(this, "Deduct openings", "Add");
        var w = d.Field("Opening width, ft");
        var h = d.Field("Opening height, ft");
        var n = d.Field("Number of identical openings", 1);
        d.Note($"Deducted on {t.Sides} face(s). Check that openings fit without overlapping.");
        d.Run(() => Commit(current.Replace(t with { Openings = [.. t.Openings, new(Number(w), Number(h), Integer(n))] }), "Add opening", t.Id));
    });
    void Remove(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var t = SelectedTrace ?? throw new ArgumentException("Select a trace on this page first.");
        if (Ask("Remove this measurement and its opening deductions? Undo (Ctrl+Z) brings it back."))
            Commit(current.Remove(t.Id), t.Ceiling ? "Remove ceiling" : "Remove wall");
    });
    void Reference()
    {
        var d = new Dialog(this, "Calibrate page " + page, "Set scale");
        var length = d.Field("Actual distance between your two points, decimal ft");
        d.Note("Use a known dimension in the same view as your takeoff. Only one scale is supported on each page.");
        var a = draft[0]; var b = draft[1];
        if (!d.Run(() =>
        {
            Calibration c = new(a, b, Number(length));
            var f = c.Factor;
            if (current.Scales.TryGetValue(page, out var old))
            {
                var delta = 100 * (f / old.Factor - 1);
                Rules.Require(Ask($"Linear scale change {delta:+0.00;-0.00;0.00}%. Recalculate all traces on page {page}?"), "Scale unchanged.");
            }
            Commit(current.Calibrate(page, c), $"Calibrate page {page}", null, true);
        })) ClearDraft();
    }
}
