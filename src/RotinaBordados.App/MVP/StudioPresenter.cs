using RotinaBordados.Data;
using RotinaBordados.Domain;
using RotinaBordados.Engine;
using RotinaBordados.Engine.Codecs;

namespace RotinaBordados.App.MVP;

public sealed class StudioPresenter
{
    private readonly IStudioView _view;
    private readonly IRotinaRepository _repo;
    private readonly Stack<EmbroideryDesign> _undoStack = new();
    private readonly Stack<EmbroideryDesign> _redoStack = new();
    private const int MaxHistory = 40;

    public EmbroideryDesign CurrentDesign { get; private set; }
    public Guid? SelectedObjectId { get; private set; }
    public CanvasTool ActiveTool { get; private set; } = CanvasTool.Select;
    public int ActiveColorIndex { get; private set; } = 2; // Rosa Pétala
    public MachineProfile ActiveMachine { get; private set; }

    public StudioPresenter(IStudioView view, IRotinaRepository repo)
    {
        _view = view;
        _repo = repo;
        ActiveMachine = _repo.GetDefaultMachineProfile();
        CurrentDesign = DesignTemplates.CreateCollarFloralSample("2A");
        WireEvents();
    }

    private void WireEvents()
    {
        _view.ViewLoaded += (_, _) => OnViewLoaded();
        _view.NewDesignRequested += (_, _) => CreateNewBlankDesign();
        _view.LoadCollarSampleRequested += (_, size) => LoadCollarSample(size);
        _view.OpenFileRequested += (_, path) => OpenFile(path);
        _view.SaveToDatabaseRequested += (_, summary) => SaveCurrentDesignToDb(summary);
        _view.ExportFileRequested += (_, path) => ExportCurrentDesign(path);
        _view.UndoRequested += (_, _) => Undo();
        _view.RedoRequested += (_, _) => Redo();
        _view.ToolChanged += (_, tool) => { ActiveTool = tool; _view.UpdateActiveTool(tool); };
        _view.ObjectSelected += (_, id) => SelectObject(id);
        _view.ObjectAdded += (_, obj) => AddObject(obj);
        _view.ObjectsBatchAdded += (_, batch) => AddObjectsBatch(batch.Objects, batch.Description);
        _view.ObjectMoved += (_, move) => MoveObject(move.ObjectId, move.Dx, move.Dy);
        _view.ObjectScaled += (_, sc) => ScaleObject(sc.ObjectId, sc.Anchor, sc.ScaleX, sc.ScaleY);
        _view.ObjectPropertiesUpdated += (_, updated) => UpdateObjectProperties(updated);
        _view.PaletteColorSelected += (_, colorIdx) => SelectPaletteColor(colorIdx);
        _view.DeleteSelectedObjectRequested += (_, _) => DeleteSelectedObject();
        _view.DuplicateSelectedObjectRequested += (_, _) => DuplicateSelectedObject();
        _view.MirrorHorizontalRequested += (_, _) => MirrorSelected(horizontal: true);
        _view.MirrorVerticalRequested += (_, _) => MirrorSelected(horizontal: false);
        _view.MirrorCollarSymmetryRequested += (_, _) => CreateSymmetryMirrorCopy();
        _view.MoveObjectSequenceDeltaRequested += (_, delta) => MoveSelectedSequence(delta);
        _view.ToggleSelectedVisibilityRequested += (_, _) => ToggleSelectedVisibility();
        _view.OptimizeColorsRequested += (_, _) => OptimizeColors();
        _view.CatalogSearchRequested += (_, f) => RefreshCatalog(f.Query, f.Category, f.Size);
        _view.OpenDesignFromDbRequested += (_, id) => OpenDesignFromDb(id);
        _view.DeleteDesignFromDbRequested += (_, id) => DeleteDesignFromDb(id);
        _view.ViewRevisionsRequested += (_, id) => _view.BindRevisions(_repo.GetDesignRevisions(id));
        _view.RestoreRevisionRequested += (_, req) => RestoreRevision(req.DesignId, req.VersionNumber);
        _view.ImportFolderIntoCatalogRequested += (_, folder) => ImportFolderIntoCatalog(folder);
        _view.ImportWilcomThreadsRequested += (_, folder) => ImportWilcomThreadCharts(folder);
        _view.BatchGradeAndExportRequested += (_, req) => BatchGradeAndExport(req.Sizes, req.OutputFolder, req.Format, req.SaveToDb, req.GenerateWorksheets);
        _view.SaveProductionOrderRequested += (_, ord) => SaveProductionOrder(ord);
        _view.UpdateOrderStatusRequested += (_, upd) => UpdateOrderStatus(upd.OrderId, upd.Status);
        _view.DeleteProductionOrderRequested += (_, id) => { _repo.DeleteProductionOrder(id); RefreshProductionOrders(); };
        _view.SaveMachineProfileRequested += (_, prof) => SaveMachineProfile(prof);
        _view.BackupDatabaseRequested += (_, dest) => BackupDatabase(dest);
        _view.GenerateWorksheetRequested += (_, path) => GenerateWorksheet(path);
        _view.UpdateThreadStockRequested += (_, upd) => { _repo.UpdateThreadStock(upd.ThreadId, upd.Stock); _view.BindThreads(_repo.GetThreads()); };
    }

