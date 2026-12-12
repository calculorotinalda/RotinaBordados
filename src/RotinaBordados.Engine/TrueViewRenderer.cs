using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using RotinaBordados.Domain;

namespace RotinaBordados.Engine;

public sealed class RenderOptions
{
    public ViewRenderMode Mode { get; set; } = ViewRenderMode.TrueView3D;
    public bool ShowGrid { get; set; } = true;
    public bool ShowHoop { get; set; } = true;
    public bool ShowConnectors { get; set; } = false;
    public bool ShowOrigin { get; set; } = true;
    public bool DarkCanvas { get; set; } = false;
    public float GridSpacingMm { get; set; } = 10f;
    public Guid? SelectedObjectId { get; set; }
    public int? SimulatorMaxStitch { get; set; }
}

public static class TrueViewRenderer
{
    public static void Render(
        Graphics g,
        EmbroideryDesign design,
        Rectangle viewport,
        float pixelsPerMm,
        PointF panOffsetPx,
        RenderOptions options)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        Color bg = options.DarkCanvas ? Color.FromArgb(24, 29, 41) : Color.FromArgb(242, 244, 248);
        using (var bgBrush = new SolidBrush(bg))
            g.FillRectangle(bgBrush, viewport);

        float originX = viewport.Left + viewport.Width * 0.5f + panOffsetPx.X;
        float originY = viewport.Top + viewport.Height * 0.5f + panOffsetPx.Y;

        PointF MmToPx(float mx, float my) => new(originX + mx * pixelsPerMm, originY - my * pixelsPerMm);

        // 1. Metric Grid
        if (options.ShowGrid && pixelsPerMm >= 1.2f)
        {
            DrawGrid(g, viewport, originX, originY, pixelsPerMm, options.GridSpacingMm, options.DarkCanvas);
        }

        // 2. Embroidery Hoop
        if (options.ShowHoop && design.HoopWidthMm > 10 && design.HoopHeightMm > 10)
        {
            DrawHoop(g, originX, originY, pixelsPerMm, design.HoopWidthMm, design.HoopHeightMm, options.DarkCanvas);
        }

        // 3. Origin Crosshair (0,0)
        if (options.ShowOrigin)
        {
            using var crossPen = new Pen(Color.FromArgb(220, 220, 50, 50), 1.4f);
            g.DrawLine(crossPen, originX - 8, originY, originX + 8, originY);
            g.DrawLine(crossPen, originX, originY - 8, originX, originY + 8);
            g.DrawRectangle(crossPen, originX - 3.5f, originY - 3.5f, 7f, 7f);
        }

        // 4. Stitches & Outlines
        var compiled = StitchGenerator.CompileDesign(design);
        int maxCount = options.SimulatorMaxStitch.HasValue
            ? Math.Clamp(options.SimulatorMaxStitch.Value, 0, compiled.Count)
            : compiled.Count;

        if (options.Mode == ViewRenderMode.OutlineVector)
        {
            DrawVectorOutlines(g, design, MmToPx);
        }
        else
        {
            DrawStitches(g, design, compiled, maxCount, pixelsPerMm, MmToPx, options);
        }

        // 5. Simulator live needle cursor
        if (options.SimulatorMaxStitch.HasValue && maxCount > 0 && maxCount <= compiled.Count)
        {
            var cur = compiled[Math.Min(maxCount - 1, compiled.Count - 1)];
            var np = MmToPx(cur.X, cur.Y);
            using var glow = new SolidBrush(Color.FromArgb(110, 245, 192, 42));
            using var ring = new Pen(Color.FromArgb(245, 158, 11), 2.2f);
            g.FillEllipse(glow, np.X - 11, np.Y - 11, 22, 22);
            g.DrawEllipse(ring, np.X - 7, np.Y - 7, 14, 14);
            g.FillEllipse(Brushes.White, np.X - 2.5f, np.Y - 2.5f, 5, 5);
        }

