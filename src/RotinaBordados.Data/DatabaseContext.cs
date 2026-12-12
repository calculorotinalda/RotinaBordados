using Microsoft.Data.Sqlite;
using RotinaBordados.Domain;

namespace RotinaBordados.Data;

public sealed class SqliteDatabaseContext
{
    public string DatabasePath { get; }
    public string ConnectionString { get; }

    public SqliteDatabaseContext(string? customDbPath = null)
    {
        if (string.IsNullOrWhiteSpace(customDbPath))
        {
            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RotinaBordados");
            Directory.CreateDirectory(appData);
            DatabasePath = Path.Combine(appData, "rotinabordados.db");
        }
        else
        {
            var dir = Path.GetDirectoryName(customDbPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            DatabasePath = customDbPath;
        }

        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        };
        ConnectionString = csb.ToString();
    }

    public SqliteConnection CreateOpenConnection()
    {
        var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public const int LatestSchemaVersion = 2;

    public int GetAppliedSchemaVersion()
    {
        using var conn = CreateOpenConnection();
        using var chk = conn.CreateCommand();
        chk.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='SchemaMigrations';";
        if (chk.ExecuteScalar() == null) return 0;

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(MAX(Version), 0) FROM SchemaMigrations;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void InitializeSchemaAndSeed()
    {
        bool dbExistedWithData = File.Exists(DatabasePath) && new FileInfo(DatabasePath).Length > 4096;
        int currentVersion = dbExistedWithData ? GetAppliedSchemaVersion() : 0;

        // Automatic pre-migration safety backup whenever upgrading an existing user database!
        if (dbExistedWithData && currentVersion < LatestSchemaVersion)
        {
            string backupDir = Path.Combine(Path.GetDirectoryName(DatabasePath) ?? ".", "backups");
            Directory.CreateDirectory(backupDir);
            string preBackup = Path.Combine(backupDir, $"pre_migration_v{currentVersion}_to_v{LatestSchemaVersion}_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            BackupToFile(preBackup);
        }

        using var conn = CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        Execute(conn, tx, @"
CREATE TABLE IF NOT EXISTS SchemaMigrations (
    Version INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    AppliedAt TEXT NOT NULL
);");

        Execute(conn, tx, @"
CREATE TABLE IF NOT EXISTS Designs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    Category TEXT NOT NULL DEFAULT 'Geral',
    GarmentType TEXT NOT NULL DEFAULT '',
    SizeLabel TEXT NOT NULL DEFAULT '',
    CustomerName TEXT NOT NULL DEFAULT '',
    MachineFormat INTEGER NOT NULL DEFAULT 0,
    StitchCount INTEGER NOT NULL DEFAULT 0,
    ColorCount INTEGER NOT NULL DEFAULT 0,
    WidthMm REAL NOT NULL DEFAULT 0,
    HeightMm REAL NOT NULL DEFAULT 0,
    VersionNumber INTEGER NOT NULL DEFAULT 1,
    Tags TEXT NOT NULL DEFAULT '',
    Notes TEXT NOT NULL DEFAULT '',
    SourceFilePath TEXT NULL,
    ThumbnailPng BLOB NULL,
    PayloadJson TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS IX_Designs_Name ON Designs(Name);
CREATE INDEX IF NOT EXISTS IX_Designs_Category ON Designs(Category);
CREATE INDEX IF NOT EXISTS IX_Designs_Customer ON Designs(CustomerName);

CREATE TABLE IF NOT EXISTS DesignRevisions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DesignId INTEGER NOT NULL,
    VersionNumber INTEGER NOT NULL,
    ChangeSummary TEXT NOT NULL,
    StitchCount INTEGER NOT NULL,
    PayloadJson TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY(DesignId) REFERENCES Designs(Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Threads (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Brand TEXT NOT NULL,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    R INTEGER NOT NULL,
    G INTEGER NOT NULL,
    B INTEGER NOT NULL,
    StockSpools INTEGER NOT NULL DEFAULT 5,
    UNIQUE(Brand, Code)
);

CREATE TABLE IF NOT EXISTS MachineProfiles (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL UNIQUE,
    Brand TEXT NOT NULL,
    DefaultFormat INTEGER NOT NULL DEFAULT 0,
    Needles INTEGER NOT NULL DEFAULT 15,
    SpeedSpm INTEGER NOT NULL DEFAULT 850,
    MaxHoopWidthMm REAL NOT NULL DEFAULT 360,
    MaxHoopHeightMm REAL NOT NULL DEFAULT 240,
    TrimTimeSeconds REAL NOT NULL DEFAULT 4.5,
    ColorChangeSeconds REAL NOT NULL DEFAULT 7.0,
    ExportFolderPath TEXT NOT NULL DEFAULT '',
    IsDefault INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS ProductionOrders (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    OrderNumber TEXT NOT NULL UNIQUE,
    DesignId INTEGER NULL,
    DesignName TEXT NOT NULL,
    CustomerName TEXT NOT NULL,
    GarmentDescription TEXT NOT NULL,
    SizeBreakdown TEXT NOT NULL DEFAULT '',
    Quantity INTEGER NOT NULL DEFAULT 1,
    StitchesPerPiece INTEGER NOT NULL DEFAULT 0,
    PricePerThousand REAL NOT NULL DEFAULT 0.45,
    SetupFee REAL NOT NULL DEFAULT 5.00,
    UnitPrice REAL NOT NULL DEFAULT 0,
    TotalPrice REAL NOT NULL DEFAULT 0,
    EstimatedMinutesTotal REAL NOT NULL DEFAULT 0,
    Status INTEGER NOT NULL DEFAULT 0,
    DueDate TEXT NOT NULL,
    Notes TEXT NOT NULL DEFAULT '',
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY(DesignId) REFERENCES Designs(Id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS AuditLogs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Timestamp TEXT NOT NULL,
    Category TEXT NOT NULL,
    Action TEXT NOT NULL,
    Details TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS AppSettings (
    Key TEXT PRIMARY KEY,
    Value TEXT NOT NULL
);
");

        // Seed Machine Profiles if empty
        if (CountTable(conn, tx, "MachineProfiles") == 0)
        {
            var profiles = new[]
            {
                ("Tajima TFMX-II (15 Agulhas)", "Tajima", (int)MachineFormat.TajimaDst, 15, 850, 360f, 240f, 4.5, 7.0, 1),
                ("Barudan BEKY-S1501CII", "Barudan", (int)MachineFormat.BarudanU03, 15, 900, 330f, 220f, 4.0, 6.5, 0),
                ("Brother PR-1055X", "Brother", (int)MachineFormat.BrotherPes, 10, 750, 360f, 200f, 5.0, 8.0, 0),
                ("Happy Japan HCD3-1501", "Happy", (int)MachineFormat.TajimaDst, 15, 850, 400f, 320f, 4.5, 7.0, 0)
            };

            foreach (var p in profiles)
            {
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO MachineProfiles
                    (Name, Brand, DefaultFormat, Needles, SpeedSpm, MaxHoopWidthMm, MaxHoopHeightMm, TrimTimeSeconds, ColorChangeSeconds, IsDefault)
                    VALUES ($n,$b,$f,$ne,$s,$w,$h,$t,$c,$d);";
                cmd.Parameters.AddWithValue("$n", p.Item1);
                cmd.Parameters.AddWithValue("$b", p.Item2);
                cmd.Parameters.AddWithValue("$f", p.Item3);
                cmd.Parameters.AddWithValue("$ne", p.Item4);
                cmd.Parameters.AddWithValue("$s", p.Item5);
                cmd.Parameters.AddWithValue("$w", p.Item6);
                cmd.Parameters.AddWithValue("$h", p.Item7);
                cmd.Parameters.AddWithValue("$t", p.Item8);
                cmd.Parameters.AddWithValue("$c", p.Item9);
                cmd.Parameters.AddWithValue("$d", p.Item10);
                cmd.ExecuteNonQuery();
            }
        }

        // Seed default Madeira Classic 40 threads if empty
        if (CountTable(conn, tx, "Threads") == 0)
        {
            foreach (var tc in EmbroideryDesign.CreateDefaultPalette())
            {
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT OR IGNORE INTO Threads (Brand, Code, Name, R, G, B, StockSpools)
                                    VALUES ($b,$c,$n,$r,$g,$bl,$st);";
                cmd.Parameters.AddWithValue("$b", tc.Brand);
                cmd.Parameters.AddWithValue("$c", tc.Code);
                cmd.Parameters.AddWithValue("$n", tc.Name);
                cmd.Parameters.AddWithValue("$r", tc.R);
                cmd.Parameters.AddWithValue("$g", tc.G);
                cmd.Parameters.AddWithValue("$bl", tc.B);
                cmd.Parameters.AddWithValue("$st", tc.StockSpools);
                cmd.ExecuteNonQuery();
            }
        }

        // Record V1 initial schema migration if not yet recorded
        RecordMigrationIfMissing(conn, tx, 1, "V1_InitialSchema");

        // V2 Migration: Update channel settings & schema metadata for future releases
        if (currentVersion < 2)
        {
            Execute(conn, tx, @"
INSERT OR IGNORE INTO AppSettings (Key, Value) VALUES ('UpdateChannel', 'stable');
INSERT OR IGNORE INTO AppSettings (Key, Value) VALUES ('UpdateManifestSource', '');
INSERT OR IGNORE INTO AppSettings (Key, Value) VALUES ('AutoCheckUpdates', 'true');
");
            RecordMigrationIfMissing(conn, tx, 2, "V2_UpdateSettingsAndMetadata");
        }

        tx.Commit();
    }

    private static void RecordMigrationIfMissing(SqliteConnection conn, SqliteTransaction tx, int version, string name)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO SchemaMigrations (Version, Name, AppliedAt) VALUES ($v, $n, $ts);";
        cmd.Parameters.AddWithValue("$v", version);
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void BackupToFile(string destinationPath)
    {
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        using var source = CreateOpenConnection();
        using var dest = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destinationPath }.ToString());
        dest.Open();
        source.BackupDatabase(dest);
    }

    private static void Execute(SqliteConnection conn, SqliteTransaction tx, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static long CountTable(SqliteConnection conn, SqliteTransaction tx, string table)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT COUNT(1) FROM {table};";
        return Convert.ToInt64(cmd.ExecuteScalar());
    }
}
