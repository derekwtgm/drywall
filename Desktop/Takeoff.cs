using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Drywall;

public partial class Main
{
    enum Mode { Pan, Scale, Wall, Ceiling, MovePoint, Area, Check }
    Mode mode;
    readonly List<Pt> draft = [];
    int? movingPoint;
    Scale? pendingArea;   // a new scale area waiting for its two-click calibration
    Point? drag;
    double scrollX, scrollY, zoom = 1;
    bool fitted = true;
    Polyline? rubber;
    bool Discard()
    {
        if (draft.Count > 0 && !Ask("Discard the unfinished trace? Saved measurements will stay.")) return false;
        ClearDraft(); return true;
    }
    void ClearDraft() { mode = Mode.Pan; movingPoint = null; pendingArea = null; draft.Clear(); Tools(); Draw(); }
    bool Calibrated => current.PageScale(sheet, page) != null || current.Areas(sheet, page).Any();
    void Tools()
    {
        bool editable = drawing != null && !ViewOnly;
        WallButton.IsEnabled = CeilingButton.IsEnabled = editable && Calibrated;
        CheckButton.IsEnabled = editable && Calibrated;
        CalibrateButton.IsEnabled = PresetButton.IsEnabled = AreaButton.IsEnabled = FindScaleButton.IsEnabled = editable;
        Actions.Visibility = mode is Mode.Pan or Mode.Scale or Mode.Area or Mode.Check ? Visibility.Collapsed : Visibility.Visible;
        UndoPoint.Visibility = FinishTrace.Visibility = mode == Mode.MovePoint ? Visibility.Collapsed : Visibility.Visible;
        CloseWall.Visibility = mode == Mode.Wall ? Visibility.Visible : Visibility.Collapsed;
        Sheet.Cursor = mode == Mode.Pan ? Cursors.Hand : Cursors.Cross;
        var ps = current.PageScale(sheet, page);
        Hint.Text = mode switch
        {
            Mode.MovePoint when movingPoint == null => "Click a point on the selected trace. Esc cancels.",
            Mode.MovePoint => "Click the new location for the highlighted point. Esc cancels.",
            Mode.Scale when pendingArea != null => $"Calibrate \"{pendingArea.Name}\": click both ends of a known dimension inside the area. Esc cancels.",
            Mode.Scale => "Click both ends of a known dimension. Inside a scale area this sets the area's scale. Esc cancels.",
            Mode.Area => "Scale area: click two opposite corners of the detail drawn at a different scale. Esc cancels.",
            Mode.Check => "Check scale: click both ends of a dimension printed on the drawing. Esc cancels.",
            Mode.Wall => $"Wall   •   {draft.Count} points. Finish an open run or close a room. Right-drag to pan.",
            Mode.Ceiling => $"Ceiling   •   {draft.Count} points. Click each corner once, then Finish. Esc cancels.",
            _ when drawing == null => "Add a PDF drawing to start. A project can hold several PDFs.",
            _ when ViewOnly => "Superseded revision   •   view only. Its takeoff moved to the newer revision. Choose another drawing above to measure.",
            _ when !Calibrated => "Set this page's scale: Find scale reads it from the page for you to confirm, or choose a Scale preset, or Calibrate with two clicks on a known dimension. Wheel zooms. Drag to pan.",
            _ => $"Scale: {(ps == null ? "areas only" : Describe(ps.Calibration))}{(current.Areas(sheet, page).Any() ? $"   •   {current.Areas(sheet, page).Count()} scale area(s)" : "")}" +
                 "   •   Check scale against a printed dimension before relying on a page. Drag to pan. Wheel to zoom."
        };
        if (Snaps) Hint.Text += SnapHint();
    }
    void Begin(Mode next)
    {
        if (drawing == null || ViewOnly || !Discard()) return;
        mode = next; Tools(); Draw();
    }
    void Calibrate(object sender, RoutedEventArgs e) => Begin(Mode.Scale);
    void Wall(object sender, RoutedEventArgs e) => Begin(Mode.Wall);
    void Ceiling(object sender, RoutedEventArgs e) => Begin(Mode.Ceiling);
    void NewArea(object sender, RoutedEventArgs e) => Begin(Mode.Area);
    void CheckScale(object sender, RoutedEventArgs e) => Begin(Mode.Check);
    void StartMovePoint(object sender, RoutedEventArgs e)
    {
        if (SelectedTrace != null) Begin(Mode.MovePoint);
    }
    void PickMovePoint(Pt point)
    {
        if (SelectedTrace is not Trace trace) { ClearDraft(); return; }
        if (movingPoint is int index)
        {
            SaveMovedPoint(trace, index, point);
            return;
        }
        // 12 screen pixels, converted to drawing units at the current zoom.
        movingPoint = trace.NearestPoint(point, 12 / zoom);
        Tools(); Draw();
    }
    // The geometry rules live in Engine (Project.MovePoint) and are covered by Checks.
    void SaveMovedPoint(Trace trace, int index, Pt point) =>
        Commit(current.MovePoint(trace.Id, index, point), trace.Ceiling ? "Move ceiling point" : "Move wall point", trace.Id, true);
    void Undo(object sender, RoutedEventArgs e)
    {
        if (draft.Count > 0) draft.RemoveAt(draft.Count - 1);
        Tools(); Draw();
    }
    void Cancel(object sender, RoutedEventArgs e) => ClearDraft();
    void Finish(object sender, RoutedEventArgs e) => Guard(() => Complete(false));
    void CloseRoom(object sender, RoutedEventArgs e) => Guard(() => Complete(true));
    void Complete(bool close)
    {
        if (mode is not (Mode.Ceiling or Mode.Wall)) return;
        var pts = draft.ToList();
        if (close)
        {
            Rules.Require(pts.Count >= 3, "Click at least three corners.");
            if (pts[^1] != pts[0]) pts.Add(pts[0]);
        }
        if (mode == Mode.Ceiling && pts.Count > 1 && pts[^1] == pts[0]) pts.RemoveAt(pts.Count - 1);
        var tr = new Trace(Guid.NewGuid(), page, mode == Mode.Ceiling, pts.ToArray(), 0, 1, [], sheet);
        var scale = current.ScaleFor(tr);
        var size = Geometry.Measure(tr.Points, tr.Ceiling, scale.Calibration);
        if (tr.Ceiling)
        {
            if (Ask($"Save this ceiling of {Units.Area(size, U)}?" + (scale.WholePage ? "" : $"\nIt uses the scale of \"{scale.Name}\".")))
                Commit(current.Add(tr), "Add ceiling", tr.Id, true);
        }
        else WallForm(tr, true);
    }
    void Shortcut(object sender, KeyEventArgs e)
    {
        if (busy) return;
        bool control = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if (control && (e.Key == Key.Y || e.Key == Key.Z && shift)) { RedoChange(this, e); e.Handled = true; return; }
        if (control && e.Key == Key.Z) { UndoChange(this, e); e.Handled = true; return; }
        if (drawing == null) return;
        switch (e.Key)
        {
            case Key.Escape: ClearDraft(); break;
            case Key.Back when mode is Mode.Scale or Mode.Wall or Mode.Ceiling or Mode.Area or Mode.Check: Undo(this, e); break;
            case Key.Enter when mode is Mode.Wall or Mode.Ceiling: Finish(this, e); break;
            case Key.PageDown: Next(this, e); break;
            case Key.PageUp: Previous(this, e); break;
            default: return;
        }
        e.Handled = true;
    }
    async void Previous(object sender, RoutedEventArgs e) => await Navigate(page - 1);
    async void Next(object sender, RoutedEventArgs e) => await Navigate(page + 1);
    async void GoToPage(object sender, RoutedEventArgs e)
    {
        if (OpenDrawing is not DrawingFile d) return;
        var dlg = new Dialog(this, "Go to page", "Go");
        var n = dlg.Field($"Page number, 1 to {d.Pages}", page);
        int target = page;
        if (dlg.Run(() => { target = Dialog.Integer(n); Rules.Require(target > 0 && target <= d.Pages, "Page outside this document."); }))
            await Navigate(target);
    }
    async Task Navigate(int target)
    {
        if (OpenDrawing is not DrawingFile d || target == page || target < 1 || target > d.Pages || !Discard()) return;
        await Run("Rendering page…", () => Turn(target));
    }
    async Task Turn(int target)
    {
        var rendered = await drawing!.Render(target);
        page = target; ShowRaster(rendered);
        Refresh(); FitPage();
    }
    void Fit(object sender, RoutedEventArgs e) => FitPage();
    void FitPage()
    {
        if (drawing == null || Viewport.ActualHeight < 10 || Viewport.ActualWidth < 10) return;
        fitted = true;
        SetWidth(Math.Min(Viewport.ActualWidth - 8, (Viewport.ActualHeight - 8) / ratio));
        Viewport.ScrollToHome();
    }
    void Resize(object sender, SizeChangedEventArgs e) { if (fitted) FitPage(); }
    void SetWidth(double width)
    {
        Sheet.Width = Math.Max(1, width); Sheet.Height = Sheet.Width * ratio;
        zoom = Sheet.Width / 1000;
        FitButton.Content = $"Fit  {zoom:P0}";
        ClearDetail(); QueueSharpen(); Draw();
    }
    void ZoomIn(object sender, RoutedEventArgs e) => Zoom(1.3, new Point(Viewport.ViewportWidth / 2, Viewport.ViewportHeight / 2));
    void ZoomOut(object sender, RoutedEventArgs e) => Zoom(1 / 1.3, new Point(Viewport.ViewportWidth / 2, Viewport.ViewportHeight / 2));
    void Wheel(object sender, MouseWheelEventArgs e)
    {
        Zoom(e.Delta > 0 ? 1.2 : 1 / 1.2, e.GetPosition(Viewport)); e.Handled = true;
    }
    internal void Zoom(double factor, Point focus)
    {
        if (drawing == null) return;
        var pos = Viewport.TranslatePoint(focus, Sheet);
        double prev = zoom;
        fitted = false;
        double min = Math.Min(.15, Math.Min(Viewport.ActualWidth, Viewport.ActualHeight / ratio) / 1100);
        SetWidth(1000 * Math.Clamp(prev * factor, min, Math.Min(16, 160 / ratio)));
        Viewport.UpdateLayout();
        Viewport.ScrollToHorizontalOffset(pos.X * zoom / prev - focus.X);
        Viewport.ScrollToVerticalOffset(pos.Y * zoom / prev - focus.Y);
    }