    public void OnViewLoaded()
    {
        ActiveMachine = _repo.GetDefaultMachineProfile();

        // Seed sample design into SQLite on very first run so Catalog is immediately rich & useful
        var existing = _repo.SearchDesigns();
        if (existing.Count == 0)
        {
            SaveCurrentDesignToDb("Desenho de demonstração inicial (2AFlores)", silent: true);

            // Seed one sample production order
            var est = CostAndTimeEstimator.Calculate(CurrentDesign, ActiveMachine);
            _repo.SaveProductionOrder(new ProductionOrder
            {
                OrderNumber = $"ORD-{DateTime.Now:yyyyMMdd}-001",
                DesignId = CurrentDesign.DatabaseId,
                DesignName = CurrentDesign.Name,
                CustomerName = "Atelier Adília",
                GarmentDescription = "Gola Redonda Infantil c/ Flores",
                SizeBreakdown = "2A (x10), 4A (x10), 6A (x10)",
                Quantity = 30,
                StitchesPerPiece = CurrentDesign.TotalStitches,
                PricePerThousandStitches = 0.45m,
                SetupFee = 5.00m,
                EstimatedMinutesTotal = Math.Round(est.MachineMinutesPerPiece * 30, 1),
                Status = OrderStatus.Pendente,
                DueDate = DateTime.Today.AddDays(4),
                Notes = "Exportar em Tajima .DST para Pen USB. Verificar linha Rosa 1108."
            });
        }
        else
        {
            OpenDesignFromDb(existing[0].Id, silent: true);
        }

        RefreshAllViews();
        _view.SetStatusMessage($"RotinaBordados Studio Pro pronto • Base de dados SQLite ativa • Máquina: {ActiveMachine.Name}");
    }

    public void CreateNewBlankDesign()
    {
        PushUndo();
        CurrentDesign = new EmbroideryDesign
        {
            Name = $"Desenho_{DateTime.Now:HHmm}",
            Code = $"RB-{DateTime.Now:yyyyMMdd-HHmm}",
            MachineFormat = ActiveMachine.DefaultFormat,
            HoopWidthMm = MathF.Min(300f, ActiveMachine.MaxHoopWidthMm),
            HoopHeightMm = MathF.Min(200f, ActiveMachine.MaxHoopHeightMm)
        };
        SelectedObjectId = null;
        RefreshDesignView();
        _view.SetStatusMessage("Novo desenho em branco criado.");
    }

    public void LoadCollarSample(string sizeLabel)
    {
        PushUndo();
        CurrentDesign = DesignTemplates.CreateCollarFloralSample(sizeLabel);
        SelectedObjectId = CurrentDesign.Objects.FirstOrDefault()?.Id;
        RefreshDesignView();
        _view.SetStatusMessage($"Modelo paramétrico de gola floral ({sizeLabel}) carregado com {CurrentDesign.TotalStitches:N0} pontos.");
    }

