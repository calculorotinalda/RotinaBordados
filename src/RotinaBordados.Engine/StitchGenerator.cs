using System.Drawing;
using System.Drawing.Drawing2D;
using RotinaBordados.Domain;

namespace RotinaBordados.Engine;

public static class StitchGenerator
{
    public static void RegenerateAll(EmbroideryDesign design)
    {
        int seq = 0;
        foreach (var obj in design.Objects.OrderBy(o => o.SequenceOrder))
        {
            obj.SequenceOrder = seq++;
            RegenerateObject(obj);
        }
    }

    public static void RegenerateObject(EmbroideryObject obj)
    {
        if (obj.ShapeKind == ShapeKind.ImportedStitches && obj.ImportedStitches.Count > 0)
        {
            obj.GeneratedStitches = obj.ImportedStitches
                .Select(s => new StitchPoint(s.X, s.Y, s.Command, obj.ColorIndex, obj.Id))
                .ToList();
            return;
        }

        var stitches = new List<StitchPoint>();

        if (obj.ShapeKind == ShapeKind.Text)
        {
            GenerateTextStitches(obj, stitches);
            obj.GeneratedStitches = stitches;
            return;
        }

        var pts = BuildShapePolygonOrPath(obj);
        if (pts.Count < 2)
        {
            obj.GeneratedStitches = stitches;
            return;
        }

        bool isClosed = obj.ShapeKind is ShapeKind.Polygon or ShapeKind.Rectangle or ShapeKind.Ellipse
            or ShapeKind.FloralCluster or ShapeKind.Bow or ShapeKind.Star or ShapeKind.Heart;

        // 1. Underlay (for fills)
        if (obj.FillType is StitchFillType.Satin or StitchFillType.Tatami && obj.Underlay.Type != UnderlayType.None)
        {
            GenerateUnderlay(obj, pts, isClosed, stitches);
        }

        // 2. Main stitches
        switch (obj.FillType)
        {
            case StitchFillType.Run:
                GenerateRunStitches(pts, isClosed, obj.Run.StitchLengthMm, obj.Run.RepeatCount, obj.ColorIndex, obj.Id, stitches);
                break;

            case StitchFillType.TripleRun:
                GenerateTripleRunStitches(pts, isClosed, obj.Run.StitchLengthMm, obj.ColorIndex, obj.Id, stitches);
                break;

            case StitchFillType.Backstitch:
                GenerateBackstitch(pts, isClosed, obj.Run.StitchLengthMm, obj.ColorIndex, obj.Id, stitches);
                break;

            case StitchFillType.SatinBorder:
                GenerateRibbonSatin(pts, isClosed, obj.Satin, obj.ColorIndex, obj.Id, stitches);
                break;

            case StitchFillType.Satin:
                if (isClosed && pts.Count >= 3)
                    GenerateClosedSatin(pts, obj.Satin, obj.ColorIndex, obj.Id, stitches);
                else
                    GenerateRibbonSatin(pts, false, obj.Satin, obj.ColorIndex, obj.Id, stitches);
                break;

            case StitchFillType.Tatami:
                if (isClosed && pts.Count >= 3)
                    GenerateTatamiFill(pts, obj.Tatami, obj.ColorIndex, obj.Id, stitches);
                else
                    GenerateRibbonSatin(pts, false, obj.Satin, obj.ColorIndex, obj.Id, stitches);
                break;
        }

        // 3. Tie-in / Tie-off lock stitches
        if (stitches.Count >= 2)
        {
            if (obj.Connectors.TieIn)
            {
                var first = stitches[0];
                var second = stitches[1];
                float dx = second.X - first.X;
                float dy = second.Y - first.Y;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len > 0.01f)
                {
                    float ux = dx / len * 0.5f;
                    float uy = dy / len * 0.5f;
                    stitches.Insert(1, new StitchPoint(first.X + ux, first.Y + uy, StitchCommandType.Normal, obj.ColorIndex, obj.Id));
                    stitches.Insert(2, new StitchPoint(first.X, first.Y, StitchCommandType.Normal, obj.ColorIndex, obj.Id));
                }
            }
            if (obj.Connectors.TieOff)
            {
                var last = stitches[^1];
                var prev = stitches[^2];
                float dx = last.X - prev.X;
                float dy = last.Y - prev.Y;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len > 0.01f)
                {
                    float ux = dx / len * 0.5f;
                    float uy = dy / len * 0.5f;
                    stitches.Add(new StitchPoint(last.X - ux, last.Y - uy, StitchCommandType.Normal, obj.ColorIndex, obj.Id));
                    stitches.Add(new StitchPoint(last.X, last.Y, StitchCommandType.Normal, obj.ColorIndex, obj.Id));
                }
            }
        }

        obj.GeneratedStitches = stitches;
    }

    public static List<StitchPoint> CompileDesign(EmbroideryDesign design)
    {
        var result = new List<StitchPoint>();
        var ordered = design.Objects.Where(o => o.IsVisible).OrderBy(o => o.SequenceOrder).ToList();
        int? currentColor = null;
        StitchPoint? lastPoint = null;

        foreach (var obj in ordered)
        {
            if (obj.GeneratedStitches.Count == 0)
                RegenerateObject(obj);

            var objStitches = obj.GeneratedStitches;
            if (objStitches.Count == 0) continue;

            if (currentColor.HasValue && currentColor.Value != obj.ColorIndex)
            {
                var first = objStitches[0];
                result.Add(new StitchPoint(lastPoint?.X ?? first.X, lastPoint?.Y ?? first.Y, StitchCommandType.ColorChange, obj.ColorIndex, obj.Id));
                result.Add(new StitchPoint(first.X, first.Y, StitchCommandType.Jump, obj.ColorIndex, obj.Id));
            }
            else if (lastPoint != null)
            {
                var first = objStitches[0];
                float dx = first.X - lastPoint.X;
                float dy = first.Y - lastPoint.Y;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > obj.Connectors.TrimThresholdMm && obj.Connectors.AutoTrim)
                {
                    result.Add(new StitchPoint(lastPoint.X, lastPoint.Y, StitchCommandType.Trim, obj.ColorIndex, obj.Id));
                    result.Add(new StitchPoint(first.X, first.Y, StitchCommandType.Jump, obj.ColorIndex, obj.Id));
                }
                else if (dist > 1.5f)
                {
                    result.Add(new StitchPoint(first.X, first.Y, StitchCommandType.Jump, obj.ColorIndex, obj.Id));
                }
            }

            currentColor = obj.ColorIndex;
            foreach (var st in objStitches)
            {
                result.Add(new StitchPoint(st.X, st.Y, st.Command, obj.ColorIndex, obj.Id));
                lastPoint = st;
            }
        }

        if (lastPoint != null)
            result.Add(new StitchPoint(lastPoint.X, lastPoint.Y, StitchCommandType.End, currentColor ?? 0, Guid.Empty));

        return result;
    }

    public static void OptimizeColorSequence(EmbroideryDesign design)
    {
        // Groups consecutive or scattered objects of identical color while preserving collar outline first if present
        var ordered = design.Objects.OrderBy(o => o.SequenceOrder).ToList();
        var pinnedFirst = ordered.Where(o => o.ShapeKind == ShapeKind.CollarArc).ToList();
        var rest = ordered.Where(o => o.ShapeKind != ShapeKind.CollarArc).ToList();

        var grouped = new List<EmbroideryObject>(pinnedFirst);
        var colorOrder = rest.Select(o => o.ColorIndex).Distinct().ToList();
        foreach (int color in colorOrder)
        {
            var sameColor = rest.Where(o => o.ColorIndex == color).ToList();
            // Nearest-neighbor TSP heuristic to minimize jump distances within each color block
            var remaining = new List<EmbroideryObject>(sameColor);
            PointMm currentPos = grouped.Count > 0 ? grouped[^1].GetBounds().Center : new PointMm(0, 0);
            while (remaining.Count > 0)
            {
                var next = remaining.OrderBy(o => o.GetBounds().Center.DistanceTo(currentPos)).First();
                grouped.Add(next);
                remaining.Remove(next);
                currentPos = next.GetBounds().Center;
            }
        }

        for (int i = 0; i < grouped.Count; i++)
            grouped[i].SequenceOrder = i;

        design.Objects = grouped;
    }

    private static List<PointMm> BuildShapePolygonOrPath(EmbroideryObject obj)
    {
        var pts = obj.ControlPoints;
        if (pts.Count < 2) return pts;

        List<PointMm> shape = obj.ShapeKind switch
        {
            ShapeKind.Rectangle => BuildRect(pts[0], pts[^1]),
            ShapeKind.Ellipse => BuildEllipse(pts[0], pts[^1], 48),
            ShapeKind.Star => BuildStar(pts[0], pts[^1], 5),
            ShapeKind.Heart => BuildHeart(pts[0], pts[^1]),
            _ => new List<PointMm>(pts)
        };

        if (MathF.Abs(obj.RotationDeg) > 0.01f && shape.Count > 0)
        {
            var center = BoundsMm.FromPoints(shape).Center;
            for (int i = 0; i < shape.Count; i++)
                shape[i] = shape[i].RotateAround(center, obj.RotationDeg);
        }

        return shape;
    }

    private static List<PointMm> BuildRect(PointMm a, PointMm b) => new()
    {
        new(a.X, a.Y), new(b.X, a.Y), new(b.X, b.Y), new(a.X, b.Y)
    };

    private static List<PointMm> BuildEllipse(PointMm a, PointMm b, int segments)
    {
        float cx = (a.X + b.X) * 0.5f;
        float cy = (a.Y + b.Y) * 0.5f;
        float rx = MathF.Max(0.5f, MathF.Abs(b.X - a.X) * 0.5f);
        float ry = MathF.Max(0.5f, MathF.Abs(b.Y - a.Y) * 0.5f);
        var list = new List<PointMm>(segments);
        for (int i = 0; i < segments; i++)
        {
            float ang = i * 2f * MathF.PI / segments;
            list.Add(new PointMm(cx + rx * MathF.Cos(ang), cy + ry * MathF.Sin(ang)));
        }
        return list;
    }

    private static List<PointMm> BuildStar(PointMm a, PointMm b, int points)
    {
        float cx = (a.X + b.X) * 0.5f;
        float cy = (a.Y + b.Y) * 0.5f;
        float rx = MathF.Max(1f, MathF.Abs(b.X - a.X) * 0.5f);
        float ry = MathF.Max(1f, MathF.Abs(b.Y - a.Y) * 0.5f);
        var list = new List<PointMm>(points * 2);
        for (int i = 0; i < points * 2; i++)
        {
            float rScale = (i % 2 == 0) ? 1.0f : 0.42f;
            float ang = -MathF.PI / 2f + i * MathF.PI / points;
            list.Add(new PointMm(cx + rx * rScale * MathF.Cos(ang), cy + ry * rScale * MathF.Sin(ang)));
        }
        return list;
    }

    private static List<PointMm> BuildHeart(PointMm a, PointMm b)
    {
        float cx = (a.X + b.X) * 0.5f;
        float cy = (a.Y + b.Y) * 0.5f;
        float sx = MathF.Max(1f, MathF.Abs(b.X - a.X) / 34f);
        float sy = MathF.Max(1f, MathF.Abs(b.Y - a.Y) / 30f);
        var list = new List<PointMm>(48);
        for (int i = 0; i < 48; i++)
        {
            float t = i * 2f * MathF.PI / 48f;
            float x = 16f * MathF.Pow(MathF.Sin(t), 3);
            float y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2 * t) - 2f * MathF.Cos(3 * t) - MathF.Cos(4 * t);
            list.Add(new PointMm(cx + x * sx, cy + y * sy));
        }
        return list;
    }

    private static void GenerateRunStitches(List<PointMm> pts, bool closed, float stitchLenMm, int repeats, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float len = Math.Clamp(stitchLenMm, 0.5f, 12f);
        int passes = Math.Clamp(repeats, 1, 5);
        var path = new List<PointMm>(pts);
        if (closed && pts.Count > 2) path.Add(pts[0]);

        for (int p = 0; p < passes; p++)
        {
            var seq = (p % 2 == 0) ? path : path.AsEnumerable().Reverse().ToList();
            output.Add(new StitchPoint(seq[0].X, seq[0].Y, StitchCommandType.Normal, colorIdx, objId));
            for (int i = 1; i < seq.Count; i++)
            {
                AddSubdividedSegment(seq[i - 1], seq[i], len, colorIdx, objId, output);
            }
        }
    }

    private static void GenerateTripleRunStitches(List<PointMm> pts, bool closed, float stitchLenMm, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float len = Math.Clamp(stitchLenMm, 0.8f, 10f);
        var path = new List<PointMm>(pts);
        if (closed && pts.Count > 2) path.Add(pts[0]);

        var sampled = new List<PointMm> { path[0] };
        for (int i = 1; i < path.Count; i++)
        {
            float d = path[i - 1].DistanceTo(path[i]);
            int steps = Math.Max(1, (int)MathF.Ceiling(d / len));
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                sampled.Add(new PointMm(path[i - 1].X + (path[i].X - path[i - 1].X) * t,
                                        path[i - 1].Y + (path[i].Y - path[i - 1].Y) * t));
            }
        }

        output.Add(new StitchPoint(sampled[0].X, sampled[0].Y, StitchCommandType.Normal, colorIdx, objId));
        for (int i = 1; i < sampled.Count; i++)
        {
            var prev = sampled[i - 1];
            var cur = sampled[i];
            output.Add(new StitchPoint(cur.X, cur.Y, StitchCommandType.Normal, colorIdx, objId));
            output.Add(new StitchPoint(prev.X, prev.Y, StitchCommandType.Normal, colorIdx, objId));
            output.Add(new StitchPoint(cur.X, cur.Y, StitchCommandType.Normal, colorIdx, objId));
        }
    }

    private static void GenerateBackstitch(List<PointMm> pts, bool closed, float stitchLenMm, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        GenerateTripleRunStitches(pts, closed, Math.Clamp(stitchLenMm * 0.85f, 0.8f, 8f), colorIdx, objId, output);
    }

    private static void GenerateUnderlay(EmbroideryObject obj, List<PointMm> pts, bool isClosed, List<StitchPoint> output)
    {
        var bounds = BoundsMm.FromPoints(pts);
        var center = bounds.Center;

        switch (obj.Underlay.Type)
        {
            case UnderlayType.CenterRun:
                if (isClosed)
                {
                    var inset = InsetPolygon(pts, center, obj.Underlay.InsetMm * 2f);
                    if (inset.Count >= 2)
                    {
                        var b = BoundsMm.FromPoints(inset);
                        var p1 = new PointMm(b.MinX, b.Center.Y);
                        var p2 = new PointMm(b.MaxX, b.Center.Y);
                        output.Add(new StitchPoint(p1.X, p1.Y, StitchCommandType.Normal, obj.ColorIndex, obj.Id));
                        AddSubdividedSegment(p1, p2, obj.Underlay.StitchLengthMm, obj.ColorIndex, obj.Id, output);
                    }
                }
                else
                {
                    GenerateRunStitches(pts, false, obj.Underlay.StitchLengthMm, 1, obj.ColorIndex, obj.Id, output);
                }
                break;

            case UnderlayType.EdgeRun:
                var edgePts = isClosed ? InsetPolygon(pts, center, obj.Underlay.InsetMm) : pts;
                GenerateRunStitches(edgePts, isClosed, obj.Underlay.StitchLengthMm, 1, obj.ColorIndex, obj.Id, output);
                break;

            case UnderlayType.Zigzag:
                var zigSettings = obj.Satin.Clone();
                zigSettings.AutoSpacing = false;
                zigSettings.SpacingMm = Math.Clamp(obj.Underlay.SpacingMm, 1.2f, 4.0f);
                zigSettings.ColumnWidthMm = MathF.Max(0.8f, obj.Satin.ColumnWidthMm - obj.Underlay.InsetMm * 2f);
                zigSettings.AutoSplit = false;
                if (isClosed)
                    GenerateClosedSatin(InsetPolygon(pts, center, obj.Underlay.InsetMm), zigSettings, obj.ColorIndex, obj.Id, output);
                else
                    GenerateRibbonSatin(pts, false, zigSettings, obj.ColorIndex, obj.Id, output);
                break;

            case UnderlayType.Tatami:
                if (isClosed)
                {
                    var uTat = new TatamiSettings
                    {
                        SpacingMm = Math.Clamp(obj.Underlay.SpacingMm, 1.2f, 4.0f),
                        StitchLengthMm = Math.Clamp(obj.Underlay.StitchLengthMm, 2.5f, 6.0f),
                        StitchAngleDeg = (obj.Tatami.StitchAngleDeg + 90f) % 180f,
                        PullCompensationMm = 0f
                    };
                    GenerateTatamiFill(InsetPolygon(pts, center, obj.Underlay.InsetMm), uTat, obj.ColorIndex, obj.Id, output);
                }
                break;
        }
    }

    private static List<PointMm> InsetPolygon(List<PointMm> pts, PointMm center, float insetMm)
    {
        var result = new List<PointMm>(pts.Count);
        foreach (var p in pts)
        {
            float dx = p.X - center.X;
            float dy = p.Y - center.Y;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d <= insetMm + 0.2f)
                result.Add(center);
            else
            {
                float ratio = (d - insetMm) / d;
                result.Add(new PointMm(center.X + dx * ratio, center.Y + dy * ratio));
            }
        }
        return result;
    }

    private static void GenerateRibbonSatin(List<PointMm> pts, bool closed, SatinSettings satin, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        var path = new List<PointMm>(pts);
        if (closed && pts.Count > 2) path.Add(pts[0]);

        float spacing = satin.EffectiveSpacingMm;
        float halfWidth = Math.Clamp((satin.ColumnWidthMm * 0.5f) + satin.PullCompensationMm, 0.4f, 15f);
        int passes = Math.Clamp(satin.SatinCount, 1, 3);

        // Resample path evenly at spacing
        var samples = ResamplePolyline(path, spacing);
        if (samples.Count < 2) return;

        for (int pass = 0; pass < passes; pass++)
        {
            int rowIdx = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                PointMm prev = samples[Math.Max(0, i - 1)];
                PointMm next = samples[Math.Min(samples.Count - 1, i + 1)];
                float tx = next.X - prev.X;
                float ty = next.Y - prev.Y;
                float len = MathF.Sqrt(tx * tx + ty * ty);
                if (len < 0.0001f) continue;

                float nx = -ty / len;
                float ny = tx / len;

                var left = new PointMm(samples[i].X + nx * halfWidth, samples[i].Y + ny * halfWidth);
                var right = new PointMm(samples[i].X - nx * halfWidth, samples[i].Y - ny * halfWidth);

                AddSatinSpan(left, right, rowIdx++, satin, colorIdx, objId, output);
            }
        }
    }

    private static void GenerateClosedSatin(List<PointMm> poly, SatinSettings satin, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float spacing = satin.EffectiveSpacingMm;
        float angleRad = satin.StitchAngleDeg * MathF.PI / 180f;
        var center = BoundsMm.FromPoints(poly).Center;

        // Rotate polygon into scanline coordinate space (horizontal satin spans)
        var rotPoly = poly.Select(p => Rotate(p, center, -angleRad)).ToList();
        var bounds = BoundsMm.FromPoints(rotPoly);
        int passes = Math.Clamp(satin.SatinCount, 1, 3);

        for (int pass = 0; pass < passes; pass++)
        {
            int rowIdx = 0;
            for (float y = bounds.MinY + spacing * 0.5f; y <= bounds.MaxY - spacing * 0.25f; y += spacing)
            {
                var xs = IntersectScanline(rotPoly, y);
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    float x1 = xs[k] - satin.PullCompensationMm;
                    float x2 = xs[k + 1] + satin.PullCompensationMm;
                    if (x2 - x1 < satin.AutoSplitMinMm) continue;

                    var p1 = Rotate(new PointMm(x1, y), center, angleRad);
                    var p2 = Rotate(new PointMm(x2, y), center, angleRad);

                    if (rowIdx % 2 == 1) (p1, p2) = (p2, p1);
                    AddSatinSpan(p1, p2, rowIdx++, satin, colorIdx, objId, output);
                }
            }
        }
    }

    private static void AddSatinSpan(PointMm a, PointMm b, int rowIndex, SatinSettings satin, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float dist = a.DistanceTo(b);
        if (!satin.AutoSplit || dist <= satin.AutoSplitLengthMm)
        {
            output.Add(new StitchPoint(a.X, a.Y, StitchCommandType.Normal, colorIdx, objId));
            output.Add(new StitchPoint(b.X, b.Y, StitchCommandType.Normal, colorIdx, objId));
            return;
        }

        // Auto-split with staggered needle penetrations so long satin spans don't snag
        float maxLen = Math.Clamp(satin.AutoSplitLengthMm, 2.0f, 12.0f);
        float minLen = Math.Clamp(satin.AutoSplitMinMm, 0.3f, 2.0f);
        float stagger = ((rowIndex % 3) * 0.28f + 0.18f) * maxLen;

        output.Add(new StitchPoint(a.X, a.Y, StitchCommandType.Normal, colorIdx, objId));
        float cur = stagger;
        while (cur < dist - minLen)
        {
            float t = cur / dist;
            output.Add(new StitchPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, StitchCommandType.Normal, colorIdx, objId));
            cur += maxLen;
        }
        output.Add(new StitchPoint(b.X, b.Y, StitchCommandType.Normal, colorIdx, objId));
    }

    private static void GenerateTatamiFill(List<PointMm> poly, TatamiSettings tatami, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float spacing = Math.Clamp(tatami.SpacingMm, 0.22f, 3.0f);
        float stitchLen = Math.Clamp(tatami.StitchLengthMm, 1.2f, 10.0f);
        float angleRad = tatami.StitchAngleDeg * MathF.PI / 180f;
        var center = BoundsMm.FromPoints(poly).Center;

        var rotPoly = poly.Select(p => Rotate(p, center, -angleRad)).ToList();
        var bounds = BoundsMm.FromPoints(rotPoly);

        int rowIdx = 0;
        for (float y = bounds.MinY + spacing * 0.5f; y <= bounds.MaxY - spacing * 0.25f; y += spacing)
        {
            var xs = IntersectScanline(rotPoly, y);
            for (int k = 0; k + 1 < xs.Count; k += 2)
            {
                float xStart = xs[k] - tatami.PullCompensationMm;
                float xEnd = xs[k + 1] + tatami.PullCompensationMm;
                if (xEnd - xStart < 0.4f) continue;

                bool reverse = (rowIdx % 2 == 1);
                float offset = ((rowIdx * tatami.PartitionOffset) % 1.0f) * stitchLen;

                var rowPts = new List<float> { xStart };
                float x = xStart + offset;
                if (x <= xStart + 0.4f) x += stitchLen;
                while (x < xEnd - 0.4f)
                {
                    rowPts.Add(x);
                    x += stitchLen;
                }
                rowPts.Add(xEnd);

                if (reverse) rowPts.Reverse();

                foreach (float rx in rowPts)
                {
                    var world = Rotate(new PointMm(rx, y), center, angleRad);
                    output.Add(new StitchPoint(world.X, world.Y, StitchCommandType.Normal, colorIdx, objId));
                }
            }
            rowIdx++;
        }
    }

    private static void GenerateTextStitches(EmbroideryObject obj, List<StitchPoint> output)
    {
        string text = string.IsNullOrWhiteSpace(obj.TextContent) ? "RB" : obj.TextContent;
        PointMm origin = obj.ControlPoints.Count > 0 ? obj.ControlPoints[0] : new PointMm(0, 0);
        float heightMm = Math.Clamp(obj.LetterHeightMm, 4f, 80f);

        using var gp = new GraphicsPath();
        using var ff = TryGetFontFamily(obj.FontFamily);
        gp.AddString(text, ff, (int)FontStyle.Bold, heightMm * 1.25f, new PointF(0, 0), StringFormat.GenericTypographic);
        gp.Flatten(new Matrix(), 0.25f);

        var rect = gp.GetBounds();
        if (rect.Width < 0.1f || rect.Height < 0.1f) return;

        // Extract sub-paths and convert to mm polygons centered at origin
        var pts = gp.PathPoints;
        var types = gp.PathTypes;
        var currentLoop = new List<PointMm>();
        var loops = new List<List<PointMm>>();

        for (int i = 0; i < pts.Length; i++)
        {
            byte t = (byte)(types[i] & 0x07);
            bool closeFlag = (types[i] & 0x80) != 0;

            float mx = (pts[i].X - rect.X - rect.Width * 0.5f) * (1f + obj.LetterSpacingMm * 0.03f);
            float my = -(pts[i].Y - rect.Y - rect.Height * 0.5f); // Y-up in embroidery mm coordinates

            PointMm p = new(mx, my);
            if (MathF.Abs(obj.ArcRadiusMm) > 10f)
            {
                float r = obj.ArcRadiusMm;
                float theta = mx / r;
                p = new PointMm((r + my) * MathF.Sin(theta), (r + my) * MathF.Cos(theta) - r);
            }
            p = p.Offset(origin.X, origin.Y);
            if (MathF.Abs(obj.RotationDeg) > 0.01f)
                p = p.RotateAround(origin, obj.RotationDeg);

            if (t == 0 && currentLoop.Count > 0)
            {
                loops.Add(currentLoop);
                currentLoop = new List<PointMm>();
            }
            currentLoop.Add(p);
            if (closeFlag && currentLoop.Count > 2)
            {
                loops.Add(currentLoop);
                currentLoop = new List<PointMm>();
            }
        }
        if (currentLoop.Count > 2) loops.Add(currentLoop);

        foreach (var loop in loops)
        {
            if (loop.Count < 3) continue;
            if (output.Count > 0)
                output.Add(new StitchPoint(loop[0].X, loop[0].Y, StitchCommandType.Jump, obj.ColorIndex, obj.Id));

            if (obj.FillType == StitchFillType.Tatami)
                GenerateTatamiFill(loop, obj.Tatami, obj.ColorIndex, obj.Id, output);
            else if (obj.FillType == StitchFillType.Run)
                GenerateRunStitches(loop, true, obj.Run.StitchLengthMm, 1, obj.ColorIndex, obj.Id, output);
            else
                GenerateClosedSatin(loop, obj.Satin, obj.ColorIndex, obj.Id, output);
        }
    }

    private static FontFamily TryGetFontFamily(string name)
    {
        try { return new FontFamily(name); }
        catch { return FontFamily.GenericSansSerif; }
    }

    private static List<float> IntersectScanline(List<PointMm> poly, float y)
    {
        var xs = new List<float>();
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var pi = poly[i];
            var pj = poly[j];
            if ((pi.Y > y) != (pj.Y > y))
            {
                float x = pi.X + (y - pi.Y) * (pj.X - pi.X) / (pj.Y - pi.Y);
                xs.Add(x);
            }
        }
        xs.Sort();
        return xs;
    }

    private static List<PointMm> ResamplePolyline(List<PointMm> pts, float spacing)
    {
        var result = new List<PointMm> { pts[0] };
        float carry = 0f;
        for (int i = 1; i < pts.Count; i++)
        {
            var a = pts[i - 1];
            var b = pts[i];
            float segLen = a.DistanceTo(b);
            if (segLen < 0.0001f) continue;

            float d = spacing - carry;
            while (d <= segLen)
            {
                float t = d / segLen;
                result.Add(new PointMm(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                d += spacing;
            }
            carry = segLen - (d - spacing);
        }
        return result;
    }

    private static void AddSubdividedSegment(PointMm a, PointMm b, float maxLen, int colorIdx, Guid objId, List<StitchPoint> output)
    {
        float d = a.DistanceTo(b);
        int steps = Math.Max(1, (int)MathF.Ceiling(d / maxLen));
        for (int s = 1; s <= steps; s++)
        {
            float t = (float)s / steps;
            output.Add(new StitchPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, StitchCommandType.Normal, colorIdx, objId));
        }
    }

    private static PointMm Rotate(PointMm p, PointMm c, float rad)
    {
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        float dx = p.X - c.X;
        float dy = p.Y - c.Y;
        return new PointMm(c.X + dx * cos - dy * sin, c.Y + dx * sin + dy * cos);
    }
}