        // 6. Selection Bounding Box + Handles
        if (options.SelectedObjectId.HasValue)
        {
            var sel = design.Objects.FirstOrDefault(o => o.Id == options.SelectedObjectId.Value);
            if (sel != null)
            {
                var b = sel.GetBounds();
                if (!b.IsEmpty)
                {
                    var tl = MmToPx(b.MinX, b.MaxY);
                    var br = MmToPx(b.MaxX, b.MinY);
                    var rect = RectangleF.FromLTRB(tl.X - 3, tl.Y - 3, br.X + 3, br.Y + 3);
                    using var selPen = new Pen(Color.FromArgb(245, 158, 11), 1.6f) { DashStyle = DashStyle.Dash };
                    g.DrawRectangle(selPen, rect.X, rect.Y, rect.Width, rect.Height);

                    // 8 resize handles
                    float hs = 6f;
                    PointF[] handles =
                    {
                        new(rect.Left, rect.Top), new((rect.Left + rect.Right) / 2, rect.Top), new(rect.Right, rect.Top),
                        new(rect.Right, (rect.Top + rect.Bottom) / 2), new(rect.Right, rect.Bottom),
                        new((rect.Left + rect.Right) / 2, rect.Bottom), new(rect.Left, rect.Bottom),
                        new(rect.Left, (rect.Top + rect.Bottom) / 2)
                    };
                    using var hBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
                    using var hPen = new Pen(Color.FromArgb(245, 192, 42), 1.4f);
                    foreach (var hp in handles)
                    {
                        g.FillRectangle(hBrush, hp.X - hs / 2, hp.Y - hs / 2, hs, hs);
                        g.DrawRectangle(hPen, hp.X - hs / 2, hp.Y - hs / 2, hs, hs);
                    }
                }
            }
        }
    }

    private static void DrawGrid(Graphics g, Rectangle vp, float ox, float oy, float ppm, float stepMm, bool dark)
    {
        float stepPx = stepMm * ppm;
        if (stepPx < 6f) stepPx *= 2f;

        Color lineCol = dark ? Color.FromArgb(38, 46, 64) : Color.FromArgb(215, 220, 228);
        Color axisCol = dark ? Color.FromArgb(62, 74, 98) : Color.FromArgb(176, 184, 198);

        using var gridPen = new Pen(lineCol, 1f);
        using var axisPen = new Pen(axisCol, 1.2f);

        float startX = ox - MathF.Ceiling((ox - vp.Left) / stepPx) * stepPx;
        for (float x = startX; x <= vp.Right; x += stepPx)
            g.DrawLine(MathF.Abs(x - ox) < 1f ? axisPen : gridPen, x, vp.Top, x, vp.Bottom);

        float startY = oy - MathF.Ceiling((oy - vp.Top) / stepPx) * stepPx;
        for (float y = startY; y <= vp.Bottom; y += stepPx)
            g.DrawLine(MathF.Abs(y - oy) < 1f ? axisPen : gridPen, vp.Left, y, vp.Right, y);
    }

    private static void DrawHoop(Graphics g, float ox, float oy, float ppm, float wMm, float hMm, bool dark)
    {
        float pw = wMm * ppm;
        float ph = hMm * ppm;
        var rect = new RectangleF(ox - pw * 0.5f, oy - ph * 0.5f, pw, ph);
        using var path = RoundedRect(rect, MathF.Min(28f, pw * 0.08f));
        using var hoopPen = new Pen(dark ? Color.FromArgb(120, 245, 192, 42) : Color.FromArgb(150, 90, 108, 134), 2f)
        {
            DashStyle = DashStyle.DashDot
        };
        g.DrawPath(hoopPen, path);
    }

    private static void DrawVectorOutlines(Graphics g, EmbroideryDesign design, Func<float, float, PointF> mmToPx)
    {
        foreach (var obj in design.Objects.Where(o => o.IsVisible))
        {
            var tc = design.GetThreadColor(obj.ColorIndex);
            using var pen = new Pen(Color.FromArgb(tc.R, tc.G, tc.B), 1.8f);
            if (obj.ControlPoints.Count >= 2)
            {
                var pts = obj.ControlPoints.Select(p => mmToPx(p.X, p.Y)).ToArray();
                if (obj.ShapeKind == ShapeKind.Rectangle)
                {
                    var r = RectangleF.FromLTRB(MathF.Min(pts[0].X, pts[^1].X), MathF.Min(pts[0].Y, pts[^1].Y),
                                                MathF.Max(pts[0].X, pts[^1].X), MathF.Max(pts[0].Y, pts[^1].Y));
                    g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
                }
                else if (obj.ShapeKind == ShapeKind.Ellipse)
                {
                    var r = RectangleF.FromLTRB(MathF.Min(pts[0].X, pts[^1].X), MathF.Min(pts[0].Y, pts[^1].Y),
                                                MathF.Max(pts[0].X, pts[^1].X), MathF.Max(pts[0].Y, pts[^1].Y));
                    g.DrawEllipse(pen, r);
                }
                else if (obj.ShapeKind is ShapeKind.Polygon or ShapeKind.Star or ShapeKind.Heart)
                {
                    g.DrawPolygon(pen, pts);
                }
                else
                {
                    g.DrawLines(pen, pts);
                }
            }
        }
    }

    private static void DrawStitches(
        Graphics g,
        EmbroideryDesign design,
        List<StitchPoint> stitches,
        int maxCount,
        float ppm,
        Func<float, float, PointF> mmToPx,
        RenderOptions options)
    {
        if (maxCount < 2) return;

        bool isTrueView = options.Mode == ViewRenderMode.TrueView3D;
        bool showNeedles = options.Mode == ViewRenderMode.NeedlePoints;

        float threadWidthPx = Math.Clamp(ppm * 0.42f, 1.1f, 4.8f);
        float hiWidthPx = Math.Clamp(threadWidthPx * 0.36f, 0.6f, 1.8f);

        using var jumpPen = new Pen(Color.FromArgb(140, 148, 163, 184), 1f) { DashStyle = DashStyle.Dot };

        // Cache pens per color index for high performance
        var shadowPens = new Dictionary<int, Pen>();
        var mainPens = new Dictionary<int, Pen>();
        var hiPens = new Dictionary<int, Pen>();

        try
        {
            StitchPoint? prev = null;
            for (int i = 0; i < maxCount; i++)
            {
                var cur = stitches[i];
                if (cur.Command is StitchCommandType.ColorChange or StitchCommandType.Trim or StitchCommandType.End)
                {
                    prev = cur;
                    continue;
                }

                if (prev != null && prev.Command != StitchCommandType.ColorChange)
                {
                    var p1 = mmToPx(prev.X, prev.Y);
                    var p2 = mmToPx(cur.X, cur.Y);

                    if (cur.Command == StitchCommandType.Jump)
                    {
                        if (options.ShowConnectors)
                            g.DrawLine(jumpPen, p1, p2);
                    }
                    else
                    {
                        int cIdx = cur.ColorIndex;
                        if (!mainPens.TryGetValue(cIdx, out var mPen))
                        {
                            var tc = design.GetThreadColor(cIdx);
                            var baseCol = Color.FromArgb(tc.R, tc.G, tc.B);
                            var darkCol = Color.FromArgb(200, (int)(tc.R * 0.52), (int)(tc.G * 0.52), (int)(tc.B * 0.52));
                            var lightCol = Color.FromArgb(145, Math.Min(255, tc.R + 75), Math.Min(255, tc.G + 75), Math.Min(255, tc.B + 75));

                            mPen = new Pen(baseCol, isTrueView ? threadWidthPx : Math.Clamp(ppm * 0.28f, 1f, 2.2f))
                            {
                                StartCap = LineCap.Round,
                                EndCap = LineCap.Round
                            };
                            mainPens[cIdx] = mPen;
                            shadowPens[cIdx] = new Pen(darkCol, threadWidthPx + 0.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                            hiPens[cIdx] = new Pen(lightCol, hiWidthPx) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        }

                        if (isTrueView)
                        {
                            // 3D yarn shading: subtle bottom-right drop shadow, main thread cylinder, top-left specular gleam
                            g.DrawLine(shadowPens[cIdx], p1.X + 0.5f, p1.Y + 0.6f, p2.X + 0.5f, p2.Y + 0.6f);
                            g.DrawLine(mPen, p1, p2);
                            g.DrawLine(hiPens[cIdx], p1.X - 0.35f, p1.Y - 0.35f, p2.X - 0.35f, p2.Y - 0.35f);
                        }
                        else
                        {
                            g.DrawLine(mPen, p1, p2);
                            if (showNeedles)
                                g.FillEllipse(Brushes.Black, p2.X - 1.5f, p2.Y - 1.5f, 3f, 3f);
                        }
                    }
                }
                prev = cur;
            }
        }
        finally
        {
            foreach (var p in shadowPens.Values) p.Dispose();
            foreach (var p in mainPens.Values) p.Dispose();
            foreach (var p in hiPens.Values) p.Dispose();
        }
    }

    public static byte[] RenderThumbnailPng(EmbroideryDesign design, int width = 320, int height = 220, bool darkBg = false)
    {
        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        var b = design.GetBounds();

        float ppm = 1.5f;
        PointF pan = PointF.Empty;
        if (!b.IsEmpty && b.Width > 0.1f && b.Height > 0.1f)
        {
            float sx = (width - 28f) / b.Width;
            float sy = (height - 28f) / b.Height;
            ppm = Math.Clamp(MathF.Min(sx, sy), 0.3f, 25f);
            pan = new PointF(-b.Center.X * ppm, b.Center.Y * ppm);
        }

        Render(g, design, new Rectangle(0, 0, width, height), ppm, pan, new RenderOptions
        {
            Mode = ViewRenderMode.TrueView3D,
            ShowGrid = false,
            ShowHoop = false,
            ShowOrigin = false,
            DarkCanvas = darkBg
        });

        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
