using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
namespace Drywall;

public record Raster(byte[] Pixels, int Width, int Height, double Ratio);

// PDFium keeps the source address for the entire document lifetime. Map the
// private file read-only to allow OS paging and avoid a second full byte array.
public sealed class Blueprint : IDisposable
{
    static readonly object Gate = new();
    const string Lib = "pdfium";
    [DllImport(Lib)] static extern void FPDF_InitLibrary();
    [DllImport(Lib)] static extern nint FPDF_LoadMemDocument64(nint p, nuint size, nint password);
    [DllImport(Lib)] static extern int FPDF_GetPageCount(nint doc);
    [DllImport(Lib)] static extern nint FPDF_LoadPage(nint doc, int index);
    [DllImport(Lib)] static extern float FPDF_GetPageWidthF(nint page);
    [DllImport(Lib)] static extern float FPDF_GetPageHeightF(nint page);
    [DllImport(Lib)] static extern nint FPDFBitmap_CreateEx(int width, int height, int format, nint buffer, int stride);
    [DllImport(Lib)] static extern void FPDF_RenderPageBitmap(nint bitmap, nint page, int x, int y, int width, int height, int rotation, int flags);
    [DllImport(Lib)] static extern void FPDFBitmap_Destroy(nint bitmap);
    [DllImport(Lib)] static extern void FPDF_ClosePage(nint page);
    [DllImport(Lib)] static extern void FPDF_CloseDocument(nint doc);
    // Vector content and text (phase 3: snapping and scale proposals).
    [StructLayout(LayoutKind.Sequential)] struct Matrix { public float A, B, C, D, E, F; }
    [DllImport(Lib)] static extern int FPDFPage_CountObjects(nint page);
    [DllImport(Lib)] static extern nint FPDFPage_GetObject(nint page, int index);
    [DllImport(Lib)] static extern int FPDFPageObj_GetType(nint obj);
    [DllImport(Lib)] static extern int FPDFPageObj_GetMatrix(nint obj, out Matrix matrix);
    [DllImport(Lib)] static extern int FPDFFormObj_CountObjects(nint form);
    [DllImport(Lib)] static extern nint FPDFFormObj_GetObject(nint form, nuint index);
    [DllImport(Lib)] static extern int FPDFPath_CountSegments(nint path);
    [DllImport(Lib)] static extern nint FPDFPath_GetPathSegment(nint path, int index);
    [DllImport(Lib)] static extern int FPDFPath_GetDrawMode(nint path, out int fillMode, out int stroke);
    [DllImport(Lib)] static extern int FPDFPathSegment_GetPoint(nint segment, out float x, out float y);
    [DllImport(Lib)] static extern int FPDFPathSegment_GetType(nint segment);
    [DllImport(Lib)] static extern int FPDFPathSegment_GetClose(nint segment);
    [DllImport(Lib)] static extern int FPDF_PageToDevice(nint page, int startX, int startY, int sizeX, int sizeY, int rotate, double pageX, double pageY, out int deviceX, out int deviceY);
    [DllImport(Lib)] static extern nint FPDFText_LoadPage(nint page);
    [DllImport(Lib)] static extern void FPDFText_ClosePage(nint text);
    [DllImport(Lib)] static extern int FPDFText_CountChars(nint text);
    [DllImport(Lib)] static extern uint FPDFText_GetUnicode(nint text, int index);
    [DllImport(Lib)] static extern int FPDFText_GetCharOrigin(nint text, int index, out double x, out double y);
    [DllImport(Lib)] static extern int FPDFText_GetCharBox(nint text, int index, out double left, out double right, out double bottom, out double top);

    static Blueprint() => FPDF_InitLibrary();
    readonly FileStream file;
    MemoryMappedFile? map;
    MemoryMappedViewAccessor? view;
    bool acquired;
    nint doc;
    public int Count { get; private set; }
    public Stream Bytes => file;
    Blueprint(FileStream stream) => file = stream;

