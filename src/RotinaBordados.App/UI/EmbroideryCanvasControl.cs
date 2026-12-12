using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using RotinaBordados.Domain;
using RotinaBordados.Engine;

namespace RotinaBordados.App.UI;

public sealed class EmbroideryCanvasControl : Control
{
    private const int RulerSize = 26;

    private EmbroideryDesign _design = new();
    private float _pixelsPerMm = 3.2f;
    private PointF _panOffsetPx = PointF.Empty;

    private bool _isPanning;
    private Point _lastMousePx;

    private bool _isDraggingObject;
    private Guid? _draggingObjectId;
    private PointMm _dragStartMm;
    private PointMm _dragAccumMm;

    private bool _isResizingObject;
    private Guid? _resizingObjectId;
    private PointMm _resizeAnchorMm;
    private BoundsMm _resizeOrigBounds;
    private PointMm _resizeCurrentMm;

    private bool _isDrawingDrag;
    private PointMm _drawStartMm;
    private PointMm _drawCurrentMm;

    private bool _isFreehandActive;
    private readonly List<PointMm> _freehandDraft = new();
    private readonly List<PointMm> _polyDraft = new();
    private PointMm _cursorMm;

    public RenderOptions RenderOptions { get; } = new();
    public CanvasTool ActiveTool { get; set; } = CanvasTool.Select;
    public float ZoomPercent => MathF.Round(_pixelsPerMm / 3.2f * 100f);

    public event EventHandler<PointMm>? CursorMovedMm;
    public event EventHandler<Guid?>? ObjectClicked;
    public event EventHandler<(Guid ObjectId, float Dx, float Dy)>? ObjectMoved;
    public event EventHandler<(Guid ObjectId, PointMm Anchor, float ScaleX, float ScaleY)>? ObjectScaled;
    public event EventHandler<EmbroideryObject>? ObjectDigitized;
    public event EventHandler<(List<EmbroideryObject> Objects, string Description)>? ObjectsBatchDigitized;
    public event EventHandler<PointMm>? LetteringSpotClicked;
    public event EventHandler<string>? MeasurementUpdated;