    public void OpenFile(string filePath)
    {
        try
        {
            PushUndo();
            CurrentDesign = EmbroideryFileService.LoadFile(filePath);
            SelectedObjectId = CurrentDesign.Objects.FirstOrDefault()?.Id;
            _repo.AddAuditLog("Ficheiro", "Abrir", $"{Path.GetFileName(filePath)} ({CurrentDesign.TotalStitches} pts)");
            RefreshDesignView();
            RefreshAuditLogs();
            _view.SetStatusMessage($"Ficheiro aberto: {Path.GetFileName(filePath)} — {CurrentDesign.TotalStitches:N0} pontos.");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro ao Abrir Ficheiro", ex.Message);
        }
    }

    public void SaveCurrentDesignToDb(string changeSummary = "Guardado no Estúdio", bool silent = false)
    {
        try
        {
            StitchGenerator.RegenerateAll(CurrentDesign);
            string json = EmbroideryFileService.SerializeToRbdJson(CurrentDesign);
            byte[] thumb = TrueViewRenderer.RenderThumbnailPng(CurrentDesign, 280, 190, darkBg: false);
            _repo.SaveDesign(CurrentDesign, json, thumb, string.IsNullOrWhiteSpace(changeSummary) ? "Guardado no Estúdio" : changeSummary);
            RefreshCatalog();
            RefreshAuditLogs();
            RefreshDesignView();
            _view.SetStatusMessage($"Desenho '{CurrentDesign.Name}' guardado na BD SQLite (v{CurrentDesign.VersionNumber}).");
            if (!silent)
                _view.ShowInfo("Guardado na Base de Dados", $"'{CurrentDesign.Name}' gravado com sucesso na base de dados SQLite (Versão v{CurrentDesign.VersionNumber}).");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro SQLite", ex.Message);
        }
    }

    public void ExportCurrentDesign(string filePath)
    {
        try
        {
            StitchGenerator.RegenerateAll(CurrentDesign);
            EmbroideryFileService.SaveFile(CurrentDesign, filePath);
            _repo.AddAuditLog("Exportação", Path.GetExtension(filePath).ToUpperInvariant(), $"{CurrentDesign.Name} -> {filePath}");
            RefreshAuditLogs();
            _view.SetStatusMessage($"Exportado com sucesso: {filePath}");
            _view.ShowInfo("Exportação Concluída", $"Ficheiro gravado em:\n{filePath}\n\nTotal de pontos: {CurrentDesign.TotalStitches:N0}");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro ao Exportar", ex.Message);
        }
    }

    public void AddObject(EmbroideryObject obj)
    {
        PushUndo();
        obj.SequenceOrder = CurrentDesign.Objects.Count;
        obj.ColorIndex = ActiveColorIndex;
        StitchGenerator.RegenerateObject(obj);
        CurrentDesign.Objects.Add(obj);
        SelectedObjectId = obj.Id;
        RefreshDesignView();
        _view.SetStatusMessage($"Objeto '{obj.Name}' adicionado ({obj.StitchCount:N0} pontos).");
    }

    public void AddObjectsBatch(List<EmbroideryObject> objects, string description)
    {
        if (objects.Count == 0) return;
        PushUndo();
        foreach (var obj in objects)
        {
            obj.SequenceOrder = CurrentDesign.Objects.Count;
            StitchGenerator.RegenerateObject(obj);
            CurrentDesign.Objects.Add(obj);
        }
        SelectedObjectId = objects[^1].Id;
        RefreshDesignView();
        int totalPts = objects.Sum(o => o.StitchCount);
        _view.SetStatusMessage($"{description} adicionado ({objects.Count} elementos, {totalPts:N0} pontos).");
    }

