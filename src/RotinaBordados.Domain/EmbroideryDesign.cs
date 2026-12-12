using System.Text.Json.Serialization;

namespace RotinaBordados.Domain;

public sealed class ThreadColor
{
    public int Id { get; set; }
    public string Code { get; set; } = "1001";
    public string Name { get; set; } = "Preto";
    public string Brand { get; set; } = "Madeira Classic 40";
    public byte R { get; set; }
    public byte G { get; set; }
    public byte B { get; set; }
    public int StockSpools { get; set; } = 5;

    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public ThreadColor() { }

    public ThreadColor(string code, string name, string brand, byte r, byte g, byte b, int stock = 5)
    {
        Code = code;
        Name = name;
        Brand = brand;
        R = r;
        G = g;
        B = b;
        StockSpools = stock;
    }

    public ThreadColor Clone() => new(Code, Name, Brand, R, G, B, StockSpools) { Id = Id };
}

public sealed class EmbroideryObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Objeto";
    public ShapeKind ShapeKind { get; set; } = ShapeKind.Polyline;
    public StitchFillType FillType { get; set; } = StitchFillType.Satin;
    public int ColorIndex { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }
    public int SequenceOrder { get; set; }
    public float RotationDeg { get; set; }

    public List<PointMm> ControlPoints { get; set; } = new();

    // Lettering properties
    public string TextContent { get; set; } = "RotinaBordados";
    public string FontFamily { get; set; } = "Segoe UI";
    public float LetterHeightMm { get; set; } = 12f;
    public float LetterSpacingMm { get; set; } = 1.2f;
    public float ArcRadiusMm { get; set; } // 0 = straight baseline

    // Stitch generation settings
    public SatinSettings Satin { get; set; } = new();
    public TatamiSettings Tatami { get; set; } = new();
    public RunSettings Run { get; set; } = new();
    public UnderlaySettings Underlay { get; set; } = new();
    public ConnectorSettings Connectors { get; set; } = new();

    // For imported machine stitch blocks (DST/PES/EXP/U01/U03)
    public List<StitchPoint> ImportedStitches { get; set; } = new();

    [JsonIgnore]
    public List<StitchPoint> GeneratedStitches { get; set; } = new();

    [JsonIgnore]
    public int StitchCount => GeneratedStitches.Count > 0
        ? GeneratedStitches.Count(s => s.Command == StitchCommandType.Normal)
        : ImportedStitches.Count(s => s.Command == StitchCommandType.Normal);

    public BoundsMm GetBounds()
    {
        if (GeneratedStitches.Count > 0)
            return BoundsMm.FromPoints(GeneratedStitches.Select(s => new PointMm(s.X, s.Y)));
        if (ImportedStitches.Count > 0)
            return BoundsMm.FromPoints(ImportedStitches.Select(s => new PointMm(s.X, s.Y)));
        return BoundsMm.FromPoints(ControlPoints);
    }

    public void Translate(float dx, float dy)
    {
        for (int i = 0; i < ControlPoints.Count; i++)
            ControlPoints[i] = ControlPoints[i].Offset(dx, dy);
        foreach (var s in ImportedStitches)
        {
            s.X += dx;
            s.Y += dy;
        }
        foreach (var s in GeneratedStitches)
        {
            s.X += dx;
            s.Y += dy;
        }
    }

    public void ScaleAround(PointMm anchor, float scaleX, float scaleY)
    {
        for (int i = 0; i < ControlPoints.Count; i++)
        {
            var p = ControlPoints[i];
            ControlPoints[i] = new PointMm(anchor.X + (p.X - anchor.X) * scaleX, anchor.Y + (p.Y - anchor.Y) * scaleY);
        }
        foreach (var s in ImportedStitches)
        {
            s.X = anchor.X + (s.X - anchor.X) * scaleX;
            s.Y = anchor.Y + (s.Y - anchor.Y) * scaleY;
        }
        if (ShapeKind == ShapeKind.Text)
        {
            LetterHeightMm = Math.Clamp(LetterHeightMm * MathF.Abs(scaleY), 3f, 120f);
        }
    }

    public void MirrorHorizontal(float axisX)
    {
        for (int i = 0; i < ControlPoints.Count; i++)
            ControlPoints[i] = new PointMm(2f * axisX - ControlPoints[i].X, ControlPoints[i].Y);
        foreach (var s in ImportedStitches)
            s.X = 2f * axisX - s.X;
        foreach (var s in GeneratedStitches)
            s.X = 2f * axisX - s.X;
    }

    public void MirrorVertical(float axisY)
    {
        for (int i = 0; i < ControlPoints.Count; i++)
            ControlPoints[i] = new PointMm(ControlPoints[i].X, 2f * axisY - ControlPoints[i].Y);
        foreach (var s in ImportedStitches)
            s.Y = 2f * axisY - s.Y;
        foreach (var s in GeneratedStitches)
            s.Y = 2f * axisY - s.Y;
    }

    public EmbroideryObject DeepClone(bool newId = false)
    {
        return new EmbroideryObject
        {
            Id = newId ? Guid.NewGuid() : Id,
            Name = Name,
            ShapeKind = ShapeKind,
            FillType = FillType,
            ColorIndex = ColorIndex,
            IsVisible = IsVisible,
            IsLocked = IsLocked,
            SequenceOrder = SequenceOrder,
            RotationDeg = RotationDeg,
            ControlPoints = new List<PointMm>(ControlPoints),
            TextContent = TextContent,
            FontFamily = FontFamily,
            LetterHeightMm = LetterHeightMm,
            LetterSpacingMm = LetterSpacingMm,
            ArcRadiusMm = ArcRadiusMm,
            Satin = Satin.Clone(),
            Tatami = Tatami.Clone(),
            Run = Run.Clone(),
            Underlay = Underlay.Clone(),
            Connectors = Connectors.Clone(),
            ImportedStitches = ImportedStitches.Select(s => new StitchPoint(s.X, s.Y, s.Command, s.ColorIndex, s.ObjectId)).ToList(),
            GeneratedStitches = GeneratedStitches.Select(s => new StitchPoint(s.X, s.Y, s.Command, s.ColorIndex, s.ObjectId)).ToList()
        };
    }
}