    // ── Sharp zoom ──
    // The whole page is rendered once (at most 4,800 px wide). When zoomed in past
    // that, only the visible window is rendered again at screen resolution, shortly
    // after zooming or panning stops. Memory depends on the window size, not the zoom.
    DispatcherTimer? sharpenTimer;
    int sharpGeneration;
    void QueueSharpen()
    {
        sharpenTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(180), DispatcherPriority.Background, async (_, _) => await Sharpen(), Dispatcher);
        sharpenTimer.Stop(); sharpenTimer.Start();
    }
    void Scrolled(object sender, ScrollChangedEventArgs e) { if (e.HorizontalChange != 0 || e.VerticalChange != 0) QueueSharpen(); }
    void ClearDetail() { sharpGeneration++; Detail.Source = null; }
    internal async Task<bool> Sharpen()
    {
        sharpenTimer?.Stop();
        if (drawing == null || baseWidth == 0 || Sheet.Width < 2) return false;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double pagePx = Sheet.Width * dpi;
        if (pagePx <= baseWidth * 1.05) { ClearDetail(); return false; } // the whole-page image is already sharp
        var tl = Viewport.TranslatePoint(new Point(0, 0), Sheet);
        var br = Viewport.TranslatePoint(new Point(Viewport.ViewportWidth, Viewport.ViewportHeight), Sheet);
        double x0 = Math.Max(0, tl.X), y0 = Math.Max(0, tl.Y), x1 = Math.Min(Sheet.Width, br.X), y1 = Math.Min(Sheet.Height, br.Y);
        if (x1 - x0 < 1 || y1 - y0 < 1) return false;
        double k = dpi;
        double area = (x1 - x0) * k * (y1 - y0) * k;
        if (area > Blueprint.MaxRegionPixels) k *= Math.Sqrt(Blueprint.MaxRegionPixels / area) * 0.99;
        int pageWidth = (int)Math.Round(Sheet.Width * k);
        int px = (int)Math.Floor(x0 * k), py = (int)Math.Floor(y0 * k);
        int pw = Math.Max(1, (int)Math.Ceiling(x1 * k) - px), ph = Math.Max(1, (int)Math.Ceiling(y1 * k) - py);
        int generation = ++sharpGeneration;
        var at = (sheet, page);
        Raster r;
        try { r = await drawing.RenderRegion(page, pageWidth, px, py, pw, ph); }
        catch (ArgumentException) { return false; } // drawing closed or region refused: keep the whole-page image
        if (generation != sharpGeneration || at != (sheet, page)) return false;
        double toSheet = Sheet.Width / pageWidth;
        Detail.Source = ImageOf(r);
        Canvas.SetLeft(Detail, px * toSheet); Canvas.SetTop(Detail, py * toSheet);
        Detail.Width = pw * toSheet; Detail.Height = ph * toSheet;
        return true;
    }

    void Pan(object sender, MouseButtonEventArgs e)
    {
        drag = e.GetPosition(Viewport); scrollX = Viewport.HorizontalOffset; scrollY = Viewport.VerticalOffset;
        Sheet.CaptureMouse(); e.Handled = true;
    }
    void Release(object sender, MouseButtonEventArgs e) { drag = null; Sheet.ReleaseMouseCapture(); }
    void Motion(object sender, MouseEventArgs e)
    {
        if (drag is Point down && Sheet.IsMouseCaptured)
        {
            var delta = e.GetPosition(Viewport) - down;
            Viewport.ScrollToHorizontalOffset(scrollX - delta.X);
            Viewport.ScrollToVerticalOffset(scrollY - delta.Y);
        }
        else
        {
            var at = e.GetPosition(Sheet);
            if (rubber != null && draft.Count > 0) rubber.Points[1] = at;
            Hover(at);
            if (rubber != null && draft.Count > 0 && hover is Snap s && Snaps) rubber.Points[1] = new(s.At.X * zoom, s.At.Y * zoom);
        }
    }
    void Pick(object sender, MouseButtonEventArgs e)
    {
        if (mode == Mode.Pan) { Pan(sender, e); return; }
        if (e.ClickCount > 1) return;
        var a = e.GetPosition(Sheet);
        Pt raw = new(Math.Clamp(a.X / zoom, 0, 1000), Math.Clamp(a.Y / zoom, 0, ratio * 1000));
        Pt pt = Snapped(raw); // the nearest line end or corner, when snapping is on and one is close
        if (mode == Mode.MovePoint)
        {
            e.Handled = true;
            Guard(() => PickMovePoint(movingPoint == null ? raw : pt));
            return;
        }
        if (draft.Count > 0 && draft[^1].Distance(pt) * zoom < 2) return;
        if (draft.Count >= 3 && pt.Distance(draft[0]) * zoom < 6) pt = draft[0];
        draft.Add(pt); Tools(); Draw();
        if (draft.Count == 2)
        {
            if (mode == Mode.Scale) Guard(Reference);
            else if (mode == Mode.Area) Guard(AreaForm);
            else if (mode == Mode.Check) Guard(VerifyScale);
        }
        e.Handled = true;
    }
    void Draw()
    {
        if (Overlay == null) return;
        Overlay.Children.Clear(); rubber = null;
        if (drawing == null) return;
        if (current.PageScale(sheet, page) is Scale ps && ps.Calibration.Ratio == null)
            Plot([ps.Calibration.A, ps.Calibration.B], Brushes.DarkOrange, false, false, true);
        foreach (var area in current.Areas(sheet, page).Append(pendingArea).OfType<Scale>())
        {
            var (a, b) = (area.From!.Value, area.To!.Value);
            var box = new Rectangle
            {
                Width = Math.Abs(b.X - a.X) * zoom, Height = Math.Abs(b.Y - a.Y) * zoom, Stroke = Brushes.Purple,
                StrokeThickness = area.Id == SelectedArea?.Id ? 3 : 1.5, StrokeDashArray = new() { 6, 3 },
                Fill = new SolidColorBrush(Color.FromArgb(18, 128, 0, 128))
            };
            Canvas.SetLeft(box, Math.Min(a.X, b.X) * zoom); Canvas.SetTop(box, Math.Min(a.Y, b.Y) * zoom);
            Overlay.Children.Add(box);
            var label = new TextBlock { Text = $"{area.Name}  •  {(area == pendingArea ? "scale pending" : Describe(area.Calibration))}", Foreground = Brushes.Purple, Background = Brushes.White, FontSize = 12, Padding = new(3, 0, 3, 0) };
            Canvas.SetLeft(label, Math.Min(a.X, b.X) * zoom + 2); Canvas.SetTop(label, Math.Min(a.Y, b.Y) * zoom + 2);
            Overlay.Children.Add(label);
            if (area.Calibration.Ratio == null && area != pendingArea)
                Plot([area.Calibration.A, area.Calibration.B], Brushes.Purple, false, false, true);
        }
        foreach (var tr in current.On(sheet, page))
            Plot(tr.Points, tr.Review ? Brushes.DarkOrange : tr.Ceiling ? Brushes.RoyalBlue : Brushes.Teal, tr.Ceiling, tr.Id == SelectedTrace?.Id, false);
        if (movingPoint is int index && SelectedTrace is Trace selected)
            Plot([selected.Points[index]], Brushes.DarkOrange, false, true, false);
        if (draft.Count > 0)
        {
            Plot(draft, Brushes.DarkOrange, false, true, false);
            var last = new Point(draft[^1].X * zoom, draft[^1].Y * zoom);
            rubber = new Polyline { Points = new() { last, last }, Stroke = Brushes.DarkOrange, StrokeThickness = 2, StrokeDashArray = new() { 3, 2 } };
            Overlay.Children.Add(rubber);
        }
        DrawAssist();
    }
    void Plot(IEnumerable<Pt> pts, Brush colour, bool fill, bool selected, bool dashed)
    {
        var points = new PointCollection(pts.Select(v => new Point(v.X * zoom, v.Y * zoom)));
        Shape line = fill ? new Polygon { Points = points, Fill = new SolidColorBrush(Color.FromArgb(48, 56, 112, 227)) } : new Polyline { Points = points };
        line.Stroke = colour; line.StrokeThickness = selected ? 4 : 2.5;
        if (dashed) line.StrokeDashArray = new() { 4, 3 };
        Overlay.Children.Add(line);
        foreach (var v in points)
        {
            var dot = new Ellipse { Width = 8, Height = 8, Fill = colour, Stroke = Brushes.White, StrokeThickness = 1 };
            Canvas.SetLeft(dot, v.X - 4); Canvas.SetTop(dot, v.Y - 4); Overlay.Children.Add(dot);
        }
    }
}
