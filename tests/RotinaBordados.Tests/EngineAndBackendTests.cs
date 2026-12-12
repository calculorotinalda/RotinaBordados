using System.Text.Json;
using RotinaBordados.App.MVP;
using RotinaBordados.App.Services;
using RotinaBordados.App.UI;
using RotinaBordados.Data;
using RotinaBordados.Domain;
using RotinaBordados.Engine;
using RotinaBordados.Engine.Codecs;
using Xunit;

namespace RotinaBordados.Tests;

public class EngineAndBackendTests
{
    [Fact]
    public void CollarFloralTemplate_GeneratesValidStitchesAndCostEstimate()
    {
        var design = DesignTemplates.CreateCollarFloralSample("2A");
        Assert.True(design.Objects.Count > 20);
        Assert.True(design.TotalStitches > 1500, $"Expected >1500 stitches, got {design.TotalStitches}");

        var est = CostAndTimeEstimator.Calculate(design, new MachineProfile { SpeedSpm = 850 });
        Assert.True(est.UpperThreadMeters > 3.0);
        Assert.True(est.MachineMinutesPerPiece > 1.5);
        Assert.True(est.SuggestedUnitPrice >= 1.00m);
        Assert.NotEmpty(est.PerColorUsage);
    }

    [Fact]
    public void Dst_Exp_Pes_Codecs_RoundTripSuccessfully()
    {
        var design = DesignTemplates.CreateCollarFloralSample("2A");
        string tmpDir = Path.Combine(Path.GetTempPath(), "RotinaBordadosTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            string dstPath = Path.Combine(tmpDir, "2AFlores.dst");
            string expPath = Path.Combine(tmpDir, "2AFlores.exp");
            string pesPath = Path.Combine(tmpDir, "2AFlores.pes");
            string svgPath = Path.Combine(tmpDir, "2AFlores.svg");

            EmbroideryFileService.SaveFile(design, dstPath);
            EmbroideryFileService.SaveFile(design, expPath);
            EmbroideryFileService.SaveFile(design, pesPath);
            EmbroideryFileService.SaveFile(design, svgPath);

            Assert.True(new FileInfo(dstPath).Length > 512);
            Assert.True(new FileInfo(expPath).Length > 100);
            Assert.True(new FileInfo(pesPath).Length > 580);
            Assert.True(new FileInfo(svgPath).Length > 500);

            var readDst = EmbroideryFileService.LoadFile(dstPath);
            var readExp = EmbroideryFileService.LoadFile(expPath);
            var readPes = EmbroideryFileService.LoadFile(pesPath);

            Assert.True(readDst.TotalStitches > 1000);
            Assert.True(readExp.TotalStitches > 1000);
            Assert.True(readPes.TotalStitches > 1000);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void AutoGrader_ScalesDimensionsAndRecalculatesStitches()
    {
        var base2A = DesignTemplates.CreateCollarFloralSample("2A");
        var graded8A = DesignTemplates.GradeDesignToSize(base2A, "7A-8A", 1.22f);

        Assert.True(graded8A.GetBounds().Width > base2A.GetBounds().Width * 1.15f);
        Assert.True(graded8A.TotalStitches > base2A.TotalStitches);
    }

    [Fact]
    public void SqliteRepository_PersistsDesignsRevisionsOrdersAndBackup()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "RotinaSqliteTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        string dbPath = Path.Combine(tmpDir, "test.db");
        string backupPath = Path.Combine(tmpDir, "backup.db");

        try
        {
            var ctx = new SqliteDatabaseContext(dbPath);
            ctx.InitializeSchemaAndSeed();
            var repo = new SqliteRotinaRepository(ctx);

            var design = DesignTemplates.CreateCollarFloralSample("4A");
            string json = EmbroideryFileService.SerializeToRbdJson(design);
            byte[] thumb = TrueViewRenderer.RenderThumbnailPng(design, 160, 120);

            long id = repo.SaveDesign(design, json, thumb, "Versão inicial");
            Assert.True(id > 0);
            Assert.Equal(1, design.VersionNumber);

            // Second save must increment revision
            design.Name = "4A_Flores_Rev2";
            repo.SaveDesign(design, EmbroideryFileService.SerializeToRbdJson(design), thumb, "Ajuste densidade");
            Assert.Equal(2, design.VersionNumber);

            var revisions = repo.GetDesignRevisions(id);
            Assert.Equal(2, revisions.Count);

            var found = repo.SearchDesigns("Flores");
            Assert.Single(found);
            Assert.Equal("4A_Flores_Rev2", found[0].Name);

            // Production order pricing
            var order = new ProductionOrder
            {
                OrderNumber = "ORD-TEST-01",
                DesignId = id,
                DesignName = design.Name,
                CustomerName = "Cliente Teste",
                GarmentDescription = "Gola 4A",
                Quantity = 10,
                StitchesPerPiece = 4000,
                PricePerThousandStitches = 0.50m,
                SetupFee = 5.00m
            };
            repo.SaveProductionOrder(order);
            Assert.Equal(2.00m, order.UnitPrice);
            Assert.Equal(25.00m, order.TotalPrice);

            repo.BackupDatabase(backupPath);
            Assert.True(File.Exists(backupPath));
            Assert.True(new FileInfo(backupPath).Length > 0);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void MvpPresenter_HandlesUndoRedoAndCollarSymmetryWithoutUi()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "RotinaMvpTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var ctx = new SqliteDatabaseContext(Path.Combine(tmpDir, "mvp.db"));
            ctx.InitializeSchemaAndSeed();
            var repo = new SqliteRotinaRepository(ctx);

            var mockView = new FakeStudioView();
            var presenter = new StudioPresenter(mockView, repo);
            presenter.OnViewLoaded();

            int initialObjects = presenter.CurrentDesign.Objects.Count;
            var rect = new EmbroideryObject
            {
                Name = "Motivo Esquerdo",
                ShapeKind = ShapeKind.Rectangle,
                FillType = StitchFillType.Tatami,
                ControlPoints = new List<PointMm> { new(-50, 10), new(-30, 25) }
            };

            presenter.AddObject(rect);
            Assert.Equal(initialObjects + 1, presenter.CurrentDesign.Objects.Count);

            // Mirror symmetrically across collar center X=0
            presenter.CreateSymmetryMirrorCopy();
            Assert.Equal(initialObjects + 2, presenter.CurrentDesign.Objects.Count);
            var mirrored = presenter.CurrentDesign.Objects.Last();
            Assert.True(mirrored.GetBounds().Center.X > 0, "Mirrored copy should be on positive X side");

            // Undo removes mirrored copy
            presenter.Undo();
            Assert.Equal(initialObjects + 1, presenter.CurrentDesign.Objects.Count);

            // Redo restores mirrored copy
            presenter.Redo();
            Assert.Equal(initialObjects + 2, presenter.CurrentDesign.Objects.Count);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void RealMainStudioForm_SelectAndAllDrawingTools_DoNotStackOverflow()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "RotinaUiRegression_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        Exception? threadEx = null;

        var staThread = new Thread(() =>
        {
            try
            {
                string dbPath = Path.Combine(tmpDir, "ui_test.db");
                var ctx = new SqliteDatabaseContext(dbPath);
                ctx.InitializeSchemaAndSeed();
                var repo = new SqliteRotinaRepository(ctx);

                using var form = new MainStudioForm(dbPath);
                var presenter = new StudioPresenter(form, repo);

                // Force native WinForms ListView handle creation (triggers real SelectedIndexChanged notifications!)
                var _ = form.Handle;
                presenter.OnViewLoaded();

                // Select first object, then second object (this previously triggered 0xc00000fd StackOverflow!)
                var firstId = presenter.CurrentDesign.Objects[0].Id;
                var secondId = presenter.CurrentDesign.Objects[1].Id;
                presenter.SelectObject(firstId);
                presenter.SelectObject(secondId);

                // Exercise EVERY drawing tool object creation
                presenter.AddObject(new EmbroideryObject
                {
                    Name = "Run Test",
                    ShapeKind = ShapeKind.Polyline,
                    FillType = StitchFillType.Run,
                    ControlPoints = new List<PointMm> { new(-20, 0), new(0, 15), new(20, 0) }
                });
                presenter.AddObject(new EmbroideryObject
                {
                    Name = "Satin Test",
                    ShapeKind = ShapeKind.Polyline,
                    FillType = StitchFillType.Satin,
                    ControlPoints = new List<PointMm> { new(-20, -10), new(0, -15), new(20, -10) }
                });
                presenter.AddObject(new EmbroideryObject
                {
                    Name = "Tatami Test",
                    ShapeKind = ShapeKind.Polygon,
                    FillType = StitchFillType.Tatami,
                    ControlPoints = new List<PointMm> { new(-10, -10), new(10, -10), new(10, 10), new(-10, 10) }
                });
                presenter.AddObjectsBatch(DesignTemplates.CreatePinkFlowerCluster(30, 30, "FlorTeste", 1.0f), "Ramo Floral");
                presenter.AddObject(new EmbroideryObject
                {
                    Name = "Texto Test",
                    ShapeKind = ShapeKind.Text,
                    FillType = StitchFillType.Satin,
                    TextContent = "ABC",
                    LetterHeightMm = 12f,
                    ControlPoints = new List<PointMm> { new(0, 25) }
                });

                Assert.True(presenter.CurrentDesign.TotalStitches > 2500);
                presenter.ScaleObject(presenter.SelectedObjectId!.Value, new PointMm(0, 25), 1.2f, 1.2f);
                presenter.Undo();
                presenter.Redo();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join(TimeSpan.FromSeconds(20));

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);

        Assert.Null(threadEx);
    }

    [Fact]
    public async Task UpdateService_AndSqliteMigrations_WorkEndToEnd()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "RotinaUpdateTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            // 1. Verify SQLite SchemaMigrations reaches LatestSchemaVersion
            string dbPath = Path.Combine(tmpDir, "mig.db");
            var ctx = new SqliteDatabaseContext(dbPath);
            ctx.InitializeSchemaAndSeed();
            Assert.Equal(SqliteDatabaseContext.LatestSchemaVersion, ctx.GetAppliedSchemaVersion());

            // 2. Verify UpdateService detects newer version & verifies SHA-256
            string fakeInstaller = Path.Combine(tmpDir, "RotinaBordados_StudioPro_Setup_9.9.0.exe");
            File.WriteAllText(fakeInstaller, "FAKE_INSTALLER_PAYLOAD_FOR_SHA256_TEST");
            string sha = UpdateService.ComputeSha256(fakeInstaller);

            var manifest = new UpdateManifest
            {
                Version = "9.9.0",
                ReleaseDate = "2026-12-12",
                InstallerFileName = Path.GetFileName(fakeInstaller),
                Sha256 = sha,
                ReleaseNotes = new List<string> { "Teste de atualizacao" }
            };
            File.WriteAllText(Path.Combine(tmpDir, "update-manifest.json"), JsonSerializer.Serialize(manifest));

            var check = await UpdateService.CheckForUpdatesAsync(tmpDir);
            Assert.True(check.IsUpdateAvailable);
            Assert.Equal(new Version(9, 9, 0), check.LatestVersion);

            string verifiedPath = await UpdateService.PrepareInstallerAndVerifyAsync(check);
            Assert.Equal(fakeInstaller, verifiedPath);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }

#pragma warning disable CS0067
    private sealed class FakeStudioView : IStudioView
    {
        public event EventHandler? ViewLoaded;
        public event EventHandler? NewDesignRequested;
        public event EventHandler<string>? LoadCollarSampleRequested;
        public event EventHandler<string>? OpenFileRequested;
        public event EventHandler<string>? SaveToDatabaseRequested;
        public event EventHandler<string>? ExportFileRequested;
        public event EventHandler? UndoRequested;
        public event EventHandler? RedoRequested;
        public event EventHandler<CanvasTool>? ToolChanged;
        public event EventHandler<Guid?>? ObjectSelected;
        public event EventHandler<EmbroideryObject>? ObjectAdded;
        public event EventHandler<(List<EmbroideryObject> Objects, string Description)>? ObjectsBatchAdded;
        public event EventHandler<(Guid ObjectId, float Dx, float Dy)>? ObjectMoved;
        public event EventHandler<(Guid ObjectId, PointMm Anchor, float ScaleX, float ScaleY)>? ObjectScaled;
        public event EventHandler<EmbroideryObject>? ObjectPropertiesUpdated;
        public event EventHandler<int>? PaletteColorSelected;
        public event EventHandler? DeleteSelectedObjectRequested;
        public event EventHandler? DuplicateSelectedObjectRequested;
        public event EventHandler? MirrorHorizontalRequested;
        public event EventHandler? MirrorVerticalRequested;
        public event EventHandler? MirrorCollarSymmetryRequested;
        public event EventHandler<int>? MoveObjectSequenceDeltaRequested;
        public event EventHandler? ToggleSelectedVisibilityRequested;
        public event EventHandler? OptimizeColorsRequested;
        public event EventHandler<(string Query, string Category, string Size)>? CatalogSearchRequested;
        public event EventHandler<long>? OpenDesignFromDbRequested;
        public event EventHandler<long>? DeleteDesignFromDbRequested;
        public event EventHandler<long>? ViewRevisionsRequested;
        public event EventHandler<(long DesignId, int VersionNumber)>? RestoreRevisionRequested;
        public event EventHandler<string>? ImportFolderIntoCatalogRequested;
        public event EventHandler<string>? ImportWilcomThreadsRequested;
        public event EventHandler<(List<string> Sizes, string OutputFolder, MachineFormat Format, bool SaveToDb, bool GenerateWorksheets)>? BatchGradeAndExportRequested;
        public event EventHandler<ProductionOrder>? SaveProductionOrderRequested;
        public event EventHandler<(long OrderId, OrderStatus Status)>? UpdateOrderStatusRequested;
        public event EventHandler<long>? DeleteProductionOrderRequested;
        public event EventHandler<MachineProfile>? SaveMachineProfileRequested;
        public event EventHandler<string>? BackupDatabaseRequested;
        public event EventHandler<string>? GenerateWorksheetRequested;
        public event EventHandler<(int ThreadId, int Stock)>? UpdateThreadStockRequested;

        public void BindDesign(EmbroideryDesign design, Guid? selectedObjectId, CostEstimate estimate, MachineProfile activeMachine) { }
        public void BindSelectedObject(EmbroideryObject? obj) { }
        public void UpdateUndoRedoState(bool canUndo, bool canRedo) { }
        public void UpdateActiveTool(CanvasTool tool) { }
        public void UpdateActiveColorIndex(int colorIndex) { }
        public void BindCatalog(List<DesignSummaryDto> items) { }
        public void BindRevisions(List<DesignRevision> revisions) { }
        public void BindProductionOrders(List<ProductionOrder> orders) { }
        public void BindThreads(List<ThreadColor> threads) { }
        public void BindMachineProfiles(List<MachineProfile> profiles) { }
        public void BindAuditLogs(List<AuditLogEntry> logs) { }
        public void SetStatusMessage(string message) { }
        public void ShowInfo(string title, string message) { }
        public void ShowError(string title, string message) { }
    }
#pragma warning restore CS0067
}
