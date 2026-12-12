using RotinaBordados.Domain;

namespace RotinaBordados.Engine;

public static class DesignTemplates
{
    public static readonly Dictionary<string, float> CollarSizeScales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["12M"] = 0.88f,
        ["2A"] = 1.00f,
        ["4A"] = 1.08f,
        ["5A-6A"] = 1.15f,
        ["7A-8A"] = 1.22f,
        ["10A"] = 1.29f,
        ["12A"] = 1.36f
    };

    /// <summary>
    /// Creates a studio-ready Collar + Symmetric Floral Embroidery design ("2AFlores")
    /// inspired by traditional children's collar embroidery workflows.
    /// </summary>
    public static EmbroideryDesign CreateCollarFloralSample(string sizeLabel = "2A")
    {
        float scale = CollarSizeScales.TryGetValue(sizeLabel, out float s) ? s : 1.0f;
        var design = new EmbroideryDesign
        {
            Code = $"RB-{sizeLabel.Replace("-", "")}-FLORES",
            Name = $"{sizeLabel.Replace("-", "")}Flores",
            Category = "Golas e Flores",
            GarmentType = "Gola Redonda Infantil",
            SizeLabel = sizeLabel,
            CustomerName = "Coleção RotinaBordados",
            MachineFormat = MachineFormat.TajimaDst,
            HoopWidthMm = 300f,
            HoopHeightMm = 200f,
            Tags = $"gola,flores,{sizeLabel.ToLowerInvariant()},tajima",
            Notes = "Molde de gola com piques de centragem + 6 ramos florais simétricos em ponto cheio (Satin 90%)."
        };

        int seq = 0;

        // 1. Collar Outline (Object #1 - black run stitch with top/side center notches)
        var collar = CreateCollarOutlineObject(scale);
        collar.SequenceOrder = seq++;
        design.Objects.Add(collar);

        // 2. Six symmetric floral motifs (3 left, 3 right)
        var spots = new (float X, float Y, bool IsPurpleCluster, string Side)[]
        {
            (-92f * scale, -4f * scale, false, "Esq Sup"),
            (-96f * scale, -34f * scale, true, "Esq Meio"),
            (-85f * scale, -54f * scale, false, "Esq Inf"),
            (92f * scale, -4f * scale, false, "Dir Sup"),
            (96f * scale, -34f * scale, true, "Dir Meio"),
            (85f * scale, -54f * scale, false, "Dir Inf")
        };

        foreach (var spot in spots)
        {
            var objs = spot.IsPurpleCluster
                ? CreatePurpleMiniFlowerCluster(spot.X, spot.Y, spot.Side, scale)
                : CreatePinkFlowerCluster(spot.X, spot.Y, spot.Side, scale);

            foreach (var o in objs)
            {
                o.SequenceOrder = seq++;
                design.Objects.Add(o);
            }
        }

        StitchGenerator.OptimizeColorSequence(design);
        StitchGenerator.RegenerateAll(design);
        return design;
    }

    public static EmbroideryObject CreateCollarOutlineObject(float scale = 1.0f)
    {
        var pts = new List<PointMm>();
        float outerRx = 122f * scale;
        float outerRy = 76f * scale;
        float innerRx = 60f * scale;
        float innerRy = 42f * scale;
        float bottomY = -80f * scale;
        float innerCenterY = -28f * scale;

        // Left bottom corner to outer arch to right bottom corner
        pts.Add(new PointMm(-62f * scale, bottomY));
        for (int i = 0; i <= 48; i++)
        {
            float ang = MathF.PI * 1.12f - (i / 48f) * (MathF.PI * 1.24f);
            float x = outerRx * MathF.Cos(ang);
            float y = -2f * scale + outerRy * MathF.Sin(ang);
            if (y < bottomY) y = bottomY;
            pts.Add(new PointMm(x, y));
        }
        pts.Add(new PointMm(62f * scale, bottomY));

        // Inner neckline curve (right to left) with alignment notches
        for (int i = 0; i <= 36; i++)
        {
            float t = i / 36f;
            float ang = -0.18f + t * (MathF.PI + 0.36f);
            float x = innerRx * MathF.Cos(ang);
            float y = innerCenterY + innerRy * MathF.Sin(ang);
            if (y < bottomY) y = bottomY;
            pts.Add(new PointMm(x, y));

            // Add center & shoulder notches
            if (i == 10 || i == 18 || i == 26)
            {
                float nx = MathF.Cos(ang);
                float ny = MathF.Sin(ang);
                pts.Add(new PointMm(x + nx * 4.5f * scale, y + ny * 4.5f * scale));
                pts.Add(new PointMm(x, y));
            }
        }
        pts.Add(new PointMm(-62f * scale, bottomY));

        return new EmbroideryObject
        {
            Name = "Contorno Gola (Molde)",
            ShapeKind = ShapeKind.CollarArc,
            FillType = StitchFillType.Run,
            ColorIndex = 0, // Preto
            ControlPoints = pts,
            Run = new RunSettings { StitchLengthMm = 2.6f, RepeatCount = 1 }
        };
    }

    public static List<EmbroideryObject> CreatePinkFlowerCluster(float cx, float cy, string label = "Flor", float scale = 1.0f)
    {
        var list = new List<EmbroideryObject>();
        float r = 7.8f * scale;

        // 3 green leaves behind flower
        float[] leafAngles = { -35f, 155f, 265f };
        for (int l = 0; l < leafAngles.Length; l++)
        {
            list.Add(CreateLeafObject(cx, cy, leafAngles[l], 10.5f * scale, 3.6f * scale, $"Folha {label} {l + 1}", 5));
        }

        // 6 satin petals in Rose Petal (color 2)
        for (int p = 0; p < 6; p++)
        {
            float ang = p * 60f;
            list.Add(CreatePetalObject(cx, cy, ang, r, 4.1f * scale, $"Pétala {label} {p + 1}", 2));
        }

        // Golden center circle (color 7)
        list.Add(new EmbroideryObject
        {
            Name = $"Miolo {label}",
            ShapeKind = ShapeKind.Ellipse,
            FillType = StitchFillType.Satin,
            ColorIndex = 7,
            ControlPoints = new List<PointMm>
            {
                new(cx - 2.6f * scale, cy - 2.6f * scale),
                new(cx + 2.6f * scale, cy + 2.6f * scale)
            },
            Satin = new SatinSettings { SpacingMm = 0.38f, AutoSpacing = true, AutoSpacingPercent = 90f, StitchAngleDeg = 45f },
            Underlay = new UnderlaySettings { Type = UnderlayType.CenterRun }
        });

        return list;
    }

    public static List<EmbroideryObject> CreatePurpleMiniFlowerCluster(float cx, float cy, string label = "Ramo", float scale = 1.0f)
    {
        var list = new List<EmbroideryObject>();

        // 3 leaves
        list.Add(CreateLeafObject(cx - 4f * scale, cy + 4f * scale, 135f, 8f * scale, 2.8f * scale, $"Folha Ramo {label} 1", 6));
        list.Add(CreateLeafObject(cx + 5f * scale, cy + 3f * scale, 35f, 8f * scale, 2.8f * scale, $"Folha Ramo {label} 2", 5));
        list.Add(CreateLeafObject(cx, cy - 6f * scale, -90f, 7.5f * scale, 2.6f * scale, $"Folha Ramo {label} 3", 6));

        // 3 tiny purple flowers (color 4) with gold centers (color 7)
        var miniCenters = new (float dx, float dy)[] { (-4.5f, 1.5f), (4.5f, 1.0f), (0f, -3.5f) };
        int idx = 1;
        foreach (var (dx, dy) in miniCenters)
        {
            float fx = cx + dx * scale;
            float fy = cy + dy * scale;
            for (int p = 0; p < 5; p++)
                list.Add(CreatePetalObject(fx, fy, p * 72f, 4.4f * scale, 2.4f * scale, $"Flor Roxa {label} {idx}.{p + 1}", 4));

            list.Add(new EmbroideryObject
            {
                Name = $"Miolo Roxo {label} {idx}",
                ShapeKind = ShapeKind.Ellipse,
                FillType = StitchFillType.Satin,
                ColorIndex = 7,
                ControlPoints = new List<PointMm>
                {
                    new(fx - 1.5f * scale, fy - 1.5f * scale),
                    new(fx + 1.5f * scale, fy + 1.5f * scale)
                },
                Satin = new SatinSettings { SpacingMm = 0.38f, AutoSpacing = true, AutoSpacingPercent = 90f }
            });
            idx++;
        }

        return list;
    }

    private static EmbroideryObject CreatePetalObject(float cx, float cy, float angleDeg, float lengthMm, float widthMm, string name, int colorIdx)
    {
        float rad = angleDeg * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        var pts = new List<PointMm>();
        int segs = 14;
        for (int i = 0; i < segs; i++)
        {
            float t = i * 2f * MathF.PI / segs;
            float localX = (lengthMm * 0.55f) + (lengthMm * 0.48f) * MathF.Cos(t);
            float localY = (widthMm * 0.5f) * MathF.Sin(t);
            pts.Add(new PointMm(cx + localX * cos - localY * sin, cy + localX * sin + localY * cos));
        }

        return new EmbroideryObject
        {
            Name = name,
            ShapeKind = ShapeKind.Polygon,
            FillType = StitchFillType.Satin,
            ColorIndex = colorIdx,
            ControlPoints = pts,
            Satin = new SatinSettings
            {
                SpacingMm = 0.38f,
                AutoSpacing = true,
                AutoSpacingPercent = 90f,
                AutoSplit = true,
                AutoSplitLengthMm = 7.0f,
                AutoSplitMinMm = 0.4f,
                StitchAngleDeg = (angleDeg + 90f) % 180f
            },
            Underlay = new UnderlaySettings { Type = UnderlayType.CenterRun }
        };
    }

    private static EmbroideryObject CreateLeafObject(float cx, float cy, float angleDeg, float lengthMm, float widthMm, string name, int colorIdx)
    {
        float rad = angleDeg * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        var pts = new List<PointMm>();
        int segs = 14;
        for (int i = 0; i < segs; i++)
        {
            float t = i * 2f * MathF.PI / segs;
            float localX = (lengthMm * 0.72f) + (lengthMm * 0.52f) * MathF.Cos(t);
            float localY = (widthMm * 0.48f) * MathF.Sin(t) * (1f - 0.25f * MathF.Cos(t));
            pts.Add(new PointMm(cx + localX * cos - localY * sin, cy + localX * sin + localY * cos));
        }

        return new EmbroideryObject
        {
            Name = name,
            ShapeKind = ShapeKind.Polygon,
            FillType = StitchFillType.Satin,
            ColorIndex = colorIdx,
            ControlPoints = pts,
            Satin = new SatinSettings
            {
                SpacingMm = 0.38f,
                AutoSpacing = true,
                AutoSpacingPercent = 90f,
                StitchAngleDeg = (angleDeg + 90f) % 180f
            },
            Underlay = new UnderlaySettings { Type = UnderlayType.CenterRun }
        };
    }

    /// <summary>
    /// Auto-grades an existing design to another garment size while preserving stitch density!
    /// </summary>
    public static EmbroideryDesign GradeDesignToSize(EmbroideryDesign source, string targetSizeLabel, float scaleFactor)
    {
        var graded = source.DeepClone();
        graded.DatabaseId = 0;
        graded.SizeLabel = targetSizeLabel;
        graded.Name = $"{targetSizeLabel.Replace("-", "")}_{source.Name}";
        graded.Code = $"RB-{targetSizeLabel.Replace("-", "")}-{DateTime.Now:HHmmss}";
        graded.VersionNumber = 1;
        graded.CreatedAt = DateTime.UtcNow;
        graded.UpdatedAt = DateTime.UtcNow;

        var center = graded.GetBounds().Center;
        foreach (var obj in graded.Objects)
        {
            obj.ScaleAround(center, scaleFactor, scaleFactor);
        }

        // Regenerate stitches so density (0.38mm / 90%) stays optimal for the new garment size!
        StitchGenerator.RegenerateAll(graded);
        return graded;
    }
}
