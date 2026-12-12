using RotinaBordados.Domain;

namespace RotinaBordados.App.MVP;

public interface IStudioView
{
    // View -> Presenter commands
    event EventHandler? ViewLoaded;
    event EventHandler? NewDesignRequested;
    event EventHandler<string>? LoadCollarSampleRequested;
    event EventHandler<string>? OpenFileRequested;
    event EventHandler<string>? SaveToDatabaseRequested;
    event EventHandler<string>? ExportFileRequested;
    event EventHandler? UndoRequested;
    event EventHandler? RedoRequested;
    event EventHandler<CanvasTool>? ToolChanged;
    event EventHandler<Guid?>? ObjectSelected;
    event EventHandler<EmbroideryObject>? ObjectAdded;
    event EventHandler<(List<EmbroideryObject> Objects, string Description)>? ObjectsBatchAdded;
    event EventHandler<(Guid ObjectId, float Dx, float Dy)>? ObjectMoved;
    event EventHandler<(Guid ObjectId, PointMm Anchor, float ScaleX, float ScaleY)>? ObjectScaled;
    event EventHandler<EmbroideryObject>? ObjectPropertiesUpdated;
    event EventHandler<int>? PaletteColorSelected;
    event EventHandler? DeleteSelectedObjectRequested;
    event EventHandler? DuplicateSelectedObjectRequested;
    event EventHandler? MirrorHorizontalRequested;
    event EventHandler? MirrorVerticalRequested;
    event EventHandler? MirrorCollarSymmetryRequested;
    event EventHandler<int>? MoveObjectSequenceDeltaRequested;
    event EventHandler? ToggleSelectedVisibilityRequested;
    event EventHandler? OptimizeColorsRequested;
    event EventHandler<(string Query, string Category, string Size)>? CatalogSearchRequested;
    event EventHandler<long>? OpenDesignFromDbRequested;
    event EventHandler<long>? DeleteDesignFromDbRequested;
    event EventHandler<long>? ViewRevisionsRequested;
    event EventHandler<(long DesignId, int VersionNumber)>? RestoreRevisionRequested;
    event EventHandler<string>? ImportFolderIntoCatalogRequested;
    event EventHandler<string>? ImportWilcomThreadsRequested;
    event EventHandler<(List<string> Sizes, string OutputFolder, MachineFormat Format, bool SaveToDb, bool GenerateWorksheets)>? BatchGradeAndExportRequested;
    event EventHandler<ProductionOrder>? SaveProductionOrderRequested;
    event EventHandler<(long OrderId, OrderStatus Status)>? UpdateOrderStatusRequested;
    event EventHandler<long>? DeleteProductionOrderRequested;
    event EventHandler<MachineProfile>? SaveMachineProfileRequested;
    event EventHandler<string>? BackupDatabaseRequested;
    event EventHandler<string>? GenerateWorksheetRequested;
    event EventHandler<(int ThreadId, int Stock)>? UpdateThreadStockRequested;

    // Presenter -> View updates
    void BindDesign(EmbroideryDesign design, Guid? selectedObjectId, CostEstimate estimate, MachineProfile activeMachine);
    void BindSelectedObject(EmbroideryObject? obj);
    void UpdateUndoRedoState(bool canUndo, bool canRedo);
    void UpdateActiveTool(CanvasTool tool);
    void UpdateActiveColorIndex(int colorIndex);
    void BindCatalog(List<DesignSummaryDto> items);
    void BindRevisions(List<DesignRevision> revisions);
    void BindProductionOrders(List<ProductionOrder> orders);
    void BindThreads(List<ThreadColor> threads);
    void BindMachineProfiles(List<MachineProfile> profiles);
    void BindAuditLogs(List<AuditLogEntry> logs);
    void SetStatusMessage(string message);
    void ShowInfo(string title, string message);
    void ShowError(string title, string message);
}
