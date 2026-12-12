using System.Globalization;
using Microsoft.Data.Sqlite;
using RotinaBordados.Domain;

namespace RotinaBordados.Data;

public interface IRotinaRepository
{
    long SaveDesign(EmbroideryDesign design, string payloadJson, byte[]? thumbnailPng, string changeSummary = "Guardado no Estúdio");
    (EmbroideryDesign? Meta, string? PayloadJson) GetDesignPayload(long designId);
    List<DesignSummaryDto> SearchDesigns(string? query = null, string? category = null, string? sizeLabel = null);
    void DeleteDesign(long designId);
    List<DesignRevision> GetDesignRevisions(long designId);

    List<ThreadColor> GetThreads(string? brand = null);
    void UpsertThreads(IEnumerable<ThreadColor> threads);
    void UpdateThreadStock(int threadId, int stockSpools);

    List<MachineProfile> GetMachineProfiles();
    MachineProfile GetDefaultMachineProfile();
    void SaveMachineProfile(MachineProfile profile);

    List<ProductionOrder> GetProductionOrders(OrderStatus? statusFilter = null);
    long SaveProductionOrder(ProductionOrder order);
    void UpdateOrderStatus(long orderId, OrderStatus status);
    void DeleteProductionOrder(long orderId);

    void AddAuditLog(string category, string action, string details);
    List<AuditLogEntry> GetRecentAuditLogs(int limit = 100);

    string? GetSetting(string key);
    void SetSetting(string key, string value);
    void BackupDatabase(string destinationPath);
}

public sealed class SqliteRotinaRepository : IRotinaRepository
{
    private readonly SqliteDatabaseContext _db;

    public SqliteRotinaRepository(SqliteDatabaseContext db)
    {
        _db = db;
    }

    public long SaveDesign(EmbroideryDesign design, string payloadJson, byte[]? thumbnailPng, string changeSummary = "Guardado no Estúdio")
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        var bounds = design.GetBounds();
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        if (design.DatabaseId <= 0)
        {
            design.VersionNumber = Math.Max(1, design.VersionNumber);
            design.CreatedAt = DateTime.UtcNow;
            design.UpdatedAt = DateTime.UtcNow;

            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT INTO Designs
(Code, Name, Category, GarmentType, SizeLabel, CustomerName, MachineFormat, StitchCount, ColorCount, WidthMm, HeightMm, VersionNumber, Tags, Notes, SourceFilePath, ThumbnailPng, PayloadJson, CreatedAt, UpdatedAt)
VALUES
($code, $name, $cat, $garment, $size, $cust, $fmt, $st, $col, $w, $h, $ver, $tags, $notes, $src, $thumb, $json, $now, $now);
SELECT last_insert_rowid();";
            BindDesignParams(cmd, design, bounds, payloadJson, thumbnailPng, now);
            design.DatabaseId = Convert.ToInt64(cmd.ExecuteScalar());
        }
        else
        {
            design.VersionNumber++;
            design.UpdatedAt = DateTime.UtcNow;

            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
UPDATE Designs SET
    Code=$code, Name=$name, Category=$cat, GarmentType=$garment, SizeLabel=$size, CustomerName=$cust,
    MachineFormat=$fmt, StitchCount=$st, ColorCount=$col, WidthMm=$w, HeightMm=$h, VersionNumber=$ver,
    Tags=$tags, Notes=$notes, SourceFilePath=$src, ThumbnailPng=$thumb, PayloadJson=$json, UpdatedAt=$now
WHERE Id=$id;";
            cmd.Parameters.AddWithValue("$id", design.DatabaseId);
            BindDesignParams(cmd, design, bounds, payloadJson, thumbnailPng, now);
            cmd.ExecuteNonQuery();
        }

        // Save automatic revision snapshot
        using (var revCmd = conn.CreateCommand())
        {
            revCmd.Transaction = tx;
            revCmd.CommandText = @"
INSERT INTO DesignRevisions (DesignId, VersionNumber, ChangeSummary, StitchCount, PayloadJson, CreatedAt)
VALUES ($did, $ver, $sum, $st, $json, $now);";
            revCmd.Parameters.AddWithValue("$did", design.DatabaseId);
            revCmd.Parameters.AddWithValue("$ver", design.VersionNumber);
            revCmd.Parameters.AddWithValue("$sum", changeSummary);
            revCmd.Parameters.AddWithValue("$st", design.TotalStitches);
            revCmd.Parameters.AddWithValue("$json", payloadJson);
            revCmd.Parameters.AddWithValue("$now", now);
            revCmd.ExecuteNonQuery();
        }

