namespace RotinaBordados.Domain;

public record struct PointMm(float X, float Y)
{
    public float DistanceTo(PointMm other)
    {
        float dx = X - other.X;
        float dy = Y - other.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public PointMm Offset(float dx, float dy) => new(X + dx, Y + dy);

    public PointMm RotateAround(PointMm center, float angleDegrees)
    {
        float rad = angleDegrees * MathF.PI / 180f;
        float cos = MathF.Cos(rad);
        float sin = MathF.Sin(rad);
        float dx = X - center.X;
        float dy = Y - center.Y;
        return new PointMm(center.X + dx * cos - dy * sin, center.Y + dx * sin + dy * cos);
    }
}

public record struct BoundsMm(float MinX, float MinY, float MaxX, float MaxY)
{
    public float Width => MathF.Max(0f, MaxX - MinX);
    public float Height => MathF.Max(0f, MaxY - MinY);
    public PointMm Center => new((MinX + MaxX) * 0.5f, (MinY + MaxY) * 0.5f);
    public bool IsEmpty => MaxX <= MinX && MaxY <= MinY;

    public static BoundsMm Empty => new(0, 0, 0, 0);

    public static BoundsMm FromPoints(IEnumerable<PointMm> pts)
    {
        bool any = false;
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (var p in pts)
        {
            any = true;
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        return any ? new BoundsMm(minX, minY, maxX, maxY) : Empty;
    }

    public bool Contains(PointMm p, float margin = 0f)
        => p.X >= MinX - margin && p.X <= MaxX + margin && p.Y >= MinY - margin && p.Y <= MaxY + margin;
}

public sealed class StitchPoint
{
    public float X { get; set; }
    public float Y { get; set; }
    public StitchCommandType Command { get; set; } = StitchCommandType.Normal;
    public int ColorIndex { get; set; }
    public Guid ObjectId { get; set; }

    public StitchPoint() { }

    public StitchPoint(float x, float y, StitchCommandType command = StitchCommandType.Normal, int colorIndex = 0, Guid objectId = default)
    {
        X = x;
        Y = y;
        Command = command;
        ColorIndex = colorIndex;
        ObjectId = objectId;
    }
}

public sealed class SatinSettings
{
    public float SpacingMm { get; set; } = 0.38f;
    public bool AutoSpacing { get; set; } = true;
    public float AutoSpacingPercent { get; set; } = 90f;
    public int SatinCount { get; set; } = 1;
    public bool AutoSplit { get; set; } = true;
    public float AutoSplitLengthMm { get; set; } = 7.00f;
    public float AutoSplitMinMm { get; set; } = 0.40f;
    public float PullCompensationMm { get; set; } = 0.20f;
    public float ColumnWidthMm { get; set; } = 3.20f;
    public float StitchAngleDeg { get; set; } = 0f;

    public float EffectiveSpacingMm
    {
        get
        {
            float baseSpacing = Math.Clamp(SpacingMm, 0.18f, 2.0f);
            if (!AutoSpacing) return baseSpacing;
            float factor = Math.Clamp(AutoSpacingPercent, 40f, 200f) / 100f;
            return Math.Clamp(baseSpacing * factor, 0.18f, 2.5f);
        }
    }

    public SatinSettings Clone() => (SatinSettings)MemberwiseClone();
}

public sealed class TatamiSettings
{
    public float SpacingMm { get; set; } = 0.40f;
    public float StitchLengthMm { get; set; } = 4.00f;
    public float StitchAngleDeg { get; set; } = 45f;
    public float PartitionOffset { get; set; } = 0.25f;
    public float PullCompensationMm { get; set; } = 0.20f;

    public TatamiSettings Clone() => (TatamiSettings)MemberwiseClone();
}

public sealed class RunSettings
{
    public float StitchLengthMm { get; set; } = 2.50f;
    public float MinStitchLengthMm { get; set; } = 0.60f;
    public int RepeatCount { get; set; } = 1;
    public bool VariableRunLength { get; set; } = true;

    public RunSettings Clone() => (RunSettings)MemberwiseClone();
}

public sealed class UnderlaySettings
{
    public UnderlayType Type { get; set; } = UnderlayType.CenterRun;
    public float InsetMm { get; set; } = 0.60f;
    public float StitchLengthMm { get; set; } = 3.00f;
    public float SpacingMm { get; set; } = 2.00f;

    public UnderlaySettings Clone() => (UnderlaySettings)MemberwiseClone();
}

public sealed class ConnectorSettings
{
    public bool AutoTrim { get; set; } = true;
    public float TrimThresholdMm { get; set; } = 3.00f;
    public bool TieIn { get; set; } = true;
    public bool TieOff { get; set; } = true;

    public ConnectorSettings Clone() => (ConnectorSettings)MemberwiseClone();
}