    public static Task<Blueprint> Open(Action<Stream> copy) => Task.Run(() =>
    {
        var path = Path.Combine(Path.GetTempPath(), "dep-" + Guid.NewGuid() + ".pdf");
        var result = new Blueprint(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose));
        try
        {
            copy(result.file);
            result.file.Flush();
            Rules.Require(result.file.Length is > 4 and <= Store.MaxBytes, "PDF must be 512 MiB or smaller.");
            result.Attach();
            return result;
        }
        catch { result.Dispose(); throw; }
    });
    unsafe void Attach()
    {
        map = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, true);
        view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        byte* p = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref p); acquired = true;
        lock (Gate)
        {
            doc = FPDF_LoadMemDocument64((nint)(p + view.PointerOffset), (nuint)file.Length, 0);
            Rules.Require(doc != 0, "Cannot read this drawing. Select a valid, unlocked PDF.");
            Count = FPDF_GetPageCount(doc);
            Rules.Require(Count > 0, "The drawing has no pages.");
        }
    }
    public Task<Raster> Render(int number) => Task.Run(() => RenderPage(number));

    // Printed page size in inches (PDF points / 72), as stored in the PDF.
    public (decimal Width, decimal Height) PageInches(int number)
    {
        lock (Gate)
        {
            Rules.Require(doc != 0 && number >= 1 && number <= Count, "Page outside the drawing.");
            nint page = FPDF_LoadPage(doc, number - 1);
            Rules.Require(page != 0, "Unable to load this page.");
            try { return ((decimal)FPDF_GetPageWidthF(page) / 72, (decimal)FPDF_GetPageHeightF(page) / 72); }
            finally { FPDF_ClosePage(page); }
        }
    }

    // Largest detail bitmap: 16 million pixels (64 MB). A full 4K screen is 8.3 million.
    public const long MaxRegionPixels = 16_000_000;
    // Renders only part of the page, as if the whole page were pageWidth pixels wide.
    // x, y, width and height are in those pixels. Used for sharp zoom: the memory used
    // depends on the visible window, not on the zoom level.
    public Task<Raster> RenderRegion(int number, int pageWidth, int x, int y, int width, int height) =>
        Task.Run(() => RegionOf(number, pageWidth, x, y, width, height));
    unsafe Raster RegionOf(int number, int pageWidth, int x, int y, int width, int height)
    {
        Rules.Require(width > 0 && height > 0 && (long)width * height <= MaxRegionPixels, "Detail area too large to render.");
        Rules.Require(pageWidth is > 0 and <= 1_000_000 && x >= 0 && y >= 0, "Invalid detail area.");
        lock (Gate)
        {
            Rules.Require(doc != 0 && number >= 1 && number <= Count, "Page outside the drawing.");
            nint page = FPDF_LoadPage(doc, number - 1);
            Rules.Require(page != 0, "Unable to load this page.");
            try
            {
                double ratio = (double)FPDF_GetPageHeightF(page) / FPDF_GetPageWidthF(page);
                Rules.Require(ratio is >= 0.01 and <= 100, "Invalid or extreme page dimensions.");
                int pageHeight = (int)Math.Min(int.MaxValue / 2, pageWidth * ratio);
                var data = new byte[checked(width * height * 4)];
                Array.Fill(data, (byte)255);
                fixed (byte* pixel = data)
                {
                    var bitmap = FPDFBitmap_CreateEx(width, height, 4, (nint)pixel, width * 4);
                    Rules.Require(bitmap != 0, "Could not allocate drawing bitmap.");
                    try { FPDF_RenderPageBitmap(bitmap, page, -x, -y, pageWidth, pageHeight, 0, 1); }
                    finally { FPDFBitmap_Destroy(bitmap); }
                }
                return new(data, width, height, ratio);
            }
            finally { FPDF_ClosePage(page); }
        }
    }
    unsafe Raster RenderPage(int number)
    {
        lock (Gate)
        {
            Rules.Require(doc != 0 && number >= 1 && number <= Count, "Page outside the drawing.");
            nint page = FPDF_LoadPage(doc, number - 1);
            Rules.Require(page != 0, "Unable to load this page.");
            try
            {
                double ratio = (double)FPDF_GetPageHeightF(page) / FPDF_GetPageWidthF(page);
                Rules.Require(ratio is >= 0.01 and <= 100, "Invalid or extreme page dimensions.");
                double width = Math.Min(4800 / Math.Max(1, ratio), Math.Sqrt(14000000 / ratio));
                int w = (int)width, h = (int)(width * ratio);
                var data = new byte[checked(w * h * 4)];
                Array.Fill(data, (byte)255);
                fixed (byte* pixel = data)
                {
                    var bitmap = FPDFBitmap_CreateEx(w, h, 4, (nint)pixel, w * 4);
                    Rules.Require(bitmap != 0, "Could not allocate drawing bitmap.");
                    try { FPDF_RenderPageBitmap(bitmap, page, 0, 0, w, h, 0, 1); }
                    finally { FPDFBitmap_Destroy(bitmap); }
                }
                return new(data, w, h, ratio);
            }
            finally { FPDF_ClosePage(page); }
        }
    }
    // ── Vector linework and text ──
    // Reads every straight line and curve on the page (including those inside reused
    // blocks) and every character with its position, converted to drawing units:
    // 1,000 across the page as displayed (after any page rotation), y downwards.
    public Task<PageContent> Content(int number) => Task.Run(() => ContentOf(number));
    internal PageContent ContentOf(int number)
    {
        lock (Gate)
        {
            Rules.Require(doc != 0 && number >= 1 && number <= Count, "Page outside the drawing.");
            nint page = FPDF_LoadPage(doc, number - 1);
            Rules.Require(page != 0, "Unable to load this page.");
            try
            {
                double w = FPDF_GetPageWidthF(page), h = FPDF_GetPageHeightF(page);
                Rules.Require(w > 0 && h / w is >= 0.01 and <= 100, "Invalid or extreme page dimensions.");
                double height = 1000 * h / w;
                // Page space to drawing units, from three points (PDFium applies crop box and rotation).
                const int Px = 1_000_000;
                int py = (int)Math.Round(Px * h / w);
                (double X, double Y) Dev(double x, double y)
                {
                    FPDF_PageToDevice(page, 0, 0, Px, py, 0, x, y, out int dx, out int dy);
                    return (dx / 1000.0, dy / 1000.0);
                }
                var o = Dev(0, 0); var ux = Dev(1000, 0); var uy = Dev(0, 1000);
                var toDevice = new Matrix
                {
                    A = (float)((ux.X - o.X) / 1000), B = (float)((ux.Y - o.Y) / 1000),
                    C = (float)((uy.X - o.X) / 1000), D = (float)((uy.Y - o.Y) / 1000), E = (float)o.X, F = (float)o.Y
                };
                var xy = new List<float>(4096); var flags = new List<byte>(1024);
                bool truncated = false;
                void Add(double x1, double y1, double x2, double y2, byte kind)
                {
                    if (flags.Count >= Linework.MaxSegments) { truncated = true; return; }
                    if (x1 == x2 && y1 == y2) return;
                    if (Math.Max(x1, x2) < 0 || Math.Min(x1, x2) > 1000 || Math.Max(y1, y2) < 0 || Math.Min(y1, y2) > height) return;
                    if (!double.IsFinite(x1 + y1 + x2 + y2)) return;
                    xy.Add((float)x1); xy.Add((float)y1); xy.Add((float)x2); xy.Add((float)y2); flags.Add(kind);
                }
                void Path(nint obj, Matrix m)
                {
                    if (FPDFPath_GetDrawMode(obj, out int fill, out int stroke) != 0 && fill == 0 && stroke == 0) return; // clipping only: invisible
                    int n = FPDFPath_CountSegments(obj);
                    (double X, double Y) cur = (0, 0), first = (0, 0);
                    var bez = new List<(double X, double Y)>(3);
                    for (int i = 0; i < n && !truncated; i++)
                    {
                        nint seg = FPDFPath_GetPathSegment(obj, i);
                        if (seg == 0 || FPDFPathSegment_GetPoint(seg, out float x, out float y) == 0) continue;
                        var d = (X: (double)m.A * x + m.C * y + m.E, Y: (double)m.B * x + m.D * y + m.F);
                        switch (FPDFPathSegment_GetType(seg))
                        {
                            case 2: cur = first = d; bez.Clear(); break; // move to
                            case 0: Add(cur.X, cur.Y, d.X, d.Y, Linework.Line); cur = d; break; // line to
                            case 1: // curve to: three points (two controls, then the end)
                                bez.Add(d);
                                if (bez.Count == 3)
                                {
                                    var (p0, p1, p2, p3) = (cur, bez[0], bez[1], bez[2]);
                                    var prev = p0;
                                    for (int k = 1; k <= 4; k++)
                                    {
                                        double t = k / 4.0, u = 1 - t;
                                        var q = (X: u * u * u * p0.X + 3 * u * u * t * p1.X + 3 * u * t * t * p2.X + t * t * t * p3.X,
                                                 Y: u * u * u * p0.Y + 3 * u * u * t * p1.Y + 3 * u * t * t * p2.Y + t * t * t * p3.Y);
                                        byte kind = (byte)(Linework.Curve | (k == 1 ? Linework.StartEnd : 0) | (k == 4 ? Linework.FinishEnd : 0));
                                        Add(prev.X, prev.Y, q.X, q.Y, kind); prev = q;
                                    }
                                    cur = p3; bez.Clear();
                                }
                                break;
                        }
                        if (FPDFPathSegment_GetClose(seg) != 0 && cur != first) { Add(cur.X, cur.Y, first.X, first.Y, Linework.Line); cur = first; }
                    }
                }
                void Visit(nint obj, Matrix parent, int depth)
                {
                    if (truncated || depth > 32) return;
                    int type = FPDFPageObj_GetType(obj);
                    if (type is not (2 or 5)) return; // paths and reused blocks (form objects) only
                    var own = FPDFPageObj_GetMatrix(obj, out var mm) != 0 ? mm : new Matrix { A = 1, D = 1 };
                    var m = Then(own, parent);
                    if (type == 2) { Path(obj, m); return; }
                    int n = FPDFFormObj_CountObjects(obj);
                    for (int i = 0; i < n; i++) Visit(FPDFFormObj_GetObject(obj, (nuint)i), m, depth + 1);
                }
                int count = FPDFPage_CountObjects(page);
                for (int i = 0; i < count && !truncated; i++) Visit(FPDFPage_GetObject(page, i), toDevice, 0);

                var glyphs = new List<Glyph>();
                nint text = FPDFText_LoadPage(page);
                if (text != 0)
                    try
                    {
                        int chars = FPDFText_CountChars(text);
                        for (int i = 0; i < chars; i++)
                        {
                            uint u = FPDFText_GetUnicode(text, i);
                            char ch = u is > 0 and <= 0xFFFF ? (char)u : ' ';
                            if (FPDFText_GetCharBox(text, i, out double l, out double r, out double b, out double t) != 0 && (r > l || t > b))
                            {
                                double[] xs = new double[4], ys = new double[4];
                                int k = 0;
                                foreach (var (px, pyy) in new[] { (l, b), (r, b), (l, t), (r, t) })
                                {
                                    xs[k] = toDevice.A * px + toDevice.C * pyy + toDevice.E; ys[k] = toDevice.B * px + toDevice.D * pyy + toDevice.F; k++;
                                }
                                float ox = float.NaN, oy = float.NaN;
                                if (FPDFText_GetCharOrigin(text, i, out double gx, out double gy) != 0)
                                {
                                    ox = (float)(toDevice.A * gx + toDevice.C * gy + toDevice.E); oy = (float)(toDevice.B * gx + toDevice.D * gy + toDevice.F);
                                }
                                glyphs.Add(new(ch, (float)xs.Min(), (float)ys.Min(), (float)xs.Max(), (float)ys.Max(), ox, oy));
                            }
                            else glyphs.Add(new(ch, 0, 0, 0, 0));
                        }
                    }
                    finally { FPDFText_ClosePage(text); }
                var lines = new Linework(xy.ToArray(), flags.ToArray(), height, truncated);
                return new(lines, TextRun.Group(glyphs), (decimal)Math.Round(w / 72, 4), height);
            }
            finally { FPDF_ClosePage(page); }
        }
    }
    // Apply `first`, then `second` (PDF row-vector convention).
    static Matrix Then(Matrix first, Matrix second) => new()
    {
        A = first.A * second.A + first.B * second.C, B = first.A * second.B + first.B * second.D,
        C = first.C * second.A + first.D * second.C, D = first.C * second.B + first.D * second.D,
        E = first.E * second.A + first.F * second.C + second.E, F = first.E * second.B + first.F * second.D + second.F
    };

    public void Dispose()
    {
        lock (Gate)
        {
            if (doc != 0) { FPDF_CloseDocument(doc); doc = 0; }
            if (acquired) { view!.SafeMemoryMappedViewHandle.ReleasePointer(); acquired = false; }
            view?.Dispose(); map?.Dispose(); file.Dispose();
        }
    }
}