        tx.Commit();
        AddAuditLog("Design", "Guardar", $"{design.Name} ({design.Code}) v{design.VersionNumber} - {design.TotalStitches} pontos");
        return design.DatabaseId;
    }

    private static void BindDesignParams(SqliteCommand cmd, EmbroideryDesign d, BoundsMm bounds, string json, byte[]? thumb, string now)
    {
        cmd.Parameters.AddWithValue("$code", d.Code);
        cmd.Parameters.AddWithValue("$name", d.Name);
        cmd.Parameters.AddWithValue("$cat", d.Category);
        cmd.Parameters.AddWithValue("$garment", d.GarmentType);
        cmd.Parameters.AddWithValue("$size", d.SizeLabel);
        cmd.Parameters.AddWithValue("$cust", d.CustomerName);
        cmd.Parameters.AddWithValue("$fmt", (int)d.MachineFormat);
        cmd.Parameters.AddWithValue("$st", d.TotalStitches);
        cmd.Parameters.AddWithValue("$col", d.ActiveColorCount);
        cmd.Parameters.AddWithValue("$w", Math.Round(bounds.Width, 2));
        cmd.Parameters.AddWithValue("$h", Math.Round(bounds.Height, 2));
        cmd.Parameters.AddWithValue("$ver", d.VersionNumber);
        cmd.Parameters.AddWithValue("$tags", d.Tags);
        cmd.Parameters.AddWithValue("$notes", d.Notes);
        cmd.Parameters.AddWithValue("$src", (object?)d.SourceFilePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$thumb", (object?)thumb ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$json", json);
        cmd.Parameters.AddWithValue("$now", now);
    }

    public (EmbroideryDesign? Meta, string? PayloadJson) GetDesignPayload(long designId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Code, Name, VersionNumber, PayloadJson FROM Designs WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", designId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return (null, null);

        var meta = new EmbroideryDesign
        {
            DatabaseId = r.GetInt64(0),
            Code = r.GetString(1),
            Name = r.GetString(2),
            VersionNumber = r.GetInt32(3)
        };
        return (meta, r.GetString(4));
    }

    public List<DesignSummaryDto> SearchDesigns(string? query = null, string? category = null, string? sizeLabel = null)
    {
        var list = new List<DesignSummaryDto>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();

        var clauses = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(query))
        {
            clauses.Add("(Name LIKE $q OR Code LIKE $q OR Tags LIKE $q OR CustomerName LIKE $q OR GarmentType LIKE $q)");
            cmd.Parameters.AddWithValue("$q", $"%{query.Trim()}%");
        }
        if (!string.IsNullOrWhiteSpace(category) && category != "Todas")
        {
            clauses.Add("Category = $cat");
            cmd.Parameters.AddWithValue("$cat", category);
        }
        if (!string.IsNullOrWhiteSpace(sizeLabel) && sizeLabel != "Todos")
        {
            clauses.Add("SizeLabel = $sz");
            cmd.Parameters.AddWithValue("$sz", sizeLabel);
        }

        cmd.CommandText = $@"
