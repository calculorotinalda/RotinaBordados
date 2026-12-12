namespace RotinaBordados.Domain;

public sealed class DesignRevision
{
    public long Id { get; set; }
    public long DesignId { get; set; }
    public int VersionNumber { get; set; }
    public string ChangeSummary { get; set; } = string.Empty;
    public int StitchCount { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class DesignSummaryDto
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string GarmentType { get; set; } = string.Empty;
    public string SizeLabel { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public MachineFormat MachineFormat { get; set; }
    public int StitchCount { get; set; }
    public int ColorCount { get; set; }
    public float WidthMm { get; set; }
    public float HeightMm { get; set; }
    public int VersionNumber { get; set; }
    public string Tags { get; set; } = string.Empty;
    public string? SourceFilePath { get; set; }
    public byte[]? ThumbnailPng { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class ProductionOrder
{
    public long Id { get; set; }
    public string OrderNumber { get; set; } = $"ORD-{DateTime.Now:yyyyMMdd-HHmm}";
    public long? DesignId { get; set; }
    public string DesignName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string GarmentDescription { get; set; } = string.Empty;
    public string SizeBreakdown { get; set; } = "2A, 4A, 6A";
    public int Quantity { get; set; } = 10;
    public int StitchesPerPiece { get; set; }
    public decimal PricePerThousandStitches { get; set; } = 0.45m;
    public decimal SetupFee { get; set; } = 5.00m;
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public double EstimatedMinutesTotal { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pendente;
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(5);
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class MachineProfile
{
    public long Id { get; set; }
    public string Name { get; set; } = "Tajima TFMX-II";
    public string Brand { get; set; } = "Tajima";
    public MachineFormat DefaultFormat { get; set; } = MachineFormat.TajimaDst;
    public int Needles { get; set; } = 15;
    public int SpeedSpm { get; set; } = 850;
    public float MaxHoopWidthMm { get; set; } = 360f;
    public float MaxHoopHeightMm { get; set; } = 240f;
    public double TrimTimeSeconds { get; set; } = 4.5;
    public double ColorChangeSeconds { get; set; } = 7.0;
    public string ExportFolderPath { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed class AuditLogEntry
{
    public long Id { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string Category { get; set; } = "System";
    public string Action { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

public sealed class CostEstimate
{
    public int TotalStitches { get; set; }
    public int TrimCount { get; set; }
    public int ColorChangeCount { get; set; }
    public double UpperThreadMeters { get; set; }
    public double BobbinThreadMeters { get; set; }
    public double MachineMinutesPerPiece { get; set; }
    public decimal ThreadCostPerPiece { get; set; }
    public decimal LaborAndMachineCostPerPiece { get; set; }
    public decimal SuggestedUnitPrice { get; set; }
    public List<ColorThreadUsage> PerColorUsage { get; set; } = new();
}

public sealed class ColorThreadUsage
{
    public int ColorIndex { get; set; }
    public string ColorCode { get; set; } = string.Empty;
    public string ColorName { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Hex { get; set; } = "#000000";
    public int Stitches { get; set; }
    public double ThreadMeters { get; set; }
}