    public void SelectObject(Guid? id)
    {
        if (SelectedObjectId == id) return;
        SelectedObjectId = id;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == id);
        if (sel != null)
        {
            ActiveColorIndex = sel.ColorIndex;
            _view.UpdateActiveColorIndex(ActiveColorIndex);
        }
        RefreshDesignView();
    }

    public void MoveObject(Guid objectId, float dx, float dy)
    {
        var obj = CurrentDesign.Objects.FirstOrDefault(o => o.Id == objectId);
        if (obj == null || obj.IsLocked) return;
        PushUndo();
        obj.Translate(dx, dy);
        RefreshDesignView();
    }

    public void ScaleObject(Guid objectId, PointMm anchor, float scaleX, float scaleY)
    {
        var obj = CurrentDesign.Objects.FirstOrDefault(o => o.Id == objectId);
        if (obj == null || obj.IsLocked) return;
        PushUndo();
        obj.ScaleAround(anchor, scaleX, scaleY);
        StitchGenerator.RegenerateObject(obj);
        RefreshDesignView();
        _view.SetStatusMessage($"Objeto '{obj.Name}' redimensionado ({obj.StitchCount:N0} pontos).");
    }

    public void UpdateObjectProperties(EmbroideryObject updated)
    {
        var idx = CurrentDesign.Objects.FindIndex(o => o.Id == updated.Id);
        if (idx < 0) return;
        PushUndo();
        StitchGenerator.RegenerateObject(updated);
        CurrentDesign.Objects[idx] = updated;
        RefreshDesignView();
        _view.SetStatusMessage($"Propriedades de '{updated.Name}' atualizadas ({updated.StitchCount:N0} pontos).");
    }

    public void SelectPaletteColor(int colorIndex)
    {
        ActiveColorIndex = colorIndex;
        _view.UpdateActiveColorIndex(colorIndex);
        if (SelectedObjectId.HasValue)
        {
            var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
            if (sel != null && !sel.IsLocked)
            {
                PushUndo();
                sel.ColorIndex = colorIndex;
                StitchGenerator.RegenerateObject(sel);
                RefreshDesignView();
            }
        }
    }

    public void DeleteSelectedObject()
    {
        if (!SelectedObjectId.HasValue) return;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
        if (sel == null || sel.IsLocked) return;
        PushUndo();
        CurrentDesign.Objects.Remove(sel);
        SelectedObjectId = CurrentDesign.Objects.FirstOrDefault()?.Id;
        StitchGenerator.RegenerateAll(CurrentDesign);
        RefreshDesignView();
        _view.SetStatusMessage($"Objeto '{sel.Name}' eliminado.");
    }

    public void DuplicateSelectedObject()
    {
        if (!SelectedObjectId.HasValue) return;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
        if (sel == null) return;
        PushUndo();
        var copy = sel.DeepClone(newId: true);
        copy.Name = $"{sel.Name} (Cópia)";
        copy.Translate(8f, -8f);
        copy.SequenceOrder = CurrentDesign.Objects.Count;
        StitchGenerator.RegenerateObject(copy);
        CurrentDesign.Objects.Add(copy);
        SelectedObjectId = copy.Id;
        RefreshDesignView();
    }

    public void MirrorSelected(bool horizontal)
    {
        if (!SelectedObjectId.HasValue) return;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
        if (sel == null || sel.IsLocked) return;
        PushUndo();
        var c = sel.GetBounds().Center;
        if (horizontal) sel.MirrorHorizontal(c.X);
        else sel.MirrorVertical(c.Y);
        StitchGenerator.RegenerateObject(sel);
        RefreshDesignView();
    }

    public void CreateSymmetryMirrorCopy()
    {
        if (!SelectedObjectId.HasValue) return;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
        if (sel == null) return;
        PushUndo();
        var copy = sel.DeepClone(newId: true);
        copy.Name = $"{sel.Name} [Simetria]";
        copy.MirrorHorizontal(0f); // Mirrors symmetrically across center axis X=0 (ideal for collars!)
        copy.SequenceOrder = CurrentDesign.Objects.Count;
        StitchGenerator.RegenerateObject(copy);
        CurrentDesign.Objects.Add(copy);
        SelectedObjectId = copy.Id;
        RefreshDesignView();
        _view.SetStatusMessage($"Cópia simétrica criada no eixo X=0 para '{sel.Name}'.");
    }

    public void MoveSelectedSequence(int delta)
    {
        if (!SelectedObjectId.HasValue) return;
        var ordered = CurrentDesign.Objects.OrderBy(o => o.SequenceOrder).ToList();
        int idx = ordered.FindIndex(o => o.Id == SelectedObjectId.Value);
        int target = idx + delta;
        if (idx < 0 || target < 0 || target >= ordered.Count) return;

        PushUndo();
        (ordered[idx], ordered[target]) = (ordered[target], ordered[idx]);
        for (int i = 0; i < ordered.Count; i++) ordered[i].SequenceOrder = i;
        CurrentDesign.Objects = ordered;
        RefreshDesignView();
    }

    public void ToggleSelectedVisibility()
    {
        if (!SelectedObjectId.HasValue) return;
        var sel = CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId.Value);
        if (sel == null) return;
        PushUndo();
        sel.IsVisible = !sel.IsVisible;
        RefreshDesignView();
    }

    public void OptimizeColors()
    {
        PushUndo();
        int before = CurrentDesign.ColorChanges;
        StitchGenerator.OptimizeColorSequence(CurrentDesign);
        StitchGenerator.RegenerateAll(CurrentDesign);
        int after = CurrentDesign.ColorChanges;
        RefreshDesignView();
        _view.ShowInfo("Sequência de Cores Otimizada", $"Trocas de cor otimizadas: {before} -> {after} trocas (menor tempo de máquina e menos saltos).");
    }

    public void Undo()
    {
        if (_undoStack.Count == 0) return;
        _redoStack.Push(CurrentDesign.DeepClone());
        CurrentDesign = _undoStack.Pop();
        StitchGenerator.RegenerateAll(CurrentDesign);
        RefreshDesignView();
        _view.SetStatusMessage("Ação anulada (Undo).");
    }

    public void Redo()
    {
        if (_redoStack.Count == 0) return;
        _undoStack.Push(CurrentDesign.DeepClone());
        CurrentDesign = _redoStack.Pop();
        StitchGenerator.RegenerateAll(CurrentDesign);
        RefreshDesignView();
        _view.SetStatusMessage("Ação refeita (Redo).");
    }

    private void PushUndo()
    {
        _undoStack.Push(CurrentDesign.DeepClone());
        _redoStack.Clear();
        if (_undoStack.Count > MaxHistory)
        {
            var items = _undoStack.Take(MaxHistory).Reverse().ToList();
            _undoStack.Clear();
            foreach (var it in items) _undoStack.Push(it);
        }
    }

    public void OpenDesignFromDb(long designId, bool silent = false)
    {
        var (meta, json) = _repo.GetDesignPayload(designId);
        if (meta == null || string.IsNullOrEmpty(json))
        {
            if (!silent) _view.ShowError("Não Encontrado", "O desenho selecionado não existe na base de dados.");
            return;
        }
        if (!silent) PushUndo();
        CurrentDesign = EmbroideryFileService.DeserializeFromRbdJson(json);
        CurrentDesign.DatabaseId = meta.DatabaseId;
        CurrentDesign.VersionNumber = meta.VersionNumber;
        SelectedObjectId = CurrentDesign.Objects.FirstOrDefault()?.Id;
        RefreshDesignView();
        _view.SetStatusMessage($"Carregado da BD SQLite: '{CurrentDesign.Name}' (v{CurrentDesign.VersionNumber}).");
    }

    private void DeleteDesignFromDb(long designId)
    {
        _repo.DeleteDesign(designId);
        RefreshCatalog();
        RefreshAuditLogs();
        _view.SetStatusMessage("Desenho removido do catálogo SQLite.");
    }

    private void RestoreRevision(long designId, int versionNumber)
    {
        var rev = _repo.GetDesignRevisions(designId).FirstOrDefault(r => r.VersionNumber == versionNumber);
        if (rev == null) return;
        PushUndo();
        CurrentDesign = EmbroideryFileService.DeserializeFromRbdJson(rev.PayloadJson);
        CurrentDesign.DatabaseId = designId;
        SelectedObjectId = CurrentDesign.Objects.FirstOrDefault()?.Id;
        RefreshDesignView();
        _view.ShowInfo("Revisão Restaurada", $"Versão v{versionNumber} restaurada no editor. Clique em 'Guardar BD' para gravar como nova versão.");
    }

    private void ImportFolderIntoCatalog(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;
        var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".rbd", ".dst", ".exp", ".pes", ".u01", ".u03", ".emb" };
        var files = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.TopDirectoryOnly)
            .Where(f => exts.Contains(Path.GetExtension(f)))
            .Take(200)
            .ToList();

        int ok = 0, skipped = 0;
        foreach (var file in files)
        {
            try
            {
                var d = EmbroideryFileService.LoadFile(file);
                d.Category = "Importados Biblioteca";
                string json = EmbroideryFileService.SerializeToRbdJson(d);
                byte[] thumb = TrueViewRenderer.RenderThumbnailPng(d, 240, 160);
                _repo.SaveDesign(d, json, thumb, $"Importação em lote de {Path.GetFileName(file)}");
                ok++;
            }
            catch
            {
                skipped++;
            }
        }

        _repo.AddAuditLog("Importação", "Biblioteca", $"{ok} ficheiros indexados de {folderPath} ({skipped} ignorados)");
        RefreshCatalog();
        RefreshAuditLogs();
        _view.ShowInfo("Importação Concluída", $"Indexados {ok} desenhos na base de dados SQLite.\nIgnorados/incompatíveis: {skipped}");
    }

    private void ImportWilcomThreadCharts(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;
        int totalColors = 0;
        int charts = 0;
        foreach (var tch in Directory.EnumerateFiles(folderPath, "*.tch", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var colors = TchChartImporter.ImportFromFile(tch);
                if (colors.Count > 0)
                {
                    _repo.UpsertThreads(colors);
                    totalColors += colors.Count;
                    charts++;
                }
            }
            catch { /* ignore non-standard files */ }
        }
        _repo.AddAuditLog("Linhas", "ImportarTCH", $"{charts} cartas ({totalColors} cores) importadas de {folderPath}");
        _view.BindThreads(_repo.GetThreads());
        RefreshAuditLogs();
        _view.ShowInfo("Cartas de Linhas Importadas", $"Foram importadas {charts} cartas .TCH ({totalColors} cores) para a base de dados SQLite.");
    }

    private void BatchGradeAndExport(List<string> sizes, string outputFolder, MachineFormat format, bool saveToDb, bool generateWorksheets)
    {
        try
        {
            Directory.CreateDirectory(outputFolder);
            string ext = format switch
            {
                MachineFormat.MelcoExp => ".exp",
                MachineFormat.BrotherPes => ".pes",
                MachineFormat.NativeRbd => ".rbd",
                _ => ".dst"
            };

            float baseScale = DesignTemplates.CollarSizeScales.TryGetValue(CurrentDesign.SizeLabel, out float bs) ? bs : 1.0f;
            int exported = 0;
            string? logoPath = FindLogoPath();

            foreach (var size in sizes)
            {
                float targetScale = DesignTemplates.CollarSizeScales.TryGetValue(size, out float ts) ? ts : 1.0f;
                float relativeFactor = targetScale / baseScale;
                var graded = DesignTemplates.GradeDesignToSize(CurrentDesign, size, relativeFactor);
                graded.MachineFormat = format;

                string safeName = string.Concat(graded.Name.Split(Path.GetInvalidFileNameChars()));
                string outFile = Path.Combine(outputFolder, safeName + ext);
                EmbroideryFileService.SaveFile(graded, outFile);

                if (generateWorksheets)
                {
                    string html = WorksheetGenerator.GenerateProductionHtml(graded, ActiveMachine, logoPath);
                    File.WriteAllText(Path.Combine(outputFolder, safeName + "_FichaTecnica.html"), html);
                }

                if (saveToDb)
                {
                    string json = EmbroideryFileService.SerializeToRbdJson(graded);
                    byte[] thumb = TrueViewRenderer.RenderThumbnailPng(graded, 280, 190);
                    _repo.SaveDesign(graded, json, thumb, $"Auto-Graduação em lote ({size})");
                }
                exported++;
            }

            _repo.AddAuditLog("Lote", "AutoGraduação", $"{exported} tamanhos exportados em {ext.ToUpperInvariant()} para {outputFolder}");
            RefreshCatalog();
            RefreshAuditLogs();
            _view.ShowInfo("Lote & Auto-Graduação Concluído", $"Gerados {exported} tamanhos ({string.Join(", ", sizes)}) em:\n{outputFolder}");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro no Processamento em Lote", ex.Message);
        }
    }

    private void SaveProductionOrder(ProductionOrder order)
    {
        try
        {
            if (order.StitchesPerPiece <= 0) order.StitchesPerPiece = CurrentDesign.TotalStitches;
            var est = CostAndTimeEstimator.Calculate(CurrentDesign, ActiveMachine, order.PricePerThousandStitches);
            order.EstimatedMinutesTotal = Math.Round(est.MachineMinutesPerPiece * Math.Max(1, order.Quantity), 1);
            _repo.SaveProductionOrder(order);
            RefreshProductionOrders();
            RefreshAuditLogs();
            _view.SetStatusMessage($"Encomenda {order.OrderNumber} guardada (€{order.TotalPrice:F2}).");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro ao Guardar Encomenda", ex.Message);
        }
    }

    private void UpdateOrderStatus(long orderId, OrderStatus status)
    {
        _repo.UpdateOrderStatus(orderId, status);
        RefreshProductionOrders();
        RefreshAuditLogs();
    }

    private void SaveMachineProfile(MachineProfile profile)
    {
        _repo.SaveMachineProfile(profile);
        ActiveMachine = _repo.GetDefaultMachineProfile();
        _view.BindMachineProfiles(_repo.GetMachineProfiles());
        RefreshDesignView();
        _view.ShowInfo("Perfil de Máquina", $"Perfil '{profile.Name}' guardado na base de dados SQLite.");
    }

    private void BackupDatabase(string destPath)
    {
        try
        {
            _repo.BackupDatabase(destPath);
            _repo.AddAuditLog("Sistema", "BackupSQLite", destPath);
            RefreshAuditLogs();
            _view.ShowInfo("Backup SQLite Concluído", $"Cópia de segurança íntegra criada em:\n{destPath}");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro no Backup", ex.Message);
        }
    }

    private void GenerateWorksheet(string htmlPath)
    {
        try
        {
            string html = WorksheetGenerator.GenerateProductionHtml(CurrentDesign, ActiveMachine, FindLogoPath());
            File.WriteAllText(htmlPath, html);
            _repo.AddAuditLog("Relatório", "FichaTécnica", htmlPath);
            RefreshAuditLogs();
            _view.SetStatusMessage($"Ficha técnica gerada: {htmlPath}");
        }
        catch (Exception ex)
        {
            _view.ShowError("Erro ao Gerar Ficha Técnica", ex.Message);
        }
    }

    public void RefreshAllViews()
    {
        RefreshDesignView();
        RefreshCatalog();
        RefreshProductionOrders();
        _view.BindThreads(_repo.GetThreads());
        _view.BindMachineProfiles(_repo.GetMachineProfiles());
        RefreshAuditLogs();
    }

    private void RefreshDesignView()
    {
        var est = CostAndTimeEstimator.Calculate(CurrentDesign, ActiveMachine);
        _view.BindDesign(CurrentDesign, SelectedObjectId, est, ActiveMachine);
        _view.BindSelectedObject(CurrentDesign.Objects.FirstOrDefault(o => o.Id == SelectedObjectId));
        _view.UpdateUndoRedoState(_undoStack.Count > 0, _redoStack.Count > 0);
        _view.UpdateActiveTool(ActiveTool);
        _view.UpdateActiveColorIndex(ActiveColorIndex);
    }

    private void RefreshCatalog(string? q = null, string? cat = null, string? sz = null)
        => _view.BindCatalog(_repo.SearchDesigns(q, cat, sz));

    private void RefreshProductionOrders()
        => _view.BindProductionOrders(_repo.GetProductionOrders());

    private void RefreshAuditLogs()
        => _view.BindAuditLogs(_repo.GetRecentAuditLogs(150));

    private static string? FindLogoPath()
    {
        string local = Path.Combine(AppContext.BaseDirectory, "assets", "logo.png");
        return File.Exists(local) ? local : null;
    }
}
