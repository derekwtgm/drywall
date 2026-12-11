using System.Windows.Media.Imaging;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Drywall;

public partial class Main : Window
{
    readonly Store store;
    readonly History history = new();
    Project current = new();
    Blueprint? drawing;   // the open PDF, if any
    Guid sheet;           // which of the project's drawings is open
    int page = 1;
    double ratio = 1;
    int baseWidth;        // pixel width of the whole-page render
    bool busy, filling;
    public Main(Store db)
    {
        store = db; InitializeComponent(); Reset();
        if (db.UpgradeCopy != null)
            Status.Text = $"Saved projects upgraded for version 0.4.0   •   Copy of the earlier database kept at {db.UpgradeCopy}";
    }
    DrawingFile? OpenDrawing => current.FindDrawing(sheet);
    bool ViewOnly => OpenDrawing?.Superseded == true;
    UnitSystem U => current.Units;
    void Reset()
    {
        drawing?.Dispose(); drawing = null; Plan.Source = null; ClearDetail(); content = null; contentGeneration++;
        current = new(); sheet = Guid.Empty; page = 1; history.Clear(); UpdateUndo();
        ClearDraft(); Rows.Items.Clear();
        Work.Visibility = Visibility.Collapsed; Welcome.Visibility = Visibility.Visible;
        ExportButton.IsEnabled = false; Status.Text = "Local storage ready   •   Saved projects are under Projects";
    }
    void OnClose(object? sender, CancelEventArgs e)
    {
        if (busy || !Discard()) { e.Cancel = true; return; }
        drawing?.Dispose(); drawing = null;
    }
    bool Ask(string message) => MessageBox.Show(this, message, "Drywall Estimator Pro", MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    void Error(Exception ex) => MessageBox.Show(this, ex.Message, "Please check", MessageBoxButton.OK, MessageBoxImage.Warning);
    void Guard(Action action) { try { action(); } catch (Exception ex) { Error(ex); } }
    async Task Run(string status, Func<Task> action)
    {
        if (busy) return;
        busy = true; Root.IsEnabled = false; Status.Text = status;
        try { await action(); }
        catch (Exception ex) { Status.Text = "Action could not be completed."; Error(ex); }
        finally { busy = false; Root.IsEnabled = true; }
    }
    // Every saved change to the open project goes through here so it can be undone.
    void Commit(Project p, string label, Guid? select = null, bool clear = false, bool pageless = false)
    {
        var before = current;
        store.Save(p);
        if (before.Id == p.Id) history.Record(label, before, p, pageless ? null : page, pageless ? null : sheet);
        current = p;
        if (clear) ClearDraft();
        Refresh(select);
    }
    void UpdateUndo()
    {
        UndoButton.IsEnabled = history.CanUndo; RedoButton.IsEnabled = history.CanRedo;
        UndoButton.ToolTip = history.CanUndo ? $"Undo: {history.UndoLabel}   (Ctrl+Z)" : "Nothing to undo";
        RedoButton.ToolTip = history.CanRedo ? $"Redo: {history.RedoLabel}   (Ctrl+Y)" : "Nothing to redo";
    }
    async void UndoChange(object sender, RoutedEventArgs e) => await Step(true);
    async void RedoChange(object sender, RoutedEventArgs e) => await Step(false);
    async Task Step(bool undo)
    {
        if (busy || !(undo ? history.CanUndo : history.CanRedo) || !Discard()) return;
        Change c;
        try { c = undo ? history.Undo(current) : history.Redo(current); }
        catch (Exception ex) { UpdateUndo(); Error(ex); return; }
        var target = undo ? c.Before : c.After;
        try { store.Save(target); }
        catch (Exception ex) { history.Revert(c, undo); UpdateUndo(); Error(ex); return; }
        current = target;
        if (c.Drawing is Guid d && c.Page is int at && (d != sheet || at != page) && current.FindDrawing(d) is DrawingFile f && at <= f.Pages)
            await Run("Rendering page…", () => d == sheet ? Turn(at) : Show(d, at));
        else Refresh();
        Status.Text = (undo ? "Undone: " : "Redone: ") + c.Label + "   •   Saved locally";
    }
    async void Practice(object sender, RoutedEventArgs e) => await Example(false);
    async void Worked(object sender, RoutedEventArgs e) => await Example(true);
    async Task Example(bool worked)
    {
        if (!Discard()) return;
        var p = Documents.Sample(worked);
        await Run("Loading practice drawing…", () => AddPdf(p, p.Drawings[0], s => { using var f = App.SampleStream(); f.CopyTo(s); }, fresh: true));
    }
    async void Projects(object sender, RoutedEventArgs e)
    {
        if (!Discard()) return;
        await Run("Opening project list…", async () =>
        {
            var d = new Dialog(this, "Saved projects", "Open", 650);
            var search = d.Field("Search by project or customer");
            var entries = store.List();
            var list = new ListBox { Height = 210 };
            d.Add(list);
            void Filter()
            {
                list.ItemsSource = entries.Where(x => x.ToString().Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                list.SelectedIndex = 0;
            }
            Filter(); search.TextChanged += (_, _) => Filter();
            var home = new Button { Content = "Back to start   /   practice drawings" };
            home.Click += (_, _) => { d.DialogResult = false; Reset(); };
            d.Add(home);
            Project? selected = null;
            if (d.Run(() => selected = store.Load(((Entry?)list.SelectedItem ?? throw new ArgumentException("Choose a saved project.")).Id)))
                await LoadProject(selected!);
            else Status.Text = "Local projects";
        });
    }
    static Action<Stream> FromFile(string file) => dest =>
    {
        using var input = File.OpenRead(file);
        Rules.Require(input.Length <= Store.MaxBytes, "Choose a PDF up to 512 MiB.");
        input.CopyTo(dest);
    };
    string? PickPdf()
    {
        var pick = new OpenFileDialog { Filter = "PDF drawing|*.pdf" };
        return pick.ShowDialog(this) == true ? pick.FileName : null;
    }
    // Add PDF: another drawing set for this project. Earlier drawings are kept.
    async void Import(object sender, RoutedEventArgs e)
    {
        if (!Discard() || PickPdf() is not string file) return;
        await Run("Importing drawing and checking page 1…", () => AddPdf(current, null, FromFile(file), name: Path.GetFileName(file)));
    }
    // Stores a new PDF in the project and opens it. fresh: the project itself is new.
    internal async Task AddPdf(Project p, DrawingFile? listed, Action<Stream> source, bool fresh = false, string? name = null)
    {
        Blueprint? next = await Blueprint.Open(source);
        try
        {
            var first = await next.Render(1);
            DrawingFile d;
            if (listed != null)
            {
                Rules.Require(listed.Pages == next.Count, "Unexpected drawing page count.");
                d = listed;
            }
            else
            {
                d = new DrawingFile(Guid.NewGuid(), name ?? "Drawing.pdf", next.Count);
                p = p.AddDrawing(d);
            }
            var bytes = next.Bytes;
            await Task.Run(() => store.Save(p, (d.Id, bytes)));
            if (fresh) Reset();
            history.Clear(); // a stored PDF cannot be undone
            current = p;
            Swap(next, d.Id, 1, first); next = null;
            Status.Text = $"Added {d.Name}   •   {d.Pages} page(s)   •   Undo history starts again after adding a drawing";
        }
        finally { next?.Dispose(); }
    }
    // Replace with revision: the takeoff moves to the new PDF and is marked for re-checking.
    async void Revise(object sender, RoutedEventArgs e)
    {
        if (drawing == null || ViewOnly || !Discard() || PickPdf() is not string file) return;
        await Run("Importing the revision…", () => ReviseWith(FromFile(file), Path.GetFileName(file), confirm: true));
    }
    internal async Task ReviseWith(Action<Stream> source, string name, bool confirm)
    {
        Blueprint? next = await Blueprint.Open(source);
        try
        {
            var old = OpenDrawing!;
            var d = new DrawingFile(Guid.NewGuid(), name, next.Count);
            var bp = next;
            var p = current.ReplaceDrawing(old.Id, d, pg => bp.PageInches(pg).Width);
            p.Calculate();
            int moved = current.Traces.Count(t => t.Drawing == old.Id), scales = current.Scales.Count(s => s.Drawing == old.Id);
            if (confirm && !Ask($"Replace {old.Name} (rev {old.Revision}, {old.Pages} pages) with {name} ({d.Pages} pages)?\n\n" +
                $"{moved} measurement(s) and {scales} scale(s) move to the same page numbers on the revision and are marked ⚠ for re-checking. " +
                "Preset scales are recalculated for the new paper size. The earlier PDF is kept as a superseded revision you can still view.")) return;
            var target = Math.Min(page, d.Pages);
            var first = await next.Render(target);
            var bytes = next.Bytes;
            await Task.Run(() => store.Save(p, (d.Id, bytes)));
            history.Clear();
            current = p; Swap(next, d.Id, target, first); next = null;
            Status.Text = $"Revision {OpenDrawing!.Revision} added   •   {current.NeedsReview} item(s) to re-check (⚠)   •   Undo history starts again";
        }
        finally { next?.Dispose(); }
    }
    async void RemovePdf(object sender, RoutedEventArgs e)
    {
        if (OpenDrawing is not DrawingFile d || !Discard()) return;
        try
        {
            var p = current.RemoveDrawing(d.Id);
            if (!Ask($"Remove {d.Name}{(d.Superseded ? " (superseded revision)" : "")} and its scales from this project? This cannot be undone.")) return;
            store.Save(p); history.Clear(); current = p;
        }
        catch (Exception ex) { Error(ex); return; }
        var other = current.Live.FirstOrDefault() ?? current.Drawings.FirstOrDefault();
        if (other != null) await Run("Opening drawing…", () => Show(other.Id, 1));
        else { drawing?.Dispose(); drawing = null; sheet = Guid.Empty; Plan.Source = null; ClearDetail(); Refresh(); }
    }
    async Task LoadProject(Project p)
    {
        var first = p.Live.FirstOrDefault() ?? p.Drawings.FirstOrDefault();
        if (first == null) { Reset(); current = p; Refresh(); return; }
        Blueprint? next = await Blueprint.Open(s => store.Extract(p.Id, first.Id, s));
        try
        {
            Rules.Require(next.Count == first.Pages, "Unexpected drawing page count.");
            var r = await next.Render(1);
            Reset(); current = p;
            Swap(next, first.Id, 1, r); next = null;
        }
        finally { next?.Dispose(); }
    }
    // Opens another of the project's drawings.
    async Task Show(Guid id, int target)
    {
        var d = current.FindDrawing(id) ?? throw new ArgumentException("That drawing is no longer in the project.");
        Blueprint? next = await Blueprint.Open(s => store.Extract(current.Id, id, s));
        try
        {
            Rules.Require(next.Count == d.Pages, "Unexpected drawing page count.");
            var r = await next.Render(Math.Clamp(target, 1, d.Pages));
            Swap(next, id, Math.Clamp(target, 1, d.Pages), r); next = null;
        }
        finally { next?.Dispose(); }
    }
    void Swap(Blueprint next, Guid id, int target, Raster first)
    {
        if (!ReferenceEquals(drawing, next)) drawing?.Dispose();
        drawing = next; sheet = id; page = target;
        ShowRaster(first);
        ClearDraft();
        Refresh(); Work.UpdateLayout(); FitPage();
    }
    void ShowRaster(Raster r)
    {
        ClearDetail();
        Plan.Source = ImageOf(r); ratio = r.Ratio; baseWidth = r.Width;
        LoadContent();
    }
    async void SheetChosen(object sender, SelectionChangedEventArgs e)
    {
        if (filling || (Sheets.SelectedItem as ComboBoxItem)?.Tag is not Guid id || id == sheet) return;
        if (!Discard()) { Refresh(); return; }
        await Run("Opening drawing…", () => Show(id, 1));
    }
    async void Backup(object sender, RoutedEventArgs e)
    {
        var d = new SaveFileDialog { Filter = "Project backup|*.depbackup", FileName = $"Drywall-{DateTime.Now:yyyyMMdd-HHmmss}.depbackup" };
        if (d.ShowDialog(this) == true) await Run("Backing up saved projects and original drawings…", async () =>
        {
            var file = d.FileName;
            await Task.Run(() => store.Backup(file)); Status.Text = "Backup saved   •   " + file;
        });
    }
    async void Restore(object sender, RoutedEventArgs e)
    {
        if (!Discard()) return;
        var d = new OpenFileDialog { Filter = "Project backup|*.depbackup" };
        if (d.ShowDialog(this) == true && Ask("Replace ALL saved projects with this backup? The current database will be kept as a separate safety copy. Only use your own trusted backups."))
        {
            await Run("Checking backup and drawings…", async () =>
            {
                var copy = await Task.Run(() => Store.Restore(d.FileName, store.FileName));
                Reset(); Status.Text = "Restored. Open Projects. Previous database saved at " + copy;
                MessageBox.Show(this, Status.Text, "Restore complete");
            });
        }
    }
    void Export(object sender, RoutedEventArgs e) => Guard(() =>
    {
        Rules.Require(draft.Count == 0, "Finish or cancel the trace before exporting.");
        var quote = current.Calculate();
        Rules.Require(quote.Total != null, "Set tax and any missing costs under Board & pricing.");
        Rules.Require(quote.Area.Installed > 0, "Measure a wall or ceiling first.");
        Rules.Require(current.Company != "" && current.Customer != "", "Fill in your business and customer names under Project details.");
        if (current.NeedsReview > 0 && !Ask($"{current.NeedsReview} measurement(s) or scale(s) moved to a revised drawing and are not re-checked yet (marked ⚠). Export anyway?")) return;
        if (!Ask($"Check the scale on each measured page, opening deductions and duplicate views. Export the measured scope for {Cash(quote.Total)} including tax?")) return;
        var d = new SaveFileDialog { Filter = "PDF estimate|*.pdf", FileName = $"Estimate-{DateTime.Now:yyyyMMdd-HHmmss}.pdf" };
        if (d.ShowDialog(this) == true)
        {
            Documents.Export(current, d.FileName, store.FileName); Status.Text = "Estimate saved   •   " + d.FileName;
        }
    });
    static string Cash(decimal? x) => x?.ToString("C2") ?? "—";
    static void Stat(StackPanel panel, string name, string value, bool strong = false)
    {
        var r = new DockPanel { Margin = new(3, 2, 3, 2), LastChildFill = false };
        var number = new TextBlock { Text = value, FontWeight = FontWeights.SemiBold };
        DockPanel.SetDock(number, Dock.Right); r.Children.Add(number);
        r.Children.Add(new TextBlock { Text = name, Foreground = strong ? (Brush)Application.Current.FindResource("Teal") : Brushes.DarkSlateGray, FontWeight = strong ? FontWeights.Bold : FontWeights.Normal });
        panel.Children.Add(r);
    }
    Trace? SelectedTrace => (Rows.SelectedItem as ListBoxItem)?.Tag as Trace;
    Scale? SelectedArea => (Rows.SelectedItem as ListBoxItem)?.Tag as Scale;
    void Selected(object sender, SelectionChangedEventArgs e)
    {
        MovePointButton.IsEnabled = SelectedTrace != null && !ViewOnly;
        CheckedButton.IsEnabled = SelectedTrace?.Review == true || SelectedArea?.Review == true;
        if (mode == Mode.MovePoint) ClearDraft();
        else Draw();
    }
    bool PageScaleReview => current.PageScale(sheet, page)?.Review == true;
    void Refresh(Guid? select = null)
    {
        var q = current.Calculate(); var a = q.Area; var t = current.Terms;
        Work.Visibility = Visibility.Visible; Welcome.Visibility = Visibility.Collapsed;
        TitleLine.Text = current.Name + (current.Customer.Length > 0 ? "    /    " + current.Customer : "");
        DrawingLine.Text = current.Drawings.Length == 0 ? "No drawing added"
            : $"{current.Live.Count()} drawing set(s)" + (current.Drawings.Any(d => d.Superseded) ? $"  •  {current.Drawings.Count(d => d.Superseded)} superseded" : "")
              + (current.NeedsReview > 0 ? $"  •  ⚠ {current.NeedsReview} to re-check" : "");
        filling = true;
        Sheets.Items.Clear();
        foreach (var d in current.Live.Concat(current.Drawings.Where(d => d.Superseded)))
        {
            var item = new ComboBoxItem
            {
                Tag = d.Id,
                Content = d.Superseded ? $"{d.Name}   •   rev {d.Revision}, superseded (view only)" : $"{d.Name}   •   rev {d.Revision}, {d.Pages} p",
                Foreground = d.Superseded ? Brushes.Gray : (Brush)FindResource("Navy")
            };
            Sheets.Items.Add(item);
            if (d.Id == sheet) Sheets.SelectedItem = item;
        }
        filling = false;
        ReviseButton.IsEnabled = drawing != null && !ViewOnly;
        RemovePdfButton.IsEnabled = drawing != null;
        Navigation.IsEnabled = drawing != null;
        Empty.Visibility = drawing == null ? Visibility.Visible : Visibility.Collapsed;
        Viewport.Visibility = drawing != null ? Visibility.Visible : Visibility.Hidden;
        ExportButton.IsEnabled = true;
        PageButton.Content = drawing == null ? "Page" : $"Page {page} / {OpenDrawing?.Pages}";
        UnitsLabel.Text = $"CAD    /    {(U == UnitSystem.Metric ? "metric" : "feet and inches")}    /    One layer";
        Headline.Text = Units.Area(a.Installed, U);
        Quantities.Children.Clear();
        Stat(Quantities, "Wall runs", Units.Length(a.Length, U));
        Stat(Quantities, "Gross walls", Units.Area(a.Gross, U));
        Stat(Quantities, "Openings", "−" + Units.Area(a.Deduction, U));
        Stat(Quantities, "Net walls", Units.Area(a.Net, U));
        Stat(Quantities, "Ceilings", Units.Area(a.Ceiling, U));
        Stat(Quantities, $"Prelim. {Units.Length(t.Width, UnitSystem.Imperial)} × {Units.Length(t.Length, UnitSystem.Imperial)} (+{t.Waste:G29}%)", $"{q.Sheets:N0} sheets", true);
        Rows.Items.Clear();
        if (PageScaleReview)
        {
            var ps = current.PageScale(sheet, page)!;
            var row = new ListBoxItem { Tag = ps, Content = $"⚠ Page scale    {Describe(ps.Calibration)}", Foreground = Brushes.DarkOrange, ToolTip = "Moved from the previous revision. Check it, then choose Mark checked." };
            Rows.Items.Add(row);
        }
        foreach (var area in current.Areas(sheet, page))
        {
            var row = new ListBoxItem
            {
                Tag = area, Foreground = Brushes.Purple,
                Content = $"{(area.Review ? "⚠ " : "")}Scale area    {area.Name}    {Describe(area.Calibration)}",
                ToolTip = "Measurements drawn completely inside this rectangle use its scale."
            };
            Rows.Items.Add(row); if (area.Id == select) row.IsSelected = true;
        }
        foreach (var tr in current.On(sheet, page))
        {
            var u = tr.Quantify(current.ScaleFor(tr).Calibration);
            var row = new ListBoxItem
            {
                Tag = tr,
                Content = (tr.Review ? "⚠ " : "") + (tr.Ceiling ? $"Ceiling    {Units.Area(u.Ceiling, U)}"
                    : $"Wall    {Units.Length(u.Length, U)} × {Units.Length(tr.Height, U)} × {tr.Sides}    |    {Units.Area(u.Net, U)}"),
                Foreground = tr.Review ? Brushes.DarkOrange : tr.Ceiling ? Brushes.SteelBlue : (Brush)FindResource("Teal"),
                ToolTip = (tr.Review ? "Moved from the previous revision. Check it on this drawing, then choose Mark checked.\n" : "")
                    + (tr.Ceiling ? "Flat ceiling" : $"{tr.Openings.Sum(o => (long)o.Count)} openings, {Units.Area(u.Deduction, U)} deducted")
            };
            Rows.Items.Add(row); if (tr.Id == select) row.IsSelected = true;
        }
        if (Rows.SelectedIndex < 0 && Rows.Items.Count > 0) Rows.SelectedIndex = Rows.Items.Count - 1;
        Costs.Children.Clear();
        Stat(Costs, "Level 4 rate × area", Cash(q.FinishSale));
        Stat(Costs, "Labour expense", Cash(q.Labour));
        Stat(Costs, t.Supply ? "Board expense" : "Board (excluded)", Cash(q.Boards));
        Stat(Costs, "Direct costs", Cash(q.Direct));
        Stat(Costs, "Overhead", Cash(q.Overhead));
        Stat(Costs, "Break-even", Cash(q.Cost));
        Stat(Costs, "Selling subtotal", Cash(q.Subtotal), true);
        Stat(Costs, "Profit after overhead", Cash(q.Profit));
        Stat(Costs, "Margin / markup", (q.Margin.HasValue ? $"{q.Margin:0.##}%" : "—") + " / " + (q.Markup.HasValue ? $"{q.Markup:0.##}%" : "—"));
        Stat(Costs, "Tax", Cash(q.Tax)); Stat(Costs, "Customer total", Cash(q.Total), true);
        Stat(Costs, $"Schedule • crew of {current.Profile.Crew}", q.FastWeeks is null ? "enter production" : $"{q.FastWeeks:0.##} – {q.SlowWeeks:0.##} weeks");
        Warning.Text = (current.NeedsReview > 0 ? $"⚠ {current.NeedsReview} item(s) moved to a revised drawing need re-checking. " : "") +
            "Area-based sheet allowance. Verify layout before ordering. " + (U == UnitSystem.Metric ? "Rates are per square foot. " : "") +
            (q.Cost == null ? "Enter costs for profit. " : "") + (t.Tax == null ? "Set tax before export. " : "") +
            (q.Profit < 0 ? "Price is below estimated cost." : "");
        Status.Text = "Saved locally   •   " + (t.Method == Pricing.FinishRate ? "Level 4 labour only" : t.Method == Pricing.Markup ? "Cost + markup" : "Target margin") +
            (t.Supply ? "   •   Board supplied" : "   •   Materials excluded");
        UpdateUndo(); Tools(); Draw();
        CheckedButton.IsEnabled = SelectedTrace?.Review == true || SelectedArea?.Review == true;
        MovePointButton.IsEnabled = SelectedTrace != null && !ViewOnly;
    }
    string Describe(Calibration c) => c.Ratio is decimal r ? ScalePresets.Describe(r) : $"{Units.Length(c.Feet, U)} reference";
    static BitmapSource ImageOf(Raster r)
    {
        var image = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Bgra32, null, r.Pixels, 4 * r.Width);
        image.Freeze(); return image;
    }
}
