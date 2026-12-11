using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Drywall;

// Phase 3 help from the PDF itself: snapping clicks to line ends and corners, and a
// proposed page scale read from the scale note and the dimension strings. Nothing here
// changes the project until the user clicks or confirms; the geometry and the proposal
// rules live in Engine (Linework, ScaleFinder) and are covered by Checks.
public partial class Main
{
    PageContent? content;          // lines and text of the page on screen, once read
    int contentGeneration;
    Snap? hover;                   // where the next click will land, when snapping
    ScaleProposal? evidence;       // shown on the page while the proposal dialog is open
    const double SnapPixels = 10;  // snapping reach in screen pixels, whatever the zoom

    bool Snapping => SnapBox.IsChecked == true && (Keyboard.Modifiers & ModifierKeys.Alt) == 0;

    // Reads the page's lines and text in the background after the page is shown.
    async void LoadContent()
    {
        content = null; hover = null;
        int generation = ++contentGeneration;
        var at = (sheet, page);
        var source = drawing;
        if (source == null) return;
        try
        {
            var c = await source.Content(page);
            if (generation != contentGeneration || at != (sheet, page) || !ReferenceEquals(source, drawing)) return;
            content = c; Tools();
        }
        catch (Exception) { if (generation == contentGeneration) { content = null; Tools(); } } // unreadable page: snapping stays off
    }

    string SnapHint() => content switch
    {
        null => "   •   Reading lines…",
        _ when content.Lines.Count == 0 => "   •   No vector lines on this page (a scan?): clicks are placed exactly where you click",
        _ when SnapBox.IsChecked != true => "   •   Snap off",
        _ => "   •   Snaps to line ends ■ and corners ● (hold Alt to place freely)"
    };

    Pt Snapped(Pt raw)
    {
        if (!Snapping || content == null || zoom <= 0) return raw;
        return content.Lines.Snap(raw, SnapPixels / zoom)?.At ?? raw;
    }
    bool Snaps => mode is Mode.Wall or Mode.Ceiling or Mode.Scale or Mode.Check or Mode.Area || mode == Mode.MovePoint && movingPoint != null;
    void Hover(Point a)
    {
        Snap? next = null;
        if (Snaps && Snapping && content != null && zoom > 0)
            next = content.Lines.Snap(new(Math.Clamp(a.X / zoom, 0, 1000), Math.Clamp(a.Y / zoom, 0, ratio * 1000)), SnapPixels / zoom);
        if (next == hover) return;
        hover = next; Draw();
    }
    void SnapToggled(object sender, RoutedEventArgs e) { if (!IsLoaded) return; hover = null; Tools(); Draw(); } // also raised while the window is built

    // Drawn last by Draw(): the snap marker, and the dimension lines behind a proposal.
    void DrawAssist()
    {
        if (evidence != null)
        {
            foreach (var d in evidence.Dimensions)
            {
                bool agrees = evidence.Calibration?.Ratio is decimal r ? Math.Abs((double)(d.Ratio / r) - 1) <= 0.03 : false;
                Overlay.Children.Add(new Line
                {
                    X1 = d.A.X * zoom, Y1 = d.A.Y * zoom, X2 = d.B.X * zoom, Y2 = d.B.Y * zoom,
                    Stroke = agrees ? Brushes.ForestGreen : Brushes.Crimson, StrokeThickness = 4, Opacity = 0.7
                });
            }
            foreach (var n in evidence.Notes)
            {
                var ring = new Ellipse { Width = 26, Height = 26, Stroke = Brushes.ForestGreen, StrokeThickness = 3 };
                Canvas.SetLeft(ring, n.At.X * zoom - 13); Canvas.SetTop(ring, n.At.Y * zoom - 13); Overlay.Children.Add(ring);
            }
        }
        if (hover is Snap s && Snaps)
        {
            Shape mark = s.Kind == SnapKind.End ? new Rectangle() : new Ellipse();
            mark.Width = mark.Height = 12; mark.Stroke = Brushes.Magenta; mark.StrokeThickness = 2.5;
            Canvas.SetLeft(mark, s.At.X * zoom - 6); Canvas.SetTop(mark, s.At.Y * zoom - 6);
            Overlay.Children.Add(mark);
            if (rubber != null) rubber.Points[1] = new(s.At.X * zoom, s.At.Y * zoom);
        }
    }

    async void FindScale(object sender, RoutedEventArgs e)
    {
        if (drawing == null || ViewOnly || !Discard()) return;
        ScaleProposal? proposal = null;
        PageContent? read = null;
        await Run("Reading the scale note and dimensions on this page…", async () =>
        {
            read = content ?? await drawing.Content(page);
            proposal = await Task.Run(() => ScaleFinder.Propose(read));
        });
        if (proposal == null || read == null) return;
        evidence = proposal; Draw();
        try { Guard(() => ShowProposal(proposal, read)); }
        finally { evidence = null; Draw(); }
    }

    void ShowProposal(ScaleProposal p, PageContent c)
    {
        var d = new Dialog(this, $"Proposed scale   •   page {page}", p.Calibration == null ? "Close" : "Use this scale", 560);
        d.Note(p.Calibration == null ? "No scale to propose for this page." : $"Proposed: {p.Label}");
        d.Note($"Confidence: {p.Confidence}");
        foreach (var r in p.Reasons) d.Note("•  " + r);
        if (p.Dimensions.Count > 0)
            d.Note("On the page, green lines are dimensions that agree with the proposal, red ones do not; green circles mark scale notes.");
        if (p.Calibration?.Ratio != null)
            d.Note($"The page is stored as {c.PaperWidthInches:0.##} in wide. Use Check scale on a long printed dimension before relying on this page.");
        d.Note("Nothing changes until you click the button below.");
        if (p.Calibration is not Calibration cal) { d.Run(() => { }); return; }
        d.Run(() =>
        {
            var old = current.PageScale(sheet, page)?.Calibration;
            if (old != null)
            {
                var delta = 100 * (cal.Factor / old.Factor - 1);
                Rules.Require(delta == 0 || Ask($"Linear scale change {delta:+0.00;-0.00;0.00}%. Recalculate every measurement that uses the scale of page {page}?"), "Scale unchanged.");
            }
            Commit(current.Calibrate(sheet, page, cal), $"Proposed scale, page {page}", null, true);
            Status.Text = $"Scale set to {p.Label} from the page   •   Now use Check scale on a printed dimension";
        });
    }
}