public sealed class EmbroideryDesign
{
    public long DatabaseId { get; set; }
    public string Code { get; set; } = $"RB-{DateTime.Now:yyyyMMdd-HHmm}";
    public string Name { get; set; } = "NovoDesenho";
    public string Category { get; set; } = "Golas e Flores";
    public string GarmentType { get; set; } = "Gola Infantil";
    public string SizeLabel { get; set; } = "2A";
    public string CustomerName { get; set; } = "Cliente Padrão";
    public MachineFormat MachineFormat { get; set; } = MachineFormat.TajimaDst;
    public float HoopWidthMm { get; set; } = 300f;
    public float HoopHeightMm { get; set; } = 200f;
    public string Notes { get; set; } = string.Empty;
    public string Tags { get; set; } = "gola,flores,tajima";
    public int VersionNumber { get; set; } = 1;
    public string? SourceFilePath { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<ThreadColor> Palette { get; set; } = CreateDefaultPalette();
    public List<EmbroideryObject> Objects { get; set; } = new();

    [JsonIgnore]
    public int TotalStitches => Objects.Where(o => o.IsVisible).Sum(o => o.StitchCount);

    [JsonIgnore]
    public int ColorChanges
    {
        get
        {
            int changes = 0;
            int? lastColor = null;
            foreach (var obj in Objects.Where(o => o.IsVisible && o.StitchCount > 0).OrderBy(o => o.SequenceOrder))
            {
                if (lastColor.HasValue && lastColor.Value != obj.ColorIndex)
                    changes++;
                lastColor = obj.ColorIndex;
            }
            return changes;
        }
    }

    [JsonIgnore]
    public int ActiveColorCount => Objects.Where(o => o.IsVisible).Select(o => o.ColorIndex).Distinct().Count();

    public BoundsMm GetBounds()
    {
        var allPts = Objects
            .Where(o => o.IsVisible)
            .SelectMany(o => o.GeneratedStitches.Count > 0
                ? o.GeneratedStitches.Select(s => new PointMm(s.X, s.Y))
                : o.ImportedStitches.Count > 0
                    ? o.ImportedStitches.Select(s => new PointMm(s.X, s.Y))
                    : o.ControlPoints);
        return BoundsMm.FromPoints(allPts);
    }

    public ThreadColor GetThreadColor(int index)
    {
        if (Palette.Count == 0) Palette = CreateDefaultPalette();
        return Palette[Math.Abs(index) % Palette.Count];
    }

    public EmbroideryDesign DeepClone()
    {
        return new EmbroideryDesign
        {
            DatabaseId = DatabaseId,
            Code = Code,
            Name = Name,
            Category = Category,
            GarmentType = GarmentType,
            SizeLabel = SizeLabel,
            CustomerName = CustomerName,
            MachineFormat = MachineFormat,
            HoopWidthMm = HoopWidthMm,
            HoopHeightMm = HoopHeightMm,
            Notes = Notes,
            Tags = Tags,
            VersionNumber = VersionNumber,
            SourceFilePath = SourceFilePath,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
            Palette = Palette.Select(c => c.Clone()).ToList(),
            Objects = Objects.Select(o => o.DeepClone()).ToList()
        };
    }

    public static List<ThreadColor> CreateDefaultPalette() => new()
    {
        new("1000", "Preto", "Madeira Classic 40", 20, 20, 24),          // 0
        new("1001", "Branco Neve", "Madeira Classic 40", 248, 248, 252), // 1
        new("1108", "Rosa Pétala", "Madeira Classic 40", 236, 112, 168), // 2
        new("1110", "Rosa Vivo", "Madeira Classic 40", 214, 58, 128),    // 3
        new("1033", "Roxo Orquídea", "Madeira Classic 40", 164, 34, 152),// 4
        new("1051", "Verde Folha", "Madeira Classic 40", 46, 148, 64),   // 5
        new("1050", "Verde Musgo", "Madeira Classic 40", 28, 102, 46),   // 6
        new("1069", "Amarelo Ouro", "Madeira Classic 40", 245, 192, 42), // 7
        new("1147", "Vermelho Carmim", "Madeira Classic 40", 215, 38, 56),// 8
        new("1076", "Azul Royal", "Madeira Classic 40", 36, 98, 212),    // 9
        new("1042", "Azul Marinho", "Madeira Classic 40", 24, 48, 106),  // 10
        new("1025", "Laranja Coral", "Madeira Classic 40", 242, 118, 48),// 11
        new("1057", "Castanho Nogueira", "Madeira Classic 40", 122, 74, 44),// 12
        new("1011", "Prata Metálico", "Madeira Classic 40", 176, 184, 198),// 13
        new("1095", "Turquesa", "Madeira Classic 40", 20, 178, 166),     // 14
        new("1120", "Lilás Suave", "Madeira Classic 40", 188, 134, 224)  // 15
    };
}