    public EmbroideryCanvasControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Cross;
    }

    public void SetDesign(EmbroideryDesign design, Guid? selectedObjectId)
    {
        _design = design;
        RenderOptions.SelectedObjectId = selectedObjectId;
        Invalidate();
    }

    public void CancelDraft()
    {
        _polyDraft.Clear();
        _freehandDraft.Clear();
        _isFreehandActive = false;
        _isDrawingDrag = false;
        _isResizingObject = false;
        _isDraggingObject = false;
        Invalidate();
    }

    public void ZoomToFit()
    {
        var vp = GetCanvasViewport();
        if (vp.Width <= 40 || vp.Height <= 40) return;

        var b = _design.GetBounds();
        float w = b.IsEmpty || b.Width < 10 ? _design.HoopWidthMm : MathF.Max(b.Width * 1.15f, 30f);
        float h = b.IsEmpty || b.Height < 10 ? _design.HoopHeightMm : MathF.Max(b.Height * 1.15f, 30f);

        _pixelsPerMm = Math.Clamp(MathF.Min((vp.Width - 40f) / w, (vp.Height - 40f) / h), 0.5f, 25f);
        var center = b.IsEmpty ? new PointMm(0, 0) : b.Center;
        _panOffsetPx = new PointF(-center.X * _pixelsPerMm, center.Y * _pixelsPerMm);
        Invalidate();
    }

    public void ZoomBy(float factor)
    {
        _pixelsPerMm = Math.Clamp(_pixelsPerMm * factor, 0.4f, 35f);
        Invalidate();
    }

    private Rectangle GetCanvasViewport() => new(RulerSize, RulerSize, Math.Max(1, Width - RulerSize), Math.Max(1, Height - RulerSize));

    private PointMm PxToMm(Point px)
    {
        var vp = GetCanvasViewport();
        float ox = vp.Left + vp.Width * 0.5f + _panOffsetPx.X;
        float oy = vp.Top + vp.Height * 0.5f + _panOffsetPx.Y;
        return new PointMm((px.X - ox) / _pixelsPerMm, (oy - px.Y) / _pixelsPerMm);
    }

    private PointF MmToPx(PointMm mm)
    {
        var vp = GetCanvasViewport();
        float ox = vp.Left + vp.Width * 0.5f + _panOffsetPx.X;
        float oy = vp.Top + vp.Height * 0.5f + _panOffsetPx.Y;
        return new PointF(ox + mm.X * _pixelsPerMm, oy - mm.Y * _pixelsPerMm);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        var vp = GetCanvasViewport();

        var prevClip = g.Clip;
        g.SetClip(vp);
        TrueViewRenderer.Render(g, _design, vp, _pixelsPerMm, _panOffsetPx, RenderOptions);

        DrawInteractiveOverlay(g);
        DrawActiveToolHint(g, vp);
        g.Clip = prevClip;

        DrawRulers(g, vp);
    }

    private void DrawInteractiveOverlay(Graphics g)
    {
        if (_freehandDraft.Count >= 2)
        {
            using var pen = new Pen(StudioTheme.RoseAccent, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var pts = _freehandDraft.Select(MmToPx).ToArray();
            g.DrawLines(pen, pts);
            if (ActiveTool == CanvasTool.TatamiPolygon && pts.Length >= 3)
            {
                using var fill = new SolidBrush(Color.FromArgb(45, StudioTheme.RoseAccent));
                g.FillPolygon(fill, pts);
            }
        }
        else if (_polyDraft.Count > 0)
        {
            using var pen = new Pen(StudioTheme.RoseAccent, 2f) { DashStyle = DashStyle.Dash };
            var pts = _polyDraft.Select(MmToPx).Append(MmToPx(_cursorMm)).ToArray();
            if (pts.Length >= 2) g.DrawLines(pen, pts);
            if (ActiveTool == CanvasTool.TatamiPolygon && pts.Length >= 3)
            {
                using var fill = new SolidBrush(Color.FromArgb(40, StudioTheme.RoseAccent));
                g.FillPolygon(fill, pts);
            }
            foreach (var p in _polyDraft)
            {
                var px = MmToPx(p);
                g.FillEllipse(Brushes.Gold, px.X - 3.5f, px.Y - 3.5f, 7f, 7f);
            }
        }
        else if (_isDrawingDrag)
        {
            var p1 = MmToPx(_drawStartMm);
            var p2 = MmToPx(_drawCurrentMm);
            var rect = RectangleF.FromLTRB(MathF.Min(p1.X, p2.X), MathF.Min(p1.Y, p2.Y), MathF.Max(p1.X, p2.X), MathF.Max(p1.Y, p2.Y));
            using var pen = new Pen(StudioTheme.GoldBright, 2f) { DashStyle = DashStyle.Dash };

            if (ActiveTool == CanvasTool.Rectangle)
            {
                using var fill = new SolidBrush(Color.FromArgb(38, StudioTheme.GoldBright));
                g.FillRectangle(fill, rect);
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                DrawBadge(g, $"{MathF.Abs(_drawCurrentMm.X - _drawStartMm.X):F1} × {MathF.Abs(_drawCurrentMm.Y - _drawStartMm.Y):F1} mm", rect.Right + 6, rect.Bottom + 4);
            }
            else if (ActiveTool == CanvasTool.Ellipse)
            {
                using var fill = new SolidBrush(Color.FromArgb(38, StudioTheme.GoldBright));
                g.FillEllipse(fill, rect);
                g.DrawEllipse(pen, rect);
                DrawBadge(g, $"{MathF.Abs(_drawCurrentMm.X - _drawStartMm.X):F1} × {MathF.Abs(_drawCurrentMm.Y - _drawStartMm.Y):F1} mm", rect.Right + 6, rect.Bottom + 4);
            }
            else if (ActiveTool == CanvasTool.Measure)
            {
                g.DrawLine(pen, p1, p2);
                g.FillEllipse(Brushes.Gold, p1.X - 3, p1.Y - 3, 6, 6);
                g.FillEllipse(Brushes.Gold, p2.X - 3, p2.Y - 3, 6, 6);
                float dist = _drawStartMm.DistanceTo(_drawCurrentMm);
                float ang = MathF.Atan2(_drawCurrentMm.Y - _drawStartMm.Y, _drawCurrentMm.X - _drawStartMm.X) * 180f / MathF.PI;
                DrawBadge(g, $"{dist:F2} mm ({ang:F0}°)", (p1.X + p2.X) * 0.5f - 36, (p1.Y + p2.Y) * 0.5f - 24);
            }
        }
        else if (_isResizingObject && _resizingObjectId.HasValue)
        {
            var p1 = MmToPx(_resizeAnchorMm);
            var p2 = MmToPx(_resizeCurrentMm);
            var rect = RectangleF.FromLTRB(MathF.Min(p1.X, p2.X), MathF.Min(p1.Y, p2.Y), MathF.Max(p1.X, p2.X), MathF.Max(p1.Y, p2.Y));
            using var pen = new Pen(StudioTheme.EmeraldAccent, 2f) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            DrawBadge(g, $"{MathF.Abs(_resizeCurrentMm.X - _resizeAnchorMm.X):F1} × {MathF.Abs(_resizeCurrentMm.Y - _resizeAnchorMm.Y):F1} mm", rect.Right + 6, rect.Bottom + 4);
        }
    }

    private void DrawActiveToolHint(Graphics g, Rectangle vp)
    {
        string hint = ActiveTool switch
        {
            CanvasTool.Select => "Selecionar: Clique num objeto para editar • Arraste para mover • Arraste cantos para redimensionar",
            CanvasTool.Pan => "Mover Vista: Arraste para deslocar o bastidor • Roda do rato para Zoom",
            CanvasTool.RunLine => "Ponto Corrido: Arraste para desenhar livremente OU clique ponto-a-ponto (Enter / Botão Direito para terminar)",
            CanvasTool.SatinColumn => "Ponto Cheio (Satin): Arraste para desenhar coluna livre OU clique ponto-a-ponto (Enter / Botão Direito para terminar)",
            CanvasTool.TatamiPolygon => "Enchimento Tatami: Arraste para contornar forma livre OU clique vértices (Enter / Botão Direito para fechar)",
            CanvasTool.Rectangle => "Retângulo Tatami: Clique e arraste no ecrã para desenhar",
            CanvasTool.Ellipse => "Elipse Satin: Clique e arraste no ecrã para desenhar",
            CanvasTool.CollarTemplate => "Molde Gola: Clique no ecrã para inserir o molde de gola",
            CanvasTool.FloralStamp => "Ramo Floral: Clique em qualquer ponto do ecrã para carimbar uma flor bordada",
            CanvasTool.Lettering => "Letras / Monograma: Clique no ecrã para inserir texto bordado personalizado",
            CanvasTool.Measure => "Régua: Clique e arraste entre dois pontos para medir em mm",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(hint)) return;

        var sz = g.MeasureString(hint, StudioTheme.FontSmall);
        var box = new RectangleF(vp.Left + 10, vp.Top + 8, sz.Width + 18, 22);
        using var bg = new SolidBrush(Color.FromArgb(205, 15, 23, 42));
        using var border = new Pen(Color.FromArgb(160, 212, 175, 55), 1f);
        g.FillRectangle(bg, box);
        g.DrawRectangle(border, box.X, box.Y, box.Width, box.Height);
        g.DrawString(hint, StudioTheme.FontSmall, Brushes.WhiteSmoke, box.X + 9, box.Y + 4);
    }

    private static void DrawBadge(Graphics g, string text, float x, float y)
    {
        var sz = g.MeasureString(text, StudioTheme.FontBold);
        using var bg = new SolidBrush(Color.FromArgb(225, 15, 23, 42));
        using var border = new Pen(StudioTheme.GoldAccent, 1f);
        g.FillRectangle(bg, x, y, sz.Width + 12, sz.Height + 4);
        g.DrawRectangle(border, x, y, sz.Width + 12, sz.Height + 4);
        g.DrawString(text, StudioTheme.FontBold, Brushes.Gold, x + 6, y + 2);
    }

    private void DrawRulers(Graphics g, Rectangle vp)
    {
        using var rBg = new SolidBrush(StudioTheme.BgDeep);
        using var rLine = new Pen(StudioTheme.BorderSubtle);
        using var tickPen = new Pen(StudioTheme.TextMuted);
        using var font = new Font("Segoe UI", 7.2f);
        using var txtBrush = new SolidBrush(StudioTheme.TextMuted);

        g.FillRectangle(rBg, 0, 0, Width, RulerSize);
        g.FillRectangle(rBg, 0, 0, RulerSize, Height);
        g.DrawLine(rLine, RulerSize, 0, RulerSize, Height);
        g.DrawLine(rLine, 0, RulerSize, Width, RulerSize);
        g.DrawString("mm", font, Brushes.Gold, 3, 6);

        float ox = vp.Left + vp.Width * 0.5f + _panOffsetPx.X;
        float oy = vp.Top + vp.Height * 0.5f + _panOffsetPx.Y;

        float stepMm = _pixelsPerMm switch
        {
            > 8f => 5f,
            > 3.5f => 10f,
            > 1.5f => 20f,
            _ => 40f
        };

        float minMmX = MathF.Floor((vp.Left - ox) / _pixelsPerMm / stepMm) * stepMm;
        float maxMmX = MathF.Ceiling((vp.Right - ox) / _pixelsPerMm / stepMm) * stepMm;
        for (float mx = minMmX; mx <= maxMmX; mx += stepMm)
        {
            float px = ox + mx * _pixelsPerMm;
            if (px < RulerSize || px > Width) continue;
            g.DrawLine(tickPen, px, RulerSize - 8, px, RulerSize);
            g.DrawString($"{mx:0}", font, txtBrush, px + 2, 2);
        }

        float minMmY = MathF.Floor((oy - vp.Bottom) / _pixelsPerMm / stepMm) * stepMm;
        float maxMmY = MathF.Ceiling((oy - vp.Top) / _pixelsPerMm / stepMm) * stepMm;
        for (float my = minMmY; my <= maxMmY; my += stepMm)
        {
            float py = oy - my * _pixelsPerMm;
            if (py < RulerSize || py > Height) continue;
            g.DrawLine(tickPen, RulerSize - 8, py, RulerSize, py);
            g.DrawString($"{my:0}", font, txtBrush, 1, py + 1);
        }

        var cpx = MmToPx(_cursorMm);
        using var curPen = new Pen(StudioTheme.GoldBright, 1.5f);
        if (cpx.X >= RulerSize && cpx.X <= Width) g.DrawLine(curPen, cpx.X, 0, cpx.X, RulerSize);
        if (cpx.Y >= RulerSize && cpx.Y <= Height) g.DrawLine(curPen, 0, cpx.Y, RulerSize, cpx.Y);
    }

    protected override bool IsInputKey(Keys keyData)
        => keyData is Keys.Enter or Keys.Escape || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter && _polyDraft.Count >= 2)
        {
            FinishPathObject(new List<PointMm>(_polyDraft));
            _polyDraft.Clear();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Escape)
        {
            CancelDraft();
            e.Handled = true;
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var beforeMm = PxToMm(e.Location);
        float factor = e.Delta > 0 ? 1.16f : 1f / 1.16f;
        _pixelsPerMm = Math.Clamp(_pixelsPerMm * factor, 0.4f, 35f);
        var afterPx = MmToPx(beforeMm);
        _panOffsetPx = new PointF(_panOffsetPx.X + (e.X - afterPx.X), _panOffsetPx.Y + (e.Y - afterPx.Y));
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var mm = PxToMm(e.Location);
        _cursorMm = mm;

        if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && ActiveTool == CanvasTool.Pan))
        {
            _isPanning = true;
            _lastMousePx = e.Location;
            Cursor = Cursors.SizeAll;
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            if (_polyDraft.Count >= 2)
            {
                FinishPathObject(new List<PointMm>(_polyDraft));
                _polyDraft.Clear();
            }
            else
            {
                CancelDraft();
            }
            return;
        }

        if (e.Button != MouseButtons.Left) return;

        switch (ActiveTool)
        {
            case CanvasTool.Select:
                // Check resize corner handles on currently selected object first
                if (TryBeginResizeHandle(e.Location, mm))
                    return;

                var hit = HitTest(mm);
                ObjectClicked?.Invoke(this, hit?.Id);
                if (hit != null && !hit.IsLocked)
                {
                    _isDraggingObject = true;
                    _draggingObjectId = hit.Id;
                    _dragStartMm = mm;
                    _dragAccumMm = new PointMm(0, 0);
                }
                break;

            case CanvasTool.RunLine:
            case CanvasTool.SatinColumn:
            case CanvasTool.TatamiPolygon:
                // Support BOTH freehand drag AND click-by-click polygon/polyline
                _isFreehandActive = true;
                _freehandDraft.Clear();
                _freehandDraft.Add(mm);
                Invalidate();
                break;

            case CanvasTool.Rectangle:
            case CanvasTool.Ellipse:
            case CanvasTool.Measure:
                _isDrawingDrag = true;
                _drawStartMm = mm;
                _drawCurrentMm = mm;
                Invalidate();
                break;

            case CanvasTool.FloralStamp:
                var flowerObjs = DesignTemplates.CreatePinkFlowerCluster(mm.X, mm.Y, $"Flor_{DateTime.Now:ss}", 1.0f);
                ObjectsBatchDigitized?.Invoke(this, (flowerObjs, "Ramo Floral"));
                break;

            case CanvasTool.CollarTemplate:
                var collar = DesignTemplates.CreateCollarOutlineObject(1.0f);
                if (MathF.Abs(mm.X) > 25f || MathF.Abs(mm.Y) > 25f)
                    collar.Translate(mm.X, mm.Y);
                ObjectDigitized?.Invoke(this, collar);
                break;

            case CanvasTool.Lettering:
                LetteringSpotClicked?.Invoke(this, mm);
                break;
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_polyDraft.Count >= 2)
        {
            FinishPathObject(new List<PointMm>(_polyDraft));
            _polyDraft.Clear();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var mm = PxToMm(e.Location);
        _cursorMm = mm;
        CursorMovedMm?.Invoke(this, mm);

        if (_isPanning)
        {
            _panOffsetPx = new PointF(_panOffsetPx.X + (e.X - _lastMousePx.X), _panOffsetPx.Y + (e.Y - _lastMousePx.Y));
            _lastMousePx = e.Location;
            Invalidate();
            return;
        }

        if (_isResizingObject)
        {
            _resizeCurrentMm = mm;
            Invalidate();
            return;
        }

        if (_isDraggingObject && _draggingObjectId.HasValue)
        {
            float dx = mm.X - _dragStartMm.X - _dragAccumMm.X;
            float dy = mm.Y - _dragStartMm.Y - _dragAccumMm.Y;
            var obj = _design.Objects.FirstOrDefault(o => o.Id == _draggingObjectId.Value);
            if (obj != null)
            {
                obj.Translate(dx, dy);
                _dragAccumMm = new PointMm(_dragAccumMm.X + dx, _dragAccumMm.Y + dy);
                Invalidate();
            }
            return;
        }

        if (_isFreehandActive && _freehandDraft.Count > 0)
        {
            if (_freehandDraft[^1].DistanceTo(mm) >= 1.8f)
            {
                _freehandDraft.Add(mm);
                Invalidate();
            }
            return;
        }

        if (_isDrawingDrag)
        {
            _drawCurrentMm = mm;
            if (ActiveTool == CanvasTool.Measure)
                MeasurementUpdated?.Invoke(this, $"Medição: {_drawStartMm.DistanceTo(_drawCurrentMm):F2} mm (ΔX={_drawCurrentMm.X - _drawStartMm.X:F1}, ΔY={_drawCurrentMm.Y - _drawStartMm.Y:F1})");
            Invalidate();
            return;
        }

        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_isPanning)
        {
            _isPanning = false;
            Cursor = Cursors.Cross;
            return;
        }

        if (_isResizingObject && _resizingObjectId.HasValue)
        {
            _isResizingObject = false;
            float origW = MathF.Max(1f, _resizeOrigBounds.Width);
            float origH = MathF.Max(1f, _resizeOrigBounds.Height);
            float newW = MathF.Abs(_resizeCurrentMm.X - _resizeAnchorMm.X);
            float newH = MathF.Abs(_resizeCurrentMm.Y - _resizeAnchorMm.Y);
            if (newW > 2f && newH > 2f)
            {
                float sx = Math.Clamp(newW / origW, 0.15f, 8f);
                float sy = Math.Clamp(newH / origH, 0.15f, 8f);
                ObjectScaled?.Invoke(this, (_resizingObjectId.Value, _resizeAnchorMm, sx, sy));
            }
            _resizingObjectId = null;
            Invalidate();
            return;
        }

        if (_isDraggingObject && _draggingObjectId.HasValue)
        {
            _isDraggingObject = false;
            if (MathF.Abs(_dragAccumMm.X) > 0.1f || MathF.Abs(_dragAccumMm.Y) > 0.1f)
            {
                var obj = _design.Objects.FirstOrDefault(o => o.Id == _draggingObjectId.Value);
                obj?.Translate(-_dragAccumMm.X, -_dragAccumMm.Y);
                ObjectMoved?.Invoke(this, (_draggingObjectId.Value, _dragAccumMm.X, _dragAccumMm.Y));
            }
            _draggingObjectId = null;
            return;
        }

        if (_isFreehandActive)
        {
            _isFreehandActive = false;
            if (_freehandDraft.Count >= 3 && _freehandDraft[0].DistanceTo(_freehandDraft[^1]) > 2.5f)
            {
                // User drew a freehand curve by dragging -> create immediately!
                var pts = new List<PointMm>(_freehandDraft);
                _freehandDraft.Clear();
                _polyDraft.Clear();
                FinishPathObject(pts);
            }
            else if (_freehandDraft.Count >= 1)
            {
                // User clicked a single vertex -> append to click-by-click polyline/polygon!
                _polyDraft.Add(_freehandDraft[0]);
                _freehandDraft.Clear();
            }
            Invalidate();
            return;
        }

        if (_isDrawingDrag)
        {
            _isDrawingDrag = false;
            if (_drawStartMm.DistanceTo(_drawCurrentMm) > 2f && ActiveTool is CanvasTool.Rectangle or CanvasTool.Ellipse)
            {
                var obj = new EmbroideryObject
                {
                    Name = ActiveTool == CanvasTool.Rectangle ? "Retângulo Tatami" : "Elipse Satin",
                    ShapeKind = ActiveTool == CanvasTool.Rectangle ? ShapeKind.Rectangle : ShapeKind.Ellipse,
                    FillType = ActiveTool == CanvasTool.Rectangle ? StitchFillType.Tatami : StitchFillType.Satin,
                    ControlPoints = new List<PointMm> { _drawStartMm, _drawCurrentMm },
                    Satin = new SatinSettings { SpacingMm = 0.38f, AutoSpacing = true, AutoSpacingPercent = 90f },
                    Tatami = new TatamiSettings { SpacingMm = 0.40f, StitchLengthMm = 4.0f, StitchAngleDeg = 45f },
                    Underlay = new UnderlaySettings { Type = UnderlayType.CenterRun }
                };
                ObjectDigitized?.Invoke(this, obj);
            }
            Invalidate();
        }
    }

    private bool TryBeginResizeHandle(Point mousePx, PointMm mouseMm)
    {
        if (!RenderOptions.SelectedObjectId.HasValue) return false;
        var sel = _design.Objects.FirstOrDefault(o => o.Id == RenderOptions.SelectedObjectId.Value);
        if (sel == null || sel.IsLocked) return false;

        var b = sel.GetBounds();
        if (b.IsEmpty) return false;

        var corners = new (PointMm Handle, PointMm Opposite)[]
        {
            (new(b.MinX, b.MaxY), new(b.MaxX, b.MinY)), // Top-Left -> anchor Bottom-Right
            (new(b.MaxX, b.MaxY), new(b.MinX, b.MinY)), // Top-Right -> anchor Bottom-Left
            (new(b.MaxX, b.MinY), new(b.MinX, b.MaxY)), // Bottom-Right -> anchor Top-Left
            (new(b.MinX, b.MinY), new(b.MaxX, b.MaxY))  // Bottom-Left -> anchor Top-Right
        };

        foreach (var (handle, opposite) in corners)
        {
            var hpx = MmToPx(handle);
            if (MathF.Abs(mousePx.X - hpx.X) <= 8f && MathF.Abs(mousePx.Y - hpx.Y) <= 8f)
            {
                _isResizingObject = true;
                _resizingObjectId = sel.Id;
                _resizeAnchorMm = opposite;
                _resizeOrigBounds = b;
                _resizeCurrentMm = mouseMm;
                return true;
            }
        }
        return false;
    }

    private void FinishPathObject(List<PointMm> pts)
    {
        if (pts.Count < 2) return;

        var obj = ActiveTool switch
        {
            CanvasTool.RunLine => new EmbroideryObject
            {
                Name = "Ponto Corrido",
                ShapeKind = ShapeKind.Polyline,
                FillType = StitchFillType.Run,
                ControlPoints = pts,
                Run = new RunSettings { StitchLengthMm = 2.5f }
            },
            CanvasTool.SatinColumn => new EmbroideryObject
            {
                Name = "Coluna Ponto Cheio (Satin)",
                ShapeKind = ShapeKind.Polyline,
                FillType = StitchFillType.Satin,
                ControlPoints = pts,
                Satin = new SatinSettings { SpacingMm = 0.38f, AutoSpacing = true, AutoSpacingPercent = 90f, ColumnWidthMm = 3.5f }
            },
            _ => new EmbroideryObject
            {
                Name = "Enchimento Tatami",
                ShapeKind = ShapeKind.Polygon,
                FillType = StitchFillType.Tatami,
                ControlPoints = pts,
                Tatami = new TatamiSettings { SpacingMm = 0.40f, StitchLengthMm = 4.0f, StitchAngleDeg = 45f },
                Underlay = new UnderlaySettings { Type = UnderlayType.EdgeRun }
            }
        };

        ObjectDigitized?.Invoke(this, obj);
        Invalidate();
    }

    private EmbroideryObject? HitTest(PointMm p)
    {
        foreach (var obj in _design.Objects.Where(o => o.IsVisible).OrderByDescending(o => o.SequenceOrder))
        {
            var b = obj.GetBounds();
            if (!b.IsEmpty && b.Contains(p, margin: 2.5f))
                return obj;
        }
        return null;
    }
}