SELECT Id, Code, Name, Category, GarmentType, SizeLabel, CustomerName, MachineFormat, StitchCount, ColorCount, WidthMm, HeightMm, VersionNumber, Tags, SourceFilePath, ThumbnailPng, UpdatedAt
FROM Designs
WHERE {string.Join(" AND ", clauses)}
ORDER BY UpdatedAt DESC;";

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new DesignSummaryDto
            {
                Id = r.GetInt64(0),
                Code = r.GetString(1),
                Name = r.GetString(2),
                Category = r.GetString(3),
                GarmentType = r.GetString(4),
                SizeLabel = r.GetString(5),
                CustomerName = r.GetString(6),
                MachineFormat = (MachineFormat)r.GetInt32(7),
                StitchCount = r.GetInt32(8),
                ColorCount = r.GetInt32(9),
                WidthMm = (float)r.GetDouble(10),
                HeightMm = (float)r.GetDouble(11),
                VersionNumber = r.GetInt32(12),
                Tags = r.GetString(13),
                SourceFilePath = r.IsDBNull(14) ? null : r.GetString(14),
                ThumbnailPng = r.IsDBNull(15) ? null : (byte[])r.GetValue(15),
                UpdatedAt = DateTime.Parse(r.GetString(16), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public void DeleteDesign(long designId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Designs WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", designId);
        cmd.ExecuteNonQuery();
        AddAuditLog("Design", "Eliminar", $"Design ID={designId} removido da base de dados.");
    }

    public List<DesignRevision> GetDesignRevisions(long designId)
    {
        var list = new List<DesignRevision>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, DesignId, VersionNumber, ChangeSummary, StitchCount, PayloadJson, CreatedAt FROM DesignRevisions WHERE DesignId=$id ORDER BY VersionNumber DESC;";
        cmd.Parameters.AddWithValue("$id", designId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new DesignRevision
            {
                Id = r.GetInt64(0),
                DesignId = r.GetInt64(1),
                VersionNumber = r.GetInt32(2),
                ChangeSummary = r.GetString(3),
                StitchCount = r.GetInt32(4),
                PayloadJson = r.GetString(5),
                CreatedAt = DateTime.Parse(r.GetString(6), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public List<ThreadColor> GetThreads(string? brand = null)
    {
        var list = new List<ThreadColor>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        if (string.IsNullOrWhiteSpace(brand) || brand == "Todas")
            cmd.CommandText = "SELECT Id, Brand, Code, Name, R, G, B, StockSpools FROM Threads ORDER BY Brand, Code;";
        else
        {
            cmd.CommandText = "SELECT Id, Brand, Code, Name, R, G, B, StockSpools FROM Threads WHERE Brand=$b ORDER BY Code;";
            cmd.Parameters.AddWithValue("$b", brand);
        }
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ThreadColor(r.GetString(2), r.GetString(3), r.GetString(1), (byte)r.GetInt32(4), (byte)r.GetInt32(5), (byte)r.GetInt32(6), r.GetInt32(7))
            {
                Id = r.GetInt32(0)
            });
        }
        return list;
    }

    public void UpsertThreads(IEnumerable<ThreadColor> threads)
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();
        foreach (var t in threads)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT INTO Threads (Brand, Code, Name, R, G, B, StockSpools)
VALUES ($b, $c, $n, $r, $g, $bl, $st)
ON CONFLICT(Brand, Code) DO UPDATE SET Name=excluded.Name, R=excluded.R, G=excluded.G, B=excluded.B;";
            cmd.Parameters.AddWithValue("$b", t.Brand);
            cmd.Parameters.AddWithValue("$c", t.Code);
            cmd.Parameters.AddWithValue("$n", t.Name);
            cmd.Parameters.AddWithValue("$r", t.R);
            cmd.Parameters.AddWithValue("$g", t.G);
            cmd.Parameters.AddWithValue("$bl", t.B);
            cmd.Parameters.AddWithValue("$st", t.StockSpools);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void UpdateThreadStock(int threadId, int stockSpools)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Threads SET StockSpools=$s WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$s", Math.Max(0, stockSpools));
        cmd.Parameters.AddWithValue("$id", threadId);
        cmd.ExecuteNonQuery();
    }

    public List<MachineProfile> GetMachineProfiles()
    {
        var list = new List<MachineProfile>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Brand, DefaultFormat, Needles, SpeedSpm, MaxHoopWidthMm, MaxHoopHeightMm, TrimTimeSeconds, ColorChangeSeconds, ExportFolderPath, IsDefault FROM MachineProfiles ORDER BY IsDefault DESC, Name;";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new MachineProfile
            {
                Id = r.GetInt64(0),
                Name = r.GetString(1),
                Brand = r.GetString(2),
                DefaultFormat = (MachineFormat)r.GetInt32(3),
                Needles = r.GetInt32(4),
                SpeedSpm = r.GetInt32(5),
                MaxHoopWidthMm = (float)r.GetDouble(6),
                MaxHoopHeightMm = (float)r.GetDouble(7),
                TrimTimeSeconds = r.GetDouble(8),
                ColorChangeSeconds = r.GetDouble(9),
                ExportFolderPath = r.GetString(10),
                IsDefault = r.GetInt32(11) == 1
            });
        }
        return list;
    }

    public MachineProfile GetDefaultMachineProfile()
        => GetMachineProfiles().FirstOrDefault(p => p.IsDefault) ?? GetMachineProfiles().FirstOrDefault() ?? new MachineProfile();

    public void SaveMachineProfile(MachineProfile p)
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();
        if (p.IsDefault)
        {
            using var clr = conn.CreateCommand();
            clr.Transaction = tx;
            clr.CommandText = "UPDATE MachineProfiles SET IsDefault=0;";
            clr.ExecuteNonQuery();
        }
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        if (p.Id <= 0)
        {
            cmd.CommandText = @"INSERT INTO MachineProfiles (Name, Brand, DefaultFormat, Needles, SpeedSpm, MaxHoopWidthMm, MaxHoopHeightMm, TrimTimeSeconds, ColorChangeSeconds, ExportFolderPath, IsDefault)
                                VALUES ($n,$b,$f,$ne,$s,$w,$h,$t,$c,$exp,$d);";
        }
        else
        {
            cmd.CommandText = @"UPDATE MachineProfiles SET Name=$n, Brand=$b, DefaultFormat=$f, Needles=$ne, SpeedSpm=$s, MaxHoopWidthMm=$w, MaxHoopHeightMm=$h, TrimTimeSeconds=$t, ColorChangeSeconds=$c, ExportFolderPath=$exp, IsDefault=$d WHERE Id=$id;";
            cmd.Parameters.AddWithValue("$id", p.Id);
        }
        cmd.Parameters.AddWithValue("$n", p.Name);
        cmd.Parameters.AddWithValue("$b", p.Brand);
        cmd.Parameters.AddWithValue("$f", (int)p.DefaultFormat);
        cmd.Parameters.AddWithValue("$ne", p.Needles);
        cmd.Parameters.AddWithValue("$s", p.SpeedSpm);
        cmd.Parameters.AddWithValue("$w", p.MaxHoopWidthMm);
        cmd.Parameters.AddWithValue("$h", p.MaxHoopHeightMm);
        cmd.Parameters.AddWithValue("$t", p.TrimTimeSeconds);
        cmd.Parameters.AddWithValue("$c", p.ColorChangeSeconds);
        cmd.Parameters.AddWithValue("$exp", p.ExportFolderPath);
        cmd.Parameters.AddWithValue("$d", p.IsDefault ? 1 : 0);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    public List<ProductionOrder> GetProductionOrders(OrderStatus? statusFilter = null)
    {
        var list = new List<ProductionOrder>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        if (statusFilter.HasValue)
        {
            cmd.CommandText = "SELECT Id, OrderNumber, DesignId, DesignName, CustomerName, GarmentDescription, SizeBreakdown, Quantity, StitchesPerPiece, PricePerThousand, SetupFee, UnitPrice, TotalPrice, EstimatedMinutesTotal, Status, DueDate, Notes, CreatedAt, UpdatedAt FROM ProductionOrders WHERE Status=$st ORDER BY DueDate ASC;";
            cmd.Parameters.AddWithValue("$st", (int)statusFilter.Value);
        }
        else
        {
            cmd.CommandText = "SELECT Id, OrderNumber, DesignId, DesignName, CustomerName, GarmentDescription, SizeBreakdown, Quantity, StitchesPerPiece, PricePerThousand, SetupFee, UnitPrice, TotalPrice, EstimatedMinutesTotal, Status, DueDate, Notes, CreatedAt, UpdatedAt FROM ProductionOrders ORDER BY CreatedAt DESC;";
        }
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ProductionOrder
            {
                Id = r.GetInt64(0),
                OrderNumber = r.GetString(1),
                DesignId = r.IsDBNull(2) ? null : r.GetInt64(2),
                DesignName = r.GetString(3),
                CustomerName = r.GetString(4),
                GarmentDescription = r.GetString(5),
                SizeBreakdown = r.GetString(6),
                Quantity = r.GetInt32(7),
                StitchesPerPiece = r.GetInt32(8),
                PricePerThousandStitches = Convert.ToDecimal(r.GetDouble(9)),
                SetupFee = Convert.ToDecimal(r.GetDouble(10)),
                UnitPrice = Convert.ToDecimal(r.GetDouble(11)),
                TotalPrice = Convert.ToDecimal(r.GetDouble(12)),
                EstimatedMinutesTotal = r.GetDouble(13),
                Status = (OrderStatus)r.GetInt32(14),
                DueDate = DateTime.Parse(r.GetString(15), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                Notes = r.GetString(16),
                CreatedAt = DateTime.Parse(r.GetString(17), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                UpdatedAt = DateTime.Parse(r.GetString(18), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public long SaveProductionOrder(ProductionOrder o)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        // Compute financials deterministically
        decimal unit = Math.Round((o.StitchesPerPiece / 1000m) * o.PricePerThousandStitches, 2);
        if (unit < 0.50m && o.StitchesPerPiece > 0) unit = 0.50m;
        o.UnitPrice = unit;
        o.TotalPrice = Math.Round(unit * Math.Max(1, o.Quantity) + o.SetupFee, 2);

        if (o.Id <= 0)
        {
            cmd.CommandText = @"
INSERT INTO ProductionOrders
(OrderNumber, DesignId, DesignName, CustomerName, GarmentDescription, SizeBreakdown, Quantity, StitchesPerPiece, PricePerThousand, SetupFee, UnitPrice, TotalPrice, EstimatedMinutesTotal, Status, DueDate, Notes, CreatedAt, UpdatedAt)
VALUES
($on,$did,$dn,$cn,$gd,$sb,$q,$sp,$ppt,$sf,$up,$tp,$min,$st,$due,$notes,$now,$now);
SELECT last_insert_rowid();";
            BindOrderParams(cmd, o, now);
            o.Id = Convert.ToInt64(cmd.ExecuteScalar());
        }
        else
        {
            cmd.CommandText = @"
UPDATE ProductionOrders SET
    OrderNumber=$on, DesignId=$did, DesignName=$dn, CustomerName=$cn, GarmentDescription=$gd, SizeBreakdown=$sb,
    Quantity=$q, StitchesPerPiece=$sp, PricePerThousand=$ppt, SetupFee=$sf, UnitPrice=$up, TotalPrice=$tp,
    EstimatedMinutesTotal=$min, Status=$st, DueDate=$due, Notes=$notes, UpdatedAt=$now
WHERE Id=$id;";
            cmd.Parameters.AddWithValue("$id", o.Id);
            BindOrderParams(cmd, o, now);
            cmd.ExecuteNonQuery();
        }
        AddAuditLog("Produção", "Encomenda", $"{o.OrderNumber} ({o.CustomerName}) x{o.Quantity} = €{o.TotalPrice:F2}");
        return o.Id;
    }

    private static void BindOrderParams(SqliteCommand cmd, ProductionOrder o, string now)
    {
        cmd.Parameters.AddWithValue("$on", o.OrderNumber);
        cmd.Parameters.AddWithValue("$did", (object?)o.DesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$dn", o.DesignName);
        cmd.Parameters.AddWithValue("$cn", o.CustomerName);
        cmd.Parameters.AddWithValue("$gd", o.GarmentDescription);
        cmd.Parameters.AddWithValue("$sb", o.SizeBreakdown);
        cmd.Parameters.AddWithValue("$q", o.Quantity);
        cmd.Parameters.AddWithValue("$sp", o.StitchesPerPiece);
        cmd.Parameters.AddWithValue("$ppt", (double)o.PricePerThousandStitches);
        cmd.Parameters.AddWithValue("$sf", (double)o.SetupFee);
        cmd.Parameters.AddWithValue("$up", (double)o.UnitPrice);
        cmd.Parameters.AddWithValue("$tp", (double)o.TotalPrice);
        cmd.Parameters.AddWithValue("$min", o.EstimatedMinutesTotal);
        cmd.Parameters.AddWithValue("$st", (int)o.Status);
        cmd.Parameters.AddWithValue("$due", o.DueDate.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$notes", o.Notes);
        cmd.Parameters.AddWithValue("$now", now);
    }

    public void UpdateOrderStatus(long orderId, OrderStatus status)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE ProductionOrders SET Status=$st, UpdatedAt=$now WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$st", (int)status);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$id", orderId);
        cmd.ExecuteNonQuery();
        AddAuditLog("Produção", "AlterarEstado", $"Encomenda ID={orderId} -> {status}");
    }

    public void DeleteProductionOrder(long orderId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM ProductionOrders WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", orderId);
        cmd.ExecuteNonQuery();
    }

    public void AddAuditLog(string category, string action, string details)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO AuditLogs (Timestamp, Category, Action, Details) VALUES ($ts, $cat, $act, $det);";
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$cat", category);
        cmd.Parameters.AddWithValue("$act", action);
        cmd.Parameters.AddWithValue("$det", details);
        cmd.ExecuteNonQuery();
    }

    public List<AuditLogEntry> GetRecentAuditLogs(int limit = 100)
    {
        var list = new List<AuditLogEntry>();
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Timestamp, Category, Action, Details FROM AuditLogs ORDER BY Id DESC LIMIT $lim;";
        cmd.Parameters.AddWithValue("$lim", limit);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new AuditLogEntry
            {
                Id = r.GetInt64(0),
                Timestamp = DateTime.Parse(r.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                Category = r.GetString(2),
                Action = r.GetString(3),
                Details = r.GetString(4)
            });
        }
        return list;
    }

    public string? GetSetting(string key)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Value FROM AppSettings WHERE Key=$k;";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar()?.ToString();
    }

    public void SetSetting(string key, string value)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO AppSettings (Key, Value) VALUES ($k, $v) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value;";
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", value);
        cmd.ExecuteNonQuery();
    }

    public void BackupDatabase(string destinationPath) => _db.BackupToFile(destinationPath);
}
