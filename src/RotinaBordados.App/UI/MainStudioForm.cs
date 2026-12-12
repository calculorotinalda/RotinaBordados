using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using RotinaBordados.App.MVP;
using RotinaBordados.App.Services;
using RotinaBordados.Domain;
using RotinaBordados.Engine;

namespace RotinaBordados.App.UI;

public sealed class MainStudioForm : Form, IStudioView
{
    private readonly string _databasePath;
    private EmbroideryDesign _currentDesign = new();
    private EmbroideryObject? _selectedObject;
    private bool _suppressPropertyEvents;
    private bool _suppressListEvents;
    private bool _suppressCatalogEvents;
    private readonly ToolTip _paletteToolTip = new();

    private SplitContainer _cadRightSplit = null!;
    private SplitContainer _catalogSplit = null!;
    private SplitContainer _batchSplit = null!;
    private SplitContainer _adminSplit = null!;

    // Top Navigation / Toolbar
    private MenuStrip _menuStrip = null!;
    private ToolStrip _toolStrip = null!;
    private ToolStripButton _btnUndo = null!;
    private ToolStripButton _btnRedo = null!;
    private ToolStripComboBox _cmbViewMode = null!;
    private ToolStripButton _btnGrid = null!;
    private ToolStripButton _btnHoop = null!;
    private ToolStripButton _btnConnectors = null!;
    private ToolStripButton _btnDarkCanvas = null!;

    // Main Module Tabs
    private TabControl _mainTabs = null!;

    // CAD Studio Controls
    private EmbroideryCanvasControl _canvas = null!;
    private readonly Dictionary<CanvasTool, Button> _toolButtons = new();
    private FlowLayoutPanel _palettePanel = null!;
    private ListView _colorObjectList = null!;
    private Label _lblObjectListSummary = null!;
    private TextBox _txtDesignName = null!;
    private ComboBox _cmbDesignSize = null!;
    private TextBox _txtDesignCustomer = null!;

    // Object Properties Inspector Controls
    private TextBox _txtObjName = null!;
    private ComboBox _cmbFillType = null!;
    private NumericUpDown _numSatinSpacing = null!;
    private CheckBox _chkAutoSpacing = null!;
    private NumericUpDown _numAutoSpacingPct = null!;
    private CheckBox _chkAutoSplit = null!;
    private NumericUpDown _numSplitMax = null!;
    private NumericUpDown _numSplitMin = null!;
    private NumericUpDown _numPullComp = null!;
    private NumericUpDown _numStitchAngle = null!;
    private NumericUpDown _numTatamiLen = null!;
    private NumericUpDown _numColumnWidth = null!;
    private ComboBox _cmbUnderlay = null!;
    private NumericUpDown _numUnderlayInset = null!;
    private CheckBox _chkAutoTrim = null!;
    private NumericUpDown _numTrimThresh = null!;
    private CheckBox _chkTieIn = null!;
    private CheckBox _chkTieOff = null!;
    private NumericUpDown _numRotation = null!;
    private TextBox _txtLettering = null!;
    private NumericUpDown _numLetterHeight = null!;
    private NumericUpDown _numArcRadius = null!;
    private Label _lblCostSummary = null!;

    // Stitch Player (Simulator)
    private System.Windows.Forms.Timer _simTimer = null!;
    private TrackBar _simTrack = null!;
    private Button _btnSimPlay = null!;
    private ComboBox _cmbSimSpeed = null!;
    private Label _lblSimInfo = null!;
    private bool _simPlaying;
    private int _simTotalStitches;

    // Catalog Controls
    private TextBox _txtCatalogSearch = null!;
    private ComboBox _cmbCatalogCat = null!;
    private DataGridView _gridCatalog = null!;
    private DataGridView _gridRevisions = null!;
    private PictureBox _picCatalogPreview = null!;
    private List<DesignSummaryDto> _catalogCache = new();

    // Production Orders Controls
    private DataGridView _gridOrders = null!;
    private Label _lblOrdersKpi = null!;
    private TextBox _txtOrdCustomer = null!;
    private TextBox _txtOrdGarment = null!;
    private TextBox _txtOrdSizes = null!;
    private NumericUpDown _numOrdQty = null!;
    private NumericUpDown _numOrdPricePerK = null!;
    private NumericUpDown _numOrdSetup = null!;
    private DateTimePicker _dtpOrdDue = null!;

    // Batch & USB + Threads Controls
    private CheckedListBox _chkBatchSizes = null!;
    private TextBox _txtBatchFolder = null!;
    private ComboBox _cmbBatchFormat = null!;
    private CheckBox _chkBatchSaveDb = null!;
    private CheckBox _chkBatchWorksheets = null!;
    private ComboBox _cmbUsbDrives = null!;
    private DataGridView _gridThreads = null!;

    // Machines & Audit Controls
    private DataGridView _gridMachines = null!;
    private DataGridView _gridAudit = null!;

    // Status Bar
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatusMsg = null!;
    private ToolStripStatusLabel _lblCursorCoords = null!;
    private ToolStripStatusLabel _lblStitchStats = null!;
    private ToolStripStatusLabel _lblZoom = null!;

    // IStudioView Events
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

    public MainStudioForm(string databasePath)
    {
        _databasePath = databasePath;
        InitializeFormWindow();
        BuildMenuAndToolbar();
        BuildMainModules();
        BuildStatusBar();
        InitializeSimulatorTimer();

        Load += (_, _) =>
        {
            ApplySafeSplitDistances();
            ViewLoaded?.Invoke(this, EventArgs.Empty);
            _canvas.ZoomToFit();
        };
        Shown += (_, _) => ApplySafeSplitDistances();
    }

    private void ApplySafeSplitDistances()
    {
        SafeSetSplit(_cadRightSplit, 270);
        SafeSetSplit(_catalogSplit, Math.Max(420, (int)(Width * 0.68)));
        SafeSetSplit(_batchSplit, 520);
        SafeSetSplit(_adminSplit, 280);
    }

    private static void SafeSetSplit(SplitContainer? sc, int desired)
    {
        if (sc == null || sc.IsDisposed) return;
        int total = sc.Orientation == Orientation.Horizontal ? sc.Height : sc.Width;
        int min = sc.Panel1MinSize;
        int max = total - sc.Panel2MinSize - sc.SplitterWidth;
        if (max > min)
            sc.SplitterDistance = Math.Clamp(desired, min, max);
    }

    private void InitializeFormWindow()
    {
        Text = "RotinaBordados Studio Pro — CAD de Bordados & Produção SQLite";
        Width = 1480;
        Height = 900;
        MinimumSize = new Size(1180, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = StudioTheme.BgDeep;
        ForeColor = StudioTheme.TextPrimary;
        Font = StudioTheme.FontBody;
        KeyPreview = true;

        string icoPath = Path.Combine(AppContext.BaseDirectory, "assets", "rotinabordados.ico");
        if (File.Exists(icoPath))
            Icon = new Icon(icoPath);

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Z) { UndoRequested?.Invoke(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.Y) { RedoRequested?.Invoke(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { TriggerSaveToDb(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.D) { DuplicateSelectedObjectRequested?.Invoke(this, EventArgs.Empty); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete && _mainTabs.SelectedIndex == 0 && ActiveControl is not TextBox && ActiveControl is not NumericUpDown)
            {
                DeleteSelectedObjectRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        };
    }

    private void BuildMenuAndToolbar()
    {
        var renderer = StudioTheme.CreateDarkRenderer();

        // Top Brand Header Strip + Menu
        var headerBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = StudioTheme.BgDeep,
            Padding = new Padding(10, 4, 10, 4)
        };

        var picLogo = new PictureBox
        {
            Size = new Size(36, 36),
            Location = new Point(10, 5),
            SizeMode = PictureBoxSizeMode.Zoom
        };
        string pngPath = Path.Combine(AppContext.BaseDirectory, "assets", "logo.png");
        if (File.Exists(pngPath))
            picLogo.Image = Image.FromFile(pngPath);

        var lblBrand = new Label
        {
            Text = "RotinaBordados",
            Font = StudioTheme.FontBrand,
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(52, 4)
        };
        var lblSub = new Label
        {
            Text = "STUDIO PRO  •  PREMIUM CAD + SQLITE + TRUEVIEW 3D",
            Font = new Font("Segoe UI", 7.3f, FontStyle.Bold),
            ForeColor = StudioTheme.GoldBright,
            AutoSize = true,
            Location = new Point(54, 26)
        };

        headerBar.Controls.AddRange(new Control[] { picLogo, lblBrand, lblSub });

        // Quick design metadata right side of header
        var metaFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 660,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 4, 0),
            BackColor = Color.Transparent
        };

        _txtDesignCustomer = CreateHeaderTextBox("Cliente", 145);
        _cmbDesignSize = new ComboBox
        {
            Width = 76,
            DropDownStyle = ComboBoxStyle.DropDown,
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.GoldBright,
            FlatStyle = FlatStyle.Flat,
            Font = StudioTheme.FontBold
        };
        _cmbDesignSize.Items.AddRange(new object[] { "12M", "2A", "4A", "5A-6A", "7A-8A", "10A", "12A", "S", "M", "L", "XL" });
        _cmbDesignSize.TextChanged += (_, _) => _currentDesign.SizeLabel = _cmbDesignSize.Text;

        _txtDesignName = CreateHeaderTextBox("Nome do Desenho", 180);
        _txtDesignName.TextChanged += (_, _) => _currentDesign.Name = _txtDesignName.Text;
        _txtDesignCustomer.TextChanged += (_, _) => _currentDesign.CustomerName = _txtDesignCustomer.Text;

        metaFlow.Controls.Add(_txtDesignCustomer);
        metaFlow.Controls.Add(new Label { Text = "Cliente:", ForeColor = StudioTheme.TextMuted, AutoSize = true, Padding = new Padding(8, 5, 2, 0) });
        metaFlow.Controls.Add(_cmbDesignSize);
        metaFlow.Controls.Add(new Label { Text = "Tam:", ForeColor = StudioTheme.TextMuted, AutoSize = true, Padding = new Padding(8, 5, 2, 0) });
        metaFlow.Controls.Add(_txtDesignName);
        metaFlow.Controls.Add(new Label { Text = "Desenho:", ForeColor = StudioTheme.TextMuted, AutoSize = true, Padding = new Padding(0, 5, 2, 0) });
        headerBar.Controls.Add(metaFlow);

        // MenuStrip (100% Portuguese!)
        _menuStrip = new MenuStrip
        {
            Renderer = renderer,
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.FontBody
        };

        var mFile = CreateMenu("Ficheiro");
        mFile.DropDownItems.Add("Novo Desenho em Branco", null, (_, _) => NewDesignRequested?.Invoke(this, EventArgs.Empty));
        var mTemplates = CreateMenu("Modelos de Gola Floral");
        foreach (var sz in DesignTemplates.CollarSizeScales.Keys)
        {
            string localSz = sz;
            mTemplates.DropDownItems.Add($"Gola Floral {localSz}", null, (_, _) => LoadCollarSampleRequested?.Invoke(this, localSz));
        }
        mFile.DropDownItems.Add(mTemplates);
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add("Abrir Ficheiro (.RBD, .DST, .PES, .EXP, .U01, .U03, .EMB)...", null, (_, _) => TriggerOpenFile());
        mFile.DropDownItems.Add("Guardar na Base de Dados SQLite (Ctrl+S)", null, (_, _) => TriggerSaveToDb());
        mFile.DropDownItems.Add("Exportar Ficheiro de Máquina (.DST / .PES / .EXP / .SVG / .PNG)...", null, (_, _) => TriggerExportFile());
        mFile.DropDownItems.Add("Exportar Diretamente para Pen USB...", null, (_, _) => TriggerExportToUsb());
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add("Gerar Ficha Técnica de Produção (HTML / Impressão)...", null, (_, _) => TriggerWorksheet());
        mFile.DropDownItems.Add("Backup da Base de Dados SQLite...", null, (_, _) => TriggerDbBackup());
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add("Sair", null, (_, _) => Close());

        var mEdit = CreateMenu("Editar");
        mEdit.DropDownItems.Add("Anular (Ctrl+Z)", null, (_, _) => UndoRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add("Refazer (Ctrl+Y)", null, (_, _) => RedoRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add(new ToolStripSeparator());
        mEdit.DropDownItems.Add("Duplicar Objeto (Ctrl+D)", null, (_, _) => DuplicateSelectedObjectRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add("Espelhar Horizontalmente", null, (_, _) => MirrorHorizontalRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add("Espelhar Verticalmente", null, (_, _) => MirrorVerticalRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add("Criar Simetria de Gola (Eixo X=0)", null, (_, _) => MirrorCollarSymmetryRequested?.Invoke(this, EventArgs.Empty));
        mEdit.DropDownItems.Add("Eliminar Objeto (Del)", null, (_, _) => DeleteSelectedObjectRequested?.Invoke(this, EventArgs.Empty));

        var mEmb = CreateMenu("Bordado");
        mEmb.DropDownItems.Add("Otimizar Sequência de Cores (Menos Trocas)", null, (_, _) => OptimizeColorsRequested?.Invoke(this, EventArgs.Empty));
        mEmb.DropDownItems.Add("Auto-Graduação de Tamanhos & Lote", null, (_, _) => _mainTabs.SelectedIndex = 3);
        mEmb.DropDownItems.Add("Importar Pasta Wilcom / Backup para Catálogo SQLite...", null, (_, _) => TriggerImportFolder());
        mEmb.DropDownItems.Add("Importar Cartas de Linhas Wilcom (.TCH)...", null, (_, _) => TriggerImportTch());

        var mHelp = CreateMenu("Ajuda");
        mHelp.DropDownItems.Add("Verificar Atualizações...", null, (_, _) => ShowUpdateDialog());
        mHelp.DropDownItems.Add(new ToolStripSeparator());
        mHelp.DropDownItems.Add("Sobre RotinaBordados Studio Pro", null, (_, _) => ShowAboutDialog());

        _menuStrip.Items.AddRange(new ToolStripItem[] { mFile, mEdit, mEmb, mHelp });
        StudioTheme.ApplyDarkMenuStyling(_menuStrip);

        // Primary Studio ToolStrip
        _toolStrip = new ToolStrip
        {
            Renderer = renderer,
            GripStyle = ToolStripGripStyle.Hidden,
            BackColor = StudioTheme.BgSurface,
            ForeColor = StudioTheme.TextPrimary,
            Padding = new Padding(6, 3, 6, 3),
            AutoSize = false,
            Height = 38
        };

        _toolStrip.Items.Add(MakeToolBtn("Novo", (_, _) => NewDesignRequested?.Invoke(this, EventArgs.Empty)));
        _toolStrip.Items.Add(MakeToolBtn("Abrir", (_, _) => TriggerOpenFile()));
        _toolStrip.Items.Add(MakeToolBtn("Guardar BD", (_, _) => TriggerSaveToDb(), highlight: true));
        _toolStrip.Items.Add(MakeToolBtn("Exportar .DST", (_, _) => TriggerExportFile()));
        _toolStrip.Items.Add(MakeToolBtn("Pen USB", (_, _) => TriggerExportToUsb()));
        _toolStrip.Items.Add(new ToolStripSeparator());

        _btnUndo = MakeToolBtn("↶ Anular", (_, _) => UndoRequested?.Invoke(this, EventArgs.Empty));
        _btnRedo = MakeToolBtn("↷ Refazer", (_, _) => RedoRequested?.Invoke(this, EventArgs.Empty));
        _toolStrip.Items.Add(_btnUndo);
        _toolStrip.Items.Add(_btnRedo);
        _toolStrip.Items.Add(new ToolStripSeparator());

        _toolStrip.Items.Add(new ToolStripLabel("Vista:") { ForeColor = StudioTheme.TextMuted });
        _cmbViewMode = new ToolStripComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 135,
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.TextPrimary
        };
        _cmbViewMode.Items.AddRange(new object[] { "TrueView 3D", "Pontos Normal", "Contornos Vetor", "Pontos de Agulha" });
        _cmbViewMode.SelectedIndex = 0;
        _cmbViewMode.SelectedIndexChanged += (_, _) =>
        {
            _canvas.RenderOptions.Mode = (ViewRenderMode)_cmbViewMode.SelectedIndex;
            _canvas.Invalidate();
        };
        _toolStrip.Items.Add(_cmbViewMode);

        _btnGrid = MakeToggleBtn("Grelha", true, c => { _canvas.RenderOptions.ShowGrid = c; _canvas.Invalidate(); });
        _btnHoop = MakeToggleBtn("Bastidor", true, c => { _canvas.RenderOptions.ShowHoop = c; _canvas.Invalidate(); });
        _btnConnectors = MakeToggleBtn("Saltos", false, c => { _canvas.RenderOptions.ShowConnectors = c; _canvas.Invalidate(); });
        _btnDarkCanvas = MakeToggleBtn("Fundo Escuro", false, c => { _canvas.RenderOptions.DarkCanvas = c; _canvas.Invalidate(); });
        _toolStrip.Items.AddRange(new ToolStripItem[] { _btnGrid, _btnHoop, _btnConnectors, _btnDarkCanvas });
        _toolStrip.Items.Add(new ToolStripSeparator());

        _toolStrip.Items.Add(MakeToolBtn("Zoom +", (_, _) => { _canvas.ZoomBy(1.25f); UpdateZoomLabel(); }));
        _toolStrip.Items.Add(MakeToolBtn("Zoom -", (_, _) => { _canvas.ZoomBy(0.8f); UpdateZoomLabel(); }));
        _toolStrip.Items.Add(MakeToolBtn("Ajustar", (_, _) => { _canvas.ZoomToFit(); UpdateZoomLabel(); }));
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(MakeToolBtn("Otimizar Cores", (_, _) => OptimizeColorsRequested?.Invoke(this, EventArgs.Empty)));
        _toolStrip.Items.Add(MakeToolBtn("Ficha Técnica", (_, _) => TriggerWorksheet(), highlight: true));

        // Add in reverse Dock=Top stacking order
        Controls.Add(_toolStrip);
        Controls.Add(_menuStrip);
        Controls.Add(headerBar);
        MainMenuStrip = _menuStrip;
    }

    private void BuildMainModules()
    {
        _mainTabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = StudioTheme.FontBold,
            Padding = new Point(14, 6)
        };

        var tabCad = new TabPage("  Estúdio CAD & Simulador  ") { BackColor = StudioTheme.BgDeep, ForeColor = StudioTheme.TextPrimary };
        var tabCatalog = new TabPage("  Catálogo SQLite & Wilcom  ") { BackColor = StudioTheme.BgDeep, ForeColor = StudioTheme.TextPrimary };
        var tabOrders = new TabPage("  Ordens de Produção & Custos  ") { BackColor = StudioTheme.BgDeep, ForeColor = StudioTheme.TextPrimary };
        var tabBatch = new TabPage("  Auto-Graduação, Lote & Linhas  ") { BackColor = StudioTheme.BgDeep, ForeColor = StudioTheme.TextPrimary };
        var tabAdmin = new TabPage("  Máquinas & Auditoria BD  ") { BackColor = StudioTheme.BgDeep, ForeColor = StudioTheme.TextPrimary };

        BuildCadTab(tabCad);
        BuildCatalogTab(tabCatalog);
        BuildOrdersTab(tabOrders);
        BuildBatchAndThreadsTab(tabBatch);
        BuildMachinesAndAuditTab(tabAdmin);

        _mainTabs.TabPages.AddRange(new[] { tabCad, tabCatalog, tabOrders, tabBatch, tabAdmin });
        Controls.Add(_mainTabs);
        _mainTabs.BringToFront();
    }

    private void BuildCadTab(TabPage tab)
    {
        // Left Digitizing Tool Panel
        var leftPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 152,
            BackColor = StudioTheme.BgSurface,
            Padding = new Padding(6)
        };

        var toolFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        toolFlow.Controls.Add(new Label { Text = "FERRAMENTAS", ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontSmall, AutoSize = true, Margin = new Padding(2, 4, 2, 6) });

        var tools = new (CanvasTool Tool, string Label)[]
        {
            (CanvasTool.Select, "↖ Selecionar"),
            (CanvasTool.Pan, "✋ Mover Vista"),
            (CanvasTool.RunLine, "〰 Ponto Corrido"),
            (CanvasTool.SatinColumn, "▤ Ponto Cheio"),
            (CanvasTool.TatamiPolygon, "▦ Ench. Tatami"),
            (CanvasTool.Rectangle, "▭ Retângulo"),
            (CanvasTool.Ellipse, "◯ Elipse"),
            (CanvasTool.CollarTemplate, "◠ Molde Gola"),
            (CanvasTool.FloralStamp, "✿ Ramo Floral"),
            (CanvasTool.Lettering, "A Letras / Texto"),
            (CanvasTool.Measure, "📏 Régua (mm)")
        };

        foreach (var (tool, lbl) in tools)
        {
            var btn = StudioTheme.CreateSecondaryButton(lbl, 134, 30);
            btn.TextAlign = ContentAlignment.MiddleLeft;
            btn.Padding = new Padding(6, 0, 0, 0);
            btn.Margin = new Padding(1, 2, 1, 2);
            var localTool = tool;
            btn.Click += (_, _) => ToolChanged?.Invoke(this, localTool);
            _toolButtons[tool] = btn;
            toolFlow.Controls.Add(btn);
        }

        toolFlow.Controls.Add(new Label { Text = "TRANSFORMAR", ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontSmall, AutoSize = true, Margin = new Padding(2, 12, 2, 6) });
        AddActionBtn(toolFlow, "⇄ Espelhar H", () => MirrorHorizontalRequested?.Invoke(this, EventArgs.Empty));
        AddActionBtn(toolFlow, "⇅ Espelhar V", () => MirrorVerticalRequested?.Invoke(this, EventArgs.Empty));
        AddActionBtn(toolFlow, "✦ Simetria Gola", () => MirrorCollarSymmetryRequested?.Invoke(this, EventArgs.Empty));
        AddActionBtn(toolFlow, "❏ Duplicar", () => DuplicateSelectedObjectRequested?.Invoke(this, EventArgs.Empty));
        AddActionBtn(toolFlow, "✕ Eliminar", () => DeleteSelectedObjectRequested?.Invoke(this, EventArgs.Empty));

        leftPanel.Controls.Add(toolFlow);

        // Right Docked Inspector (Color-Object List + Properties + Live Cost)
        _cadRightSplit = new SplitContainer
        {
            Dock = DockStyle.Right,
            Width = 370,
            Orientation = Orientation.Horizontal,
            BackColor = StudioTheme.BorderSubtle
        };
        var rightSplit = _cadRightSplit;

        // Top Right: Color-Object List (Wilcom style)
        var objListPanel = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(6) };
        var objHeader = new Panel { Dock = DockStyle.Top, Height = 28 };
        _lblObjectListSummary = new Label
        {
            Text = "Lista Cor-Objeto",
            Dock = DockStyle.Left,
            ForeColor = StudioTheme.GoldBright,
            Font = StudioTheme.FontBold,
            AutoSize = true,
            Padding = new Padding(0, 4, 0, 0)
        };
        var btnSeqUp = StudioTheme.CreateSecondaryButton("▲", 30, 24);
        var btnSeqDown = StudioTheme.CreateSecondaryButton("▼", 30, 24);
        var btnEye = StudioTheme.CreateSecondaryButton("👁", 34, 24);
        btnSeqUp.Dock = DockStyle.Right;
        btnSeqDown.Dock = DockStyle.Right;
        btnEye.Dock = DockStyle.Right;
        btnSeqUp.Click += (_, _) => MoveObjectSequenceDeltaRequested?.Invoke(this, -1);
        btnSeqDown.Click += (_, _) => MoveObjectSequenceDeltaRequested?.Invoke(this, +1);
        btnEye.Click += (_, _) => ToggleSelectedVisibilityRequested?.Invoke(this, EventArgs.Empty);
        objHeader.Controls.AddRange(new Control[] { _lblObjectListSummary, btnSeqUp, btnSeqDown, btnEye });

        _colorObjectList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = StudioTheme.FontSmall
        };
        _colorObjectList.Columns.Add("#", 32);
        _colorObjectList.Columns.Add("Cor", 46);
        _colorObjectList.Columns.Add("Objeto", 136);
        _colorObjectList.Columns.Add("Tipo", 66);
        _colorObjectList.Columns.Add("Pontos", 58, HorizontalAlignment.Right);
        _colorObjectList.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressListEvents) return;
            if (_colorObjectList.SelectedItems.Count > 0 && _colorObjectList.SelectedItems[0].Tag is Guid id)
                ObjectSelected?.Invoke(this, id);
        };

        objListPanel.Controls.Add(_colorObjectList);
        objListPanel.Controls.Add(objHeader);
        rightSplit.Panel1.Controls.Add(objListPanel);

        // Bottom Right: Tabbed Object Properties + Cost Card
        var propContainer = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(6) };
        var propTabs = new TabControl { Dock = DockStyle.Fill, Font = StudioTheme.FontSmall };

        var pFill = new TabPage("Enchimentos") { BackColor = StudioTheme.BgSurface, ForeColor = StudioTheme.TextPrimary, AutoScroll = true, Padding = new Padding(6) };
        var pUnderlay = new TabPage("Suporte / Conect.") { BackColor = StudioTheme.BgSurface, ForeColor = StudioTheme.TextPrimary, AutoScroll = true, Padding = new Padding(6) };
        var pText = new TabPage("Letras / Transf.") { BackColor = StudioTheme.BgSurface, ForeColor = StudioTheme.TextPrimary, AutoScroll = true, Padding = new Padding(6) };

        BuildFillPropertiesTab(pFill);
        BuildUnderlayPropertiesTab(pUnderlay);
        BuildTextAndTransformTab(pText);
        propTabs.TabPages.AddRange(new[] { pFill, pUnderlay, pText });

        var btnApplyProps = StudioTheme.CreatePrimaryButton("Aplicar Propriedades", 340, 30);
        btnApplyProps.Dock = DockStyle.Bottom;
        btnApplyProps.Click += (_, _) => PushSelectedObjectProperties();

        _lblCostSummary = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary,
            Font = StudioTheme.FontSmall,
            Padding = new Padding(8, 6, 8, 6),
            Text = "Resumo em tempo real..."
        };

        propContainer.Controls.Add(propTabs);
        propContainer.Controls.Add(btnApplyProps);
        propContainer.Controls.Add(_lblCostSummary);
        rightSplit.Panel2.Controls.Add(propContainer);

        // Center Area: Canvas + Simulator Bar + Thread Palette Strip
        var centerPanel = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgDeep };

        // Bottom Thread Palette (Colorway 1)
        _palettePanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            BackColor = StudioTheme.BgDeep,
            Padding = new Padding(8, 6, 8, 4),
            WrapContents = false,
            AutoScroll = true
        };

        // Stitch Player / Simulator Strip
        var simBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            BackColor = StudioTheme.BgSurface,
            Padding = new Padding(8, 6, 8, 4)
        };
        _btnSimPlay = StudioTheme.CreatePrimaryButton("▶ Simular", 95, 28);
        _btnSimPlay.Location = new Point(8, 7);
        _btnSimPlay.Click += (_, _) => ToggleSimulator();

        var btnSimStop = StudioTheme.CreateSecondaryButton("■ Parar", 74, 28);
        btnSimStop.Location = new Point(108, 7);
        btnSimStop.Click += (_, _) => StopSimulator();

        _cmbSimSpeed = new ComboBox
        {
            Location = new Point(188, 9),
            Width = 68,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        _cmbSimSpeed.Items.AddRange(new object[] { "1x", "5x", "15x", "40x", "100x" });
        _cmbSimSpeed.SelectedIndex = 2;

        _lblSimInfo = new Label
        {
            Text = "Simulador Pronto",
            ForeColor = StudioTheme.GoldBright,
            Font = StudioTheme.FontSmall,
            AutoSize = false,
            Width = 175,
            Height = 24,
            TextAlign = ContentAlignment.MiddleRight,
            Dock = DockStyle.Right
        };

        _simTrack = new TrackBar
        {
            Location = new Point(264, 5),
            Width = 420,
            Height = 32,
            TickStyle = TickStyle.None,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
        };
        _simTrack.Scroll += (_, _) =>
        {
            _canvas.RenderOptions.SimulatorMaxStitch = _simTrack.Value >= _simTrack.Maximum ? null : _simTrack.Value;
            _lblSimInfo.Text = $"Ponto {_simTrack.Value:N0} / {_simTotalStitches:N0}";
            _canvas.Invalidate();
        };

        simBar.Controls.AddRange(new Control[] { _btnSimPlay, btnSimStop, _cmbSimSpeed, _simTrack, _lblSimInfo });

        // Interactive Embroidery Canvas
        _canvas = new EmbroideryCanvasControl { Dock = DockStyle.Fill };
        _canvas.CursorMovedMm += (_, p) => _lblCursorCoords.Text = $"X: {p.X:F2} mm   Y: {p.Y:F2} mm";
        _canvas.ObjectClicked += (_, id) => ObjectSelected?.Invoke(this, id);
        _canvas.ObjectMoved += (_, m) => ObjectMoved?.Invoke(this, m);
        _canvas.ObjectScaled += (_, sc) => ObjectScaled?.Invoke(this, sc);
        _canvas.ObjectDigitized += (_, obj) => ObjectAdded?.Invoke(this, obj);
        _canvas.ObjectsBatchDigitized += (_, batch) => ObjectsBatchAdded?.Invoke(this, batch);
        _canvas.LetteringSpotClicked += (_, pt) => PromptAndCreateLettering(pt);
        _canvas.MeasurementUpdated += (_, msg) => _lblStatusMsg.Text = msg;

        centerPanel.Controls.Add(_canvas);
        centerPanel.Controls.Add(simBar);
        centerPanel.Controls.Add(_palettePanel);

        tab.Controls.Add(centerPanel);
        tab.Controls.Add(leftPanel);
        tab.Controls.Add(rightSplit);
    }

    private void BuildFillPropertiesTab(TabPage page)
    {
        var tbl = CreatePropTable();
        int r = 0;

        _txtObjName = CreateInputBox();
        AddPropRow(tbl, r++, "Nome Objeto:", _txtObjName);

        _cmbFillType = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.TextPrimary, FlatStyle = FlatStyle.Flat };
        _cmbFillType.Items.AddRange(new object[] { "Ponto Corrido (Run)", "Ponto Triplo", "Pesponto (Backstitch)", "Ponto Cheio (Satin)", "Enchimento Tatami", "Borda Satin" });
        AddPropRow(tbl, r++, "Tipo de Ponto:", _cmbFillType);

        _numSatinSpacing = CreateNum(0.18m, 2.50m, 0.38m, 2, 0.02m);
        AddPropRow(tbl, r++, "Espaçamento (mm):", _numSatinSpacing);

        _chkAutoSpacing = new CheckBox { Text = "Espaç. Automático (%)", ForeColor = StudioTheme.GoldBright, Checked = true, AutoSize = true };
        _numAutoSpacingPct = CreateNum(40m, 200m, 90m, 0, 5m);
        AddPropRow(tbl, r++, _chkAutoSpacing, _numAutoSpacingPct);

        _chkAutoSplit = new CheckBox { Text = "Divisão Automática", ForeColor = StudioTheme.TextPrimary, Checked = true, AutoSize = true };
        _numSplitMax = CreateNum(2.0m, 12.0m, 7.00m, 2, 0.5m);
        AddPropRow(tbl, r++, _chkAutoSplit, _numSplitMax);

        _numSplitMin = CreateNum(0.20m, 2.00m, 0.40m, 2, 0.05m);
        AddPropRow(tbl, r++, "Compr. Mín. (mm):", _numSplitMin);

        _numPullComp = CreateNum(0.00m, 1.50m, 0.20m, 2, 0.05m);
        AddPropRow(tbl, r++, "Comp. Repuxo (mm):", _numPullComp);

        _numStitchAngle = CreateNum(0m, 180m, 45m, 0, 5m);
        AddPropRow(tbl, r++, "Ângulo Ponto (°):", _numStitchAngle);

        _numTatamiLen = CreateNum(1.2m, 10.0m, 4.00m, 2, 0.2m);
        AddPropRow(tbl, r++, "Comp. Tatami / Run:", _numTatamiLen);

        _numColumnWidth = CreateNum(0.8m, 15.0m, 3.20m, 2, 0.2m);
        AddPropRow(tbl, r++, "Largura Coluna (mm):", _numColumnWidth);

        page.Controls.Add(tbl);
    }

    private void BuildUnderlayPropertiesTab(TabPage page)
    {
        var tbl = CreatePropTable();
        int r = 0;

        _cmbUnderlay = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.TextPrimary, FlatStyle = FlatStyle.Flat };
        _cmbUnderlay.Items.AddRange(new object[] { "Nenhum", "Corrido Central (Center Run)", "Corrido Borda (Edge Run)", "Ziguezague (Zigzag)", "Tatami Suporte" });
        AddPropRow(tbl, r++, "Ponto de Suporte:", _cmbUnderlay);

        _numUnderlayInset = CreateNum(0.1m, 3.0m, 0.60m, 2, 0.1m);
        AddPropRow(tbl, r++, "Recuo Suporte (mm):", _numUnderlayInset);

        _chkAutoTrim = new CheckBox { Text = "Corte Automático (Trim)", ForeColor = StudioTheme.TextPrimary, Checked = true, AutoSize = true };
        _numTrimThresh = CreateNum(1.0m, 15.0m, 3.00m, 2, 0.5m);
        AddPropRow(tbl, r++, _chkAutoTrim, _numTrimThresh);

        _chkTieIn = new CheckBox { Text = "Arremate Inicial (Tie-In)", ForeColor = StudioTheme.TextPrimary, Checked = true, AutoSize = true };
        _chkTieOff = new CheckBox { Text = "Arremate Final (Tie-Off)", ForeColor = StudioTheme.TextPrimary, Checked = true, AutoSize = true };
        AddPropRow(tbl, r++, _chkTieIn, _chkTieOff);

        page.Controls.Add(tbl);
    }

    private void BuildTextAndTransformTab(TabPage page)
    {
        var tbl = CreatePropTable();
        int r = 0;

        _numRotation = CreateNum(-360m, 360m, 0m, 0, 5m);
        AddPropRow(tbl, r++, "Rotação (°):", _numRotation);

        _txtLettering = CreateInputBox();
        AddPropRow(tbl, r++, "Texto / Monograma:", _txtLettering);

        _numLetterHeight = CreateNum(4m, 80m, 14m, 1, 1m);
        AddPropRow(tbl, r++, "Altura Letra (mm):", _numLetterHeight);

        _numArcRadius = CreateNum(-300m, 300m, 0m, 0, 10m);
        AddPropRow(tbl, r++, "Raio Arco (0=Reto):", _numArcRadius);

        page.Controls.Add(tbl);
    }

    private void BuildCatalogTab(TabPage tab)
    {
        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = StudioTheme.BgSurface,
            Padding = new Padding(10, 8, 10, 6)
        };

        _txtCatalogSearch = CreateHeaderTextBox("Pesquisar nome, código, cliente ou tags...", 260);
        _cmbCatalogCat = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.TextPrimary, FlatStyle = FlatStyle.Flat };
        _cmbCatalogCat.Items.AddRange(new object[] { "Todas", "Golas e Flores", "Importados Biblioteca", "Importados Wilcom (.EMB)", "Geral" });
        _cmbCatalogCat.SelectedIndex = 0;

        var btnSearch = StudioTheme.CreatePrimaryButton("Pesquisar", 100, 28);
        btnSearch.Click += (_, _) => CatalogSearchRequested?.Invoke(this, (_txtCatalogSearch.Text, _cmbCatalogCat.Text, "Todos"));

        var btnOpenDb = StudioTheme.CreatePrimaryButton("Abrir no Estúdio", 130, 28);
        btnOpenDb.Click += (_, _) =>
        {
            if (GetSelectedCatalogId() is long id)
            {
                OpenDesignFromDbRequested?.Invoke(this, id);
                _mainTabs.SelectedIndex = 0;
                _canvas.ZoomToFit();
            }
        };

        var btnImportWilcom = StudioTheme.CreateSecondaryButton("Importar Pasta Wilcom / USB", 185, 28);
        btnImportWilcom.Click += (_, _) => TriggerImportFolder();

        var btnDelDb = StudioTheme.CreateSecondaryButton("Eliminar", 90, 28);
        btnDelDb.Click += (_, _) =>
        {
            if (GetSelectedCatalogId() is long id && MessageBox.Show("Eliminar este desenho da base de dados SQLite?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                DeleteDesignFromDbRequested?.Invoke(this, id);
        };

        var btnBackup = StudioTheme.CreateSecondaryButton("Backup SQLite", 115, 28);
        btnBackup.Click += (_, _) => TriggerDbBackup();

        topBar.Controls.AddRange(new Control[] { _txtCatalogSearch, _cmbCatalogCat, btnSearch, btnOpenDb, btnImportWilcom, btnDelDb, btnBackup });

        _catalogSplit = new SplitContainer { Dock = DockStyle.Fill, BackColor = StudioTheme.BorderSubtle };
        var split = _catalogSplit;

        _gridCatalog = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridCatalog);
        _gridCatalog.SelectionChanged += (_, _) =>
        {
            if (_suppressCatalogEvents) return;
            if (GetSelectedCatalogId() is long id)
            {
                ViewRevisionsRequested?.Invoke(this, id);
                var dto = _catalogCache.FirstOrDefault(x => x.Id == id);
                if (dto?.ThumbnailPng != null)
                {
                    using var ms = new MemoryStream(dto.ThumbnailPng);
                    _picCatalogPreview.Image = Image.FromStream(ms);
                }
                else _picCatalogPreview.Image = null;
            }
        };
        _gridCatalog.CellDoubleClick += (_, _) =>
        {
            if (GetSelectedCatalogId() is long id)
            {
                OpenDesignFromDbRequested?.Invoke(this, id);
                _mainTabs.SelectedIndex = 0;
                _canvas.ZoomToFit();
            }
        };
        split.Panel1.Controls.Add(_gridCatalog);

        // Right preview + revision history
        var rightPanel = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(8) };
        _picCatalogPreview = new PictureBox { Dock = DockStyle.Top, Height = 210, BackColor = Color.White, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
        var lblRev = new Label { Text = "HISTÓRICO DE REVISÕES (TIME-TRAVEL SQLITE)", Dock = DockStyle.Top, Height = 28, ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontBold, TextAlign = ContentAlignment.BottomLeft };
        _gridRevisions = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridRevisions);

        var btnRestoreRev = StudioTheme.CreatePrimaryButton("Restaurar Versão Selecionada", 220, 30);
        btnRestoreRev.Dock = DockStyle.Bottom;
        btnRestoreRev.Click += (_, _) =>
        {
            if (GetSelectedCatalogId() is long did && _gridRevisions.CurrentRow?.DataBoundItem is DesignRevision rev)
            {
                RestoreRevisionRequested?.Invoke(this, (did, rev.VersionNumber));
                _mainTabs.SelectedIndex = 0;
            }
        };

        rightPanel.Controls.Add(_gridRevisions);
        rightPanel.Controls.Add(lblRev);
        rightPanel.Controls.Add(_picCatalogPreview);
        rightPanel.Controls.Add(btnRestoreRev);
        split.Panel2.Controls.Add(rightPanel);

        tab.Controls.Add(split);
        tab.Controls.Add(topBar);
    }

    private void BuildOrdersTab(TabPage tab)
    {
        _lblOrdersKpi = new Label
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = StudioTheme.BgSurface,
            ForeColor = StudioTheme.GoldBright,
            Font = StudioTheme.FontHeading,
            Padding = new Padding(14, 10, 14, 8),
            Text = "Ordens de Produção"
        };

        var formPanel = new Panel { Dock = DockStyle.Left, Width = 340, BackColor = StudioTheme.BgSurface, Padding = new Padding(12) };
        var tbl = CreatePropTable();
        int r = 0;
        _txtOrdCustomer = CreateInputBox("Atelier Adília");
        _txtOrdGarment = CreateInputBox("Gola Redonda Infantil");
        _txtOrdSizes = CreateInputBox("2A (10), 4A (10), 6A (10)");
        _numOrdQty = CreateNum(1, 10000, 20, 0, 5);
        _numOrdPricePerK = CreateNum(0.10m, 50m, 0.45m, 2, 0.05m);
        _numOrdSetup = CreateNum(0m, 500m, 5.00m, 2, 1m);
        _dtpOrdDue = new DateTimePicker { Dock = DockStyle.Fill, Value = DateTime.Today.AddDays(5), Format = DateTimePickerFormat.Short };

        AddPropRow(tbl, r++, "Cliente:", _txtOrdCustomer);
        AddPropRow(tbl, r++, "Peça / Descrição:", _txtOrdGarment);
        AddPropRow(tbl, r++, "Tamanhos:", _txtOrdSizes);
        AddPropRow(tbl, r++, "Quantidade:", _numOrdQty);
        AddPropRow(tbl, r++, "Preço / 1000 pts (€):", _numOrdPricePerK);
        AddPropRow(tbl, r++, "Taxa Bastidor (€):", _numOrdSetup);
        AddPropRow(tbl, r++, "Data Entrega:", _dtpOrdDue);

        var btnCreateOrd = StudioTheme.CreatePrimaryButton("Criar Encomenda (Desenho Atual)", 310, 34);
        btnCreateOrd.Dock = DockStyle.Bottom;
        btnCreateOrd.Click += (_, _) =>
        {
            var ord = new ProductionOrder
            {
                OrderNumber = $"ORD-{DateTime.Now:yyyyMMdd-HHmmss}",
                DesignId = _currentDesign.DatabaseId > 0 ? _currentDesign.DatabaseId : null,
                DesignName = _currentDesign.Name,
                CustomerName = string.IsNullOrWhiteSpace(_txtOrdCustomer.Text) ? "Cliente" : _txtOrdCustomer.Text,
                GarmentDescription = _txtOrdGarment.Text,
                SizeBreakdown = _txtOrdSizes.Text,
                Quantity = (int)_numOrdQty.Value,
                StitchesPerPiece = _currentDesign.TotalStitches,
                PricePerThousandStitches = _numOrdPricePerK.Value,
                SetupFee = _numOrdSetup.Value,
                DueDate = _dtpOrdDue.Value,
                Status = OrderStatus.Pendente
            };
            SaveProductionOrderRequested?.Invoke(this, ord);
        };

        var lblNewOrd = new Label { Text = "NOVA ORDEM DE PRODUÇÃO", Dock = DockStyle.Top, Height = 28, ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontBold };
        formPanel.Controls.Add(tbl);
        formPanel.Controls.Add(lblNewOrd);
        formPanel.Controls.Add(btnCreateOrd);

        var rightOrders = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var ordActions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = StudioTheme.BgDeep };
        foreach (OrderStatus st in Enum.GetValues<OrderStatus>())
        {
            var localSt = st;
            var b = StudioTheme.CreateSecondaryButton($"Marcar: {localSt}", 135, 28);
            b.Click += (_, _) =>
            {
                if (_gridOrders.CurrentRow?.DataBoundItem is ProductionOrder o)
                    UpdateOrderStatusRequested?.Invoke(this, (o.Id, localSt));
            };
            ordActions.Controls.Add(b);
        }
        var btnDelOrd = StudioTheme.CreateSecondaryButton("Eliminar", 90, 28);
        btnDelOrd.Click += (_, _) =>
        {
            if (_gridOrders.CurrentRow?.DataBoundItem is ProductionOrder o)
                DeleteProductionOrderRequested?.Invoke(this, o.Id);
        };
        ordActions.Controls.Add(btnDelOrd);

        _gridOrders = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridOrders);
        rightOrders.Controls.Add(_gridOrders);
        rightOrders.Controls.Add(ordActions);

        tab.Controls.Add(rightOrders);
        tab.Controls.Add(formPanel);
        tab.Controls.Add(_lblOrdersKpi);
    }

    private void BuildBatchAndThreadsTab(TabPage tab)
    {
        _batchSplit = new SplitContainer { Dock = DockStyle.Fill, BackColor = StudioTheme.BorderSubtle };
        var split = _batchSplit;

        // Left: Auto-Grader & Batch Export to Folder / USB Pen
        var left = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(14) };
        var lbl1 = new Label { Text = "AUTO-GRADUAÇÃO DE TAMANHOS & EXPORTAÇÃO EM LOTE (USB)", Dock = DockStyle.Top, Height = 30, ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontHeading };
        var lblDesc = new Label
        {
            Text = "Gera automaticamente todos os tamanhos do desenho atual (recalculando a densidade de pontos Satin/Tatami para manter a qualidade perfeita) e exporta para pasta ou Pen USB.",
            Dock = DockStyle.Top,
            Height = 42,
            ForeColor = StudioTheme.TextMuted
        };

        _chkBatchSizes = new CheckedListBox
        {
            Dock = DockStyle.Top,
            Height = 165,
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            CheckOnClick = true
        };
        foreach (var sz in DesignTemplates.CollarSizeScales.Keys)
            _chkBatchSizes.Items.Add(sz, sz is "2A" or "4A" or "5A-6A" or "7A-8A");

        var optPanel = new Panel { Dock = DockStyle.Top, Height = 210, Padding = new Padding(0, 10, 0, 0) };
        var tbl = CreatePropTable();
        int r = 0;

        _cmbBatchFormat = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.TextPrimary, FlatStyle = FlatStyle.Flat };
        _cmbBatchFormat.Items.AddRange(new object[] { "Tajima (.DST)", "Brother (.PES)", "Melco (.EXP)", "RotinaBordados (.RBD)" });
        _cmbBatchFormat.SelectedIndex = 0;
        AddPropRow(tbl, r++, "Formato Saída:", _cmbBatchFormat);

        _cmbUsbDrives = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.EmeraldAccent, FlatStyle = FlatStyle.Flat };
        RefreshUsbDrives();
        _cmbUsbDrives.SelectedIndexChanged += (_, _) =>
        {
            if (_cmbUsbDrives.SelectedItem is string drv && drv.Contains(":\\"))
                _txtBatchFolder.Text = Path.Combine(drv[..3], "RotinaBordados_Export");
        };
        AddPropRow(tbl, r++, "Detetar Pen USB:", _cmbUsbDrives);

        _txtBatchFolder = CreateInputBox(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "RotinaBordados_Lote"));
        AddPropRow(tbl, r++, "Pasta Destino:", _txtBatchFolder);

        _chkBatchSaveDb = new CheckBox { Text = "Registar cada tamanho na BD SQLite", Checked = true, ForeColor = StudioTheme.TextPrimary, AutoSize = true };
        _chkBatchWorksheets = new CheckBox { Text = "Gerar Ficha Técnica HTML por tamanho", Checked = true, ForeColor = StudioTheme.TextPrimary, AutoSize = true };
        AddPropRow(tbl, r++, _chkBatchSaveDb, _chkBatchWorksheets);

        optPanel.Controls.Add(tbl);

        var btnRunBatch = StudioTheme.CreatePrimaryButton("▶ Executar Auto-Graduação & Exportar Lote", 380, 38);
        btnRunBatch.Dock = DockStyle.Top;
        btnRunBatch.Click += (_, _) =>
        {
            var sizes = _chkBatchSizes.CheckedItems.Cast<string>().ToList();
            if (sizes.Count == 0) { ShowError("Seleção Vazia", "Selecione pelo menos um tamanho."); return; }
            var fmt = _cmbBatchFormat.SelectedIndex switch
            {
                1 => MachineFormat.BrotherPes,
                2 => MachineFormat.MelcoExp,
                3 => MachineFormat.NativeRbd,
                _ => MachineFormat.TajimaDst
            };
            BatchGradeAndExportRequested?.Invoke(this, (sizes, _txtBatchFolder.Text, fmt, _chkBatchSaveDb.Checked, _chkBatchWorksheets.Checked));
        };

        left.Controls.Add(btnRunBatch);
        left.Controls.Add(optPanel);
        left.Controls.Add(_chkBatchSizes);
        left.Controls.Add(lblDesc);
        left.Controls.Add(lbl1);
        split.Panel1.Controls.Add(left);

        // Right: Thread Charts & Stock Manager (SQLite)
        var right = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(12) };
        var tHeader = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38 };
        var lblT = new Label { Text = "INVENTÁRIO DE LINHAS (SQLITE)", ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontHeading, AutoSize = true, Padding = new Padding(0, 6, 12, 0) };
        var btnImpTch = StudioTheme.CreatePrimaryButton("Importar Cartas Wilcom (.TCH)", 210, 28);
        btnImpTch.Click += (_, _) => TriggerImportTch();
        var btnPlusStock = StudioTheme.CreateSecondaryButton("+1 Bobina", 90, 28);
        btnPlusStock.Click += (_, _) => AdjustSelectedThreadStock(+1);
        var btnMinusStock = StudioTheme.CreateSecondaryButton("-1 Bobina", 90, 28);
        btnMinusStock.Click += (_, _) => AdjustSelectedThreadStock(-1);
        tHeader.Controls.AddRange(new Control[] { lblT, btnImpTch, btnPlusStock, btnMinusStock });

        _gridThreads = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridThreads);
        right.Controls.Add(_gridThreads);
        right.Controls.Add(tHeader);
        split.Panel2.Controls.Add(right);

        tab.Controls.Add(split);
    }

    private void BuildMachinesAndAuditTab(TabPage tab)
    {
        _adminSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, BackColor = StudioTheme.BorderSubtle };
        var split = _adminSplit;

        var topPanel = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(12) };
        var mBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38 };
        mBar.Controls.Add(new Label { Text = "PERFIS DE MÁQUINAS DE BORDAR", ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontHeading, AutoSize = true, Padding = new Padding(0, 6, 14, 0) });
        var btnSetDef = StudioTheme.CreatePrimaryButton("Definir Máquina Padrão", 175, 28);
        btnSetDef.Click += (_, _) =>
        {
            if (_gridMachines.CurrentRow?.DataBoundItem is MachineProfile mp)
            {
                mp.IsDefault = true;
                SaveMachineProfileRequested?.Invoke(this, mp);
            }
        };
        var btnOpenDbDir = StudioTheme.CreateSecondaryButton("Abrir Pasta Base de Dados SQLite", 215, 28);
        btnOpenDbDir.Click += (_, _) => Process.Start("explorer.exe", $"/select,\"{_databasePath}\"");
        mBar.Controls.AddRange(new Control[] { btnSetDef, btnOpenDbDir });

        _gridMachines = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridMachines);
        topPanel.Controls.Add(_gridMachines);
        topPanel.Controls.Add(mBar);
        split.Panel1.Controls.Add(topPanel);

        var botPanel = new Panel { Dock = DockStyle.Fill, BackColor = StudioTheme.BgSurface, Padding = new Padding(12) };
        var lblAudit = new Label { Text = $"REGISTO DE AUDITORIA BACKEND (SQLITE: {_databasePath})", Dock = DockStyle.Top, Height = 28, ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontBold };
        _gridAudit = new DataGridView { Dock = DockStyle.Fill };
        StudioTheme.StyleDataGrid(_gridAudit);
        botPanel.Controls.Add(_gridAudit);
        botPanel.Controls.Add(lblAudit);
        split.Panel2.Controls.Add(botPanel);

        tab.Controls.Add(split);
    }

    private void BuildStatusBar()
    {
        _statusStrip = new StatusStrip
        {
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary,
            SizingGrip = true
        };
        _lblStatusMsg = new ToolStripStatusLabel("Pronto") { Spring = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = StudioTheme.TextPrimary };
        _lblCursorCoords = new ToolStripStatusLabel("X: 0.00 mm   Y: 0.00 mm") { ForeColor = StudioTheme.GoldBright, BorderSides = ToolStripStatusLabelBorderSides.Left };
        _lblStitchStats = new ToolStripStatusLabel("0 pontos") { ForeColor = StudioTheme.EmeraldAccent, BorderSides = ToolStripStatusLabelBorderSides.Left };
        _lblZoom = new ToolStripStatusLabel("100%") { ForeColor = StudioTheme.TextMuted, BorderSides = ToolStripStatusLabelBorderSides.Left };
        _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatusMsg, _lblCursorCoords, _lblStitchStats, _lblZoom });
        Controls.Add(_statusStrip);
    }

    private void InitializeSimulatorTimer()
    {
        _simTimer = new System.Windows.Forms.Timer { Interval = 35 };
        _simTimer.Tick += (_, _) =>
        {
            int step = _cmbSimSpeed.SelectedIndex switch { 0 => 4, 1 => 20, 2 => 65, 3 => 160, _ => 420 };
            int next = Math.Min(_simTrack.Maximum, _simTrack.Value + step);
            _simTrack.Value = next;
            _canvas.RenderOptions.SimulatorMaxStitch = next >= _simTrack.Maximum ? null : next;
            _lblSimInfo.Text = $"Ponto {next:N0} / {_simTotalStitches:N0}";
            _canvas.Invalidate();
            if (next >= _simTrack.Maximum)
                StopSimulator(resetToFull: true);
        };
    }

    private void ToggleSimulator()
    {
        if (_simPlaying)
        {
            _simPlaying = false;
            _simTimer.Stop();
            _btnSimPlay.Text = "▶ Simular";
        }
        else
        {
            if (_simTrack.Value >= _simTrack.Maximum || _simTrack.Value == 0)
                _simTrack.Value = 1;
            _simPlaying = true;
            _btnSimPlay.Text = "❚❚ Pausa";
            _simTimer.Start();
        }
    }

    private void StopSimulator(bool resetToFull = true)
    {
        _simPlaying = false;
        _simTimer.Stop();
        _btnSimPlay.Text = "▶ Simular";
        _simTrack.Value = resetToFull ? _simTrack.Maximum : 0;
        _canvas.RenderOptions.SimulatorMaxStitch = null;
        _lblSimInfo.Text = $"Completo ({_simTotalStitches:N0} pts)";
        _canvas.Invalidate();
    }

    // ==================== IStudioView Implementations ====================

    public void BindDesign(EmbroideryDesign design, Guid? selectedObjectId, CostEstimate estimate, MachineProfile activeMachine)
    {
        _currentDesign = design;
        _canvas.SetDesign(design, selectedObjectId);

        if (_txtDesignName.Text != design.Name) _txtDesignName.Text = design.Name;
        if (_cmbDesignSize.Text != design.SizeLabel) _cmbDesignSize.Text = design.SizeLabel;
        if (_txtDesignCustomer.Text != design.CustomerName) _txtDesignCustomer.Text = design.CustomerName;

        // Bind Color-Object List (guarded to prevent SelectedIndexChanged recursion!)
        _suppressListEvents = true;
        try
        {
            _colorObjectList.BeginUpdate();
            _colorObjectList.Items.Clear();
            int idx = 1;
            foreach (var obj in design.Objects.OrderBy(o => o.SequenceOrder))
            {
                var tc = design.GetThreadColor(obj.ColorIndex);
                var item = new ListViewItem(idx++.ToString()) { Tag = obj.Id };
                item.SubItems.Add(tc.Code);
                item.SubItems.Add((obj.IsVisible ? "" : "[Oculto] ") + obj.Name);
                item.SubItems.Add(obj.FillType.ToString());
                item.SubItems.Add(obj.StitchCount.ToString("N0"));
                item.UseItemStyleForSubItems = false;
                item.SubItems[1].BackColor = Color.FromArgb(tc.R, tc.G, tc.B);
                item.SubItems[1].ForeColor = (tc.R * 0.299 + tc.G * 0.587 + tc.B * 0.114) > 140 ? Color.Black : Color.White;
                _colorObjectList.Items.Add(item);
                if (obj.Id == selectedObjectId) item.Selected = true;
            }
            _colorObjectList.EndUpdate();
        }
        finally
        {
            _suppressListEvents = false;
        }
        _lblObjectListSummary.Text = $"Cor-Objeto ({design.ActiveColorCount} cores • {design.Objects.Count} obj • {design.TotalStitches:N0} pts)";

        // Bind Palette Strip
        _palettePanel.Controls.Clear();
        _palettePanel.Controls.Add(new Label { Text = "Colorway 1:", ForeColor = StudioTheme.GoldBright, Font = StudioTheme.FontSmall, AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        for (int i = 0; i < design.Palette.Count; i++)
        {
            int cIdx = i;
            var tc = design.Palette[i];
            var sw = new Button
            {
                Width = 28,
                Height = 24,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(tc.R, tc.G, tc.B),
                ForeColor = (tc.R * 0.299 + tc.G * 0.587 + tc.B * 0.114) > 140 ? Color.Black : Color.White,
                Text = (i + 1).ToString(),
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                Margin = new Padding(2, 1, 2, 1),
                Tag = cIdx
            };
            sw.FlatAppearance.BorderColor = StudioTheme.BorderSubtle;
            sw.FlatAppearance.BorderSize = 1;
            _paletteToolTip.SetToolTip(sw, $"{tc.Name} ({tc.Brand} #{tc.Code})");
            sw.Click += (_, _) => PaletteColorSelected?.Invoke(this, cIdx);
            _palettePanel.Controls.Add(sw);
        }

        // Simulator bounds
        var compiled = StitchGenerator.CompileDesign(design);
        _simTotalStitches = Math.Max(1, compiled.Count);
        _simTrack.Minimum = 0;
        _simTrack.Maximum = _simTotalStitches;
        if (!_simPlaying)
        {
            _simTrack.Value = _simTotalStitches;
            _lblSimInfo.Text = $"{estimate.TotalStitches:N0} pts • {estimate.MachineMinutesPerPiece:F1} min";
        }

        // Live Cost & Dimensions Summary
        var b = design.GetBounds();
        _lblCostSummary.Text =
            $"Dimensões: {b.Width:F1} × {b.Height:F1} mm   |   Trocas: {estimate.ColorChangeCount}   |   Cortes: {estimate.TrimCount}\n" +
            $"Linha Sup.: {estimate.UpperThreadMeters:F1} m  (Bobina: {estimate.BobbinThreadMeters:F1} m)   |   Tempo ({activeMachine.SpeedSpm} SPM): {estimate.MachineMinutesPerPiece:F1} min\n" +
            $"Custo Linha: €{estimate.ThreadCostPerPiece:F2}   |   Preço Sugerido: €{estimate.SuggestedUnitPrice:F2} / peça";

        _lblStitchStats.Text = $"{estimate.TotalStitches:N0} pts  |  {b.Width:F1}×{b.Height:F1} mm  |  {design.MachineFormat}";
        UpdateZoomLabel();
    }

    public void BindSelectedObject(EmbroideryObject? obj)
    {
        _selectedObject = obj;
        _suppressPropertyEvents = true;
        try
        {
            if (obj == null)
            {
                _txtObjName.Text = "(Nenhum objeto selecionado)";
                return;
            }
            _txtObjName.Text = obj.Name;
            _cmbFillType.SelectedIndex = Math.Clamp((int)obj.FillType, 0, _cmbFillType.Items.Count - 1);
            _numSatinSpacing.Value = ClampDec(obj.Satin.SpacingMm, _numSatinSpacing);
            _chkAutoSpacing.Checked = obj.Satin.AutoSpacing;
            _numAutoSpacingPct.Value = ClampDec(obj.Satin.AutoSpacingPercent, _numAutoSpacingPct);
            _chkAutoSplit.Checked = obj.Satin.AutoSplit;
            _numSplitMax.Value = ClampDec(obj.Satin.AutoSplitLengthMm, _numSplitMax);
            _numSplitMin.Value = ClampDec(obj.Satin.AutoSplitMinMm, _numSplitMin);
            _numPullComp.Value = ClampDec(obj.FillType == StitchFillType.Tatami ? obj.Tatami.PullCompensationMm : obj.Satin.PullCompensationMm, _numPullComp);
            _numStitchAngle.Value = ClampDec(obj.FillType == StitchFillType.Tatami ? obj.Tatami.StitchAngleDeg : obj.Satin.StitchAngleDeg, _numStitchAngle);
            _numTatamiLen.Value = ClampDec(obj.FillType == StitchFillType.Tatami ? obj.Tatami.StitchLengthMm : obj.Run.StitchLengthMm, _numTatamiLen);
            _numColumnWidth.Value = ClampDec(obj.Satin.ColumnWidthMm, _numColumnWidth);
            _cmbUnderlay.SelectedIndex = Math.Clamp((int)obj.Underlay.Type, 0, _cmbUnderlay.Items.Count - 1);
            _numUnderlayInset.Value = ClampDec(obj.Underlay.InsetMm, _numUnderlayInset);
            _chkAutoTrim.Checked = obj.Connectors.AutoTrim;
            _numTrimThresh.Value = ClampDec(obj.Connectors.TrimThresholdMm, _numTrimThresh);
            _chkTieIn.Checked = obj.Connectors.TieIn;
            _chkTieOff.Checked = obj.Connectors.TieOff;
            _numRotation.Value = ClampDec(obj.RotationDeg, _numRotation);
            _txtLettering.Text = obj.TextContent;
            _numLetterHeight.Value = ClampDec(obj.LetterHeightMm, _numLetterHeight);
            _numArcRadius.Value = ClampDec(obj.ArcRadiusMm, _numArcRadius);
        }
        finally
        {
            _suppressPropertyEvents = false;
        }
    }

    private void PushSelectedObjectProperties()
    {
        if (_suppressPropertyEvents || _selectedObject == null) return;
        var clone = _selectedObject.DeepClone();
        clone.Name = _txtObjName.Text;
        clone.FillType = (StitchFillType)Math.Max(0, _cmbFillType.SelectedIndex);
        clone.Satin.SpacingMm = (float)_numSatinSpacing.Value;
        clone.Satin.AutoSpacing = _chkAutoSpacing.Checked;
        clone.Satin.AutoSpacingPercent = (float)_numAutoSpacingPct.Value;
        clone.Satin.AutoSplit = _chkAutoSplit.Checked;
        clone.Satin.AutoSplitLengthMm = (float)_numSplitMax.Value;
        clone.Satin.AutoSplitMinMm = (float)_numSplitMin.Value;
        clone.Satin.PullCompensationMm = (float)_numPullComp.Value;
        clone.Satin.StitchAngleDeg = (float)_numStitchAngle.Value;
        clone.Satin.ColumnWidthMm = (float)_numColumnWidth.Value;
        clone.Tatami.SpacingMm = (float)_numSatinSpacing.Value;
        clone.Tatami.StitchLengthMm = (float)_numTatamiLen.Value;
        clone.Tatami.StitchAngleDeg = (float)_numStitchAngle.Value;
        clone.Tatami.PullCompensationMm = (float)_numPullComp.Value;
        clone.Run.StitchLengthMm = (float)_numTatamiLen.Value;
        clone.Underlay.Type = (UnderlayType)Math.Max(0, _cmbUnderlay.SelectedIndex);
        clone.Underlay.InsetMm = (float)_numUnderlayInset.Value;
        clone.Connectors.AutoTrim = _chkAutoTrim.Checked;
        clone.Connectors.TrimThresholdMm = (float)_numTrimThresh.Value;
        clone.Connectors.TieIn = _chkTieIn.Checked;
        clone.Connectors.TieOff = _chkTieOff.Checked;
        clone.RotationDeg = (float)_numRotation.Value;
        clone.TextContent = _txtLettering.Text;
        clone.LetterHeightMm = (float)_numLetterHeight.Value;
        clone.ArcRadiusMm = (float)_numArcRadius.Value;

        ObjectPropertiesUpdated?.Invoke(this, clone);
    }

    public void UpdateUndoRedoState(bool canUndo, bool canRedo)
    {
        _btnUndo.Enabled = canUndo;
        _btnRedo.Enabled = canRedo;
    }

    public void UpdateActiveTool(CanvasTool tool)
    {
        _canvas.ActiveTool = tool;
        foreach (var kvp in _toolButtons)
        {
            bool active = kvp.Key == tool;
            kvp.Value.BackColor = active ? StudioTheme.GoldAccent : StudioTheme.BgElevated;
            kvp.Value.ForeColor = active ? StudioTheme.BgDeep : StudioTheme.TextPrimary;
        }
    }

    public void UpdateActiveColorIndex(int colorIndex)
    {
        foreach (Control c in _palettePanel.Controls)
        {
            if (c is Button b && b.Tag is int idx)
            {
                b.FlatAppearance.BorderColor = idx == colorIndex ? StudioTheme.GoldBright : StudioTheme.BorderSubtle;
                b.FlatAppearance.BorderSize = idx == colorIndex ? 3 : 1;
            }
        }
    }

    public void BindCatalog(List<DesignSummaryDto> items)
    {
        _suppressCatalogEvents = true;
        try
        {
            _catalogCache = items;
            _gridCatalog.DataSource = items.Select(d => new
            {
                d.Id,
                Código = d.Code,
                Nome = d.Name,
                Categoria = d.Category,
                Tamanho = d.SizeLabel,
                Cliente = d.CustomerName,
                Pontos = d.StitchCount,
                Cores = d.ColorCount,
                Dimensões = $"{d.WidthMm:F1}×{d.HeightMm:F1} mm",
                Versão = $"v{d.VersionNumber}",
                Atualizado = d.UpdatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm")
            }).ToList();
        }
        finally
        {
            _suppressCatalogEvents = false;
        }
    }

    public void BindRevisions(List<DesignRevision> revisions) => _gridRevisions.DataSource = revisions;

    public void BindProductionOrders(List<ProductionOrder> orders)
    {
        _gridOrders.DataSource = orders;
        int pending = orders.Count(o => o.Status is OrderStatus.Pendente or OrderStatus.EmMaquina);
        decimal totalRev = orders.Where(o => o.Status != OrderStatus.Cancelado).Sum(o => o.TotalPrice);
        double totalHrs = orders.Where(o => o.Status != OrderStatus.Cancelado).Sum(o => o.EstimatedMinutesTotal) / 60.0;
        _lblOrdersKpi.Text = $"Encomendas: {orders.Count}   |   Ativas: {pending}   |   Faturação Estimada: €{totalRev:N2}   |   Carga Máquina: {totalHrs:F1} h";
    }

    public void BindThreads(List<ThreadColor> threads) => _gridThreads.DataSource = threads;
    public void BindMachineProfiles(List<MachineProfile> profiles) => _gridMachines.DataSource = profiles;
    public void BindAuditLogs(List<AuditLogEntry> logs) => _gridAudit.DataSource = logs;

    public void SetStatusMessage(string message) => _lblStatusMsg.Text = message;
    public void ShowInfo(string title, string message) => MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    public void ShowError(string title, string message) => MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    // ==================== Dialog Helpers ====================

    private void TriggerOpenFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Abrir Desenho de Bordado",
            Filter = "Todos os Bordados|*.rbd;*.dst;*.pes;*.exp;*.u01;*.u03;*.emb|RotinaBordados (*.rbd)|*.rbd|Tajima (*.dst)|*.dst|Brother (*.pes)|*.pes|Melco (*.exp)|*.exp|Barudan (*.u01;*.u03)|*.u01;*.u03|Wilcom (*.emb)|*.emb"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            OpenFileRequested?.Invoke(this, dlg.FileName);
            _canvas.ZoomToFit();
        }
    }

    private void TriggerSaveToDb() => SaveToDatabaseRequested?.Invoke(this, $"Guardado via Estúdio ({DateTime.Now:HH:mm})");

    private void TriggerExportFile()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Exportar Ficheiro de Bordado",
            FileName = _currentDesign.Name,
            Filter = "Tajima Machine (*.dst)|*.dst|Brother Machine (*.pes)|*.pes|Melco Machine (*.exp)|*.exp|RotinaBordados Projeto (*.rbd)|*.rbd|Imagem TrueView (*.png)|*.png|Vetor SVG (*.svg)|*.svg"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            ExportFileRequested?.Invoke(this, dlg.FileName);
    }

    private void TriggerExportToUsb()
    {
        RefreshUsbDrives();
        var removable = DriveInfo.GetDrives().FirstOrDefault(d => d.DriveType == DriveType.Removable && d.IsReady);
        if (removable == null)
        {
            ShowInfo("Pen USB Não Detetada", "Nenhuma Pen USB removível foi encontrada. Insira a Pen USB ou use 'Exportar .DST' para escolher uma pasta.");
            return;
        }
        string outDir = Path.Combine(removable.RootDirectory.FullName, "RotinaBordados");
        Directory.CreateDirectory(outDir);
        string safe = string.Concat(_currentDesign.Name.Split(Path.GetInvalidFileNameChars()));
        ExportFileRequested?.Invoke(this, Path.Combine(outDir, safe + ".dst"));
    }

    private void TriggerWorksheet()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Guardar Ficha Técnica de Produção (HTML)",
            FileName = $"{_currentDesign.Name}_FichaTecnica.html",
            Filter = "Ficha Técnica HTML (*.html)|*.html"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            GenerateWorksheetRequested?.Invoke(this, dlg.FileName);
            Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
    }

    private void TriggerImportFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Selecione a pasta de bordados (ex.: C:\\Program Files\\Wilcom\\EmbroideryStudio_e4.2\\BACKUP ou Pen USB)"
        };
        string wilcomBackup = @"C:\Program Files\Wilcom\EmbroideryStudio_e4.2\BACKUP";
        if (Directory.Exists(wilcomBackup)) dlg.InitialDirectory = wilcomBackup;
        if (dlg.ShowDialog(this) == DialogResult.OK)
            ImportFolderIntoCatalogRequested?.Invoke(this, dlg.SelectedPath);
    }

    private void TriggerImportTch()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Selecione a pasta com cartas de linhas .TCH (ex.: C:\\Program Files\\Wilcom\\EmbroideryStudio_e4.2\\RES)"
        };
        string wilcomRes = @"C:\Program Files\Wilcom\EmbroideryStudio_e4.2\RES";
        if (Directory.Exists(wilcomRes)) dlg.InitialDirectory = wilcomRes;
        if (dlg.ShowDialog(this) == DialogResult.OK)
            ImportWilcomThreadsRequested?.Invoke(this, dlg.SelectedPath);
    }

    private void TriggerDbBackup()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Backup da Base de Dados SQLite",
            FileName = $"RotinaBordados_Backup_{DateTime.Now:yyyyMMdd_HHmm}.db",
            Filter = "Base de Dados SQLite (*.db)|*.db"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            BackupDatabaseRequested?.Invoke(this, dlg.FileName);
    }

    private void RefreshUsbDrives()
    {
        if (_cmbUsbDrives == null) return;
        _cmbUsbDrives.Items.Clear();
        var drives = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).ToList();
        if (drives.Count == 0)
            _cmbUsbDrives.Items.Add("(Nenhuma Pen USB detetada)");
        else
            foreach (var d in drives) _cmbUsbDrives.Items.Add($"{d.Name} ({d.VolumeLabel})");
        _cmbUsbDrives.SelectedIndex = 0;
    }

    private void AdjustSelectedThreadStock(int delta)
    {
        if (_gridThreads.CurrentRow?.DataBoundItem is ThreadColor tc)
            UpdateThreadStockRequested?.Invoke(this, (tc.Id, Math.Max(0, tc.StockSpools + delta)));
    }

    private long? GetSelectedCatalogId()
    {
        if (_gridCatalog.CurrentRow == null) return null;
        var val = _gridCatalog.CurrentRow.Cells["Id"]?.Value;
        return val == null ? null : Convert.ToInt64(val);
    }

    private void PromptAndCreateLettering(PointMm position)
    {
        using var dlg = new Form
        {
            Text = "Inserir Texto / Monograma Bordado",
            Size = new Size(380, 235),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary
        };

        var tbl = CreatePropTable();
        tbl.Padding = new Padding(12);
        var txt = CreateInputBox("RotinaBordados");
        var numH = CreateNum(4m, 80m, 14m, 1, 1m);
        var numArc = CreateNum(-300m, 300m, 0m, 0, 10m);
        var cmbFill = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = StudioTheme.BgInput, ForeColor = StudioTheme.TextPrimary, FlatStyle = FlatStyle.Flat };
        cmbFill.Items.AddRange(new object[] { "Ponto Cheio (Satin)", "Enchimento Tatami", "Contorno (Run)" });
        cmbFill.SelectedIndex = 0;

        AddPropRow(tbl, 0, "Texto a bordar:", txt);
        AddPropRow(tbl, 1, "Altura Letra (mm):", numH);
        AddPropRow(tbl, 2, "Raio Arco (0=Reto):", numArc);
        AddPropRow(tbl, 3, "Tipo de Ponto:", cmbFill);

        var btnOk = StudioTheme.CreatePrimaryButton("Inserir Texto", 130, 32);
        btnOk.Location = new Point(222, 152);
        btnOk.DialogResult = DialogResult.OK;
        var btnCancel = StudioTheme.CreateSecondaryButton("Cancelar", 96, 32);
        btnCancel.Location = new Point(118, 152);
        btnCancel.DialogResult = DialogResult.Cancel;

        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;
        dlg.Controls.AddRange(new Control[] { tbl, btnOk, btnCancel });

        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
        {
            var fill = cmbFill.SelectedIndex switch
            {
                1 => StitchFillType.Tatami,
                2 => StitchFillType.Run,
                _ => StitchFillType.Satin
            };
            var textObj = new EmbroideryObject
            {
                Name = $"Texto: {txt.Text.Trim()}",
                ShapeKind = ShapeKind.Text,
                FillType = fill,
                TextContent = txt.Text.Trim(),
                LetterHeightMm = (float)numH.Value,
                ArcRadiusMm = (float)numArc.Value,
                ControlPoints = new List<PointMm> { position },
                Satin = new SatinSettings { SpacingMm = 0.38f, AutoSpacing = true, AutoSpacingPercent = 90f }
            };
            ObjectAdded?.Invoke(this, textObj);
        }
    }

    private void UpdateZoomLabel() => _lblZoom.Text = $"Zoom: {_canvas.ZoomPercent:0}%";

    private void ShowUpdateDialog()
    {
        var curVer = UpdateService.GetCurrentAppVersion();
        using var dlg = new Form
        {
            Text = "Gestor de Atualizações — RotinaBordados Studio Pro",
            Size = new Size(560, 380),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary
        };

        var lblCur = new Label
        {
            Text = $"Versão instalada: v{curVer}   •   Canal: Estável   •   BD SQLite: Esquema v{RotinaBordados.Data.SqliteDatabaseContext.LatestSchemaVersion}",
            Location = new Point(18, 16),
            Size = new Size(510, 24),
            ForeColor = StudioTheme.GoldBright,
            Font = StudioTheme.FontBold
        };

        var lblSrc = new Label
        {
            Text = "Origem de atualizações (URL HTTPS ou pasta local / Pen USB com update-manifest.json):",
            Location = new Point(18, 48),
            Size = new Size(510, 20),
            ForeColor = StudioTheme.TextMuted
        };

        var txtSource = new TextBox
        {
            Location = new Point(18, 72),
            Size = new Size(410, 26),
            BackColor = StudioTheme.BgInput,
            ForeColor = StudioTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Text = "https://github.com/calculorotinalda/RotinaBordados/releases/latest/download/update-manifest.json",
            PlaceholderText = @"https://.../update-manifest.json ou G:\Atualizacoes"
        };

        var btnBrowse = StudioTheme.CreateSecondaryButton("Pasta...", 90, 26);
        btnBrowse.Location = new Point(436, 71);
        btnBrowse.Click += (_, _) =>
        {
            using var fb = new FolderBrowserDialog { Description = "Selecione a pasta com update-manifest.json e o instalador" };
            if (fb.ShowDialog(dlg) == DialogResult.OK) txtSource.Text = fb.SelectedPath;
        };

        var txtLog = new TextBox
        {
            Location = new Point(18, 112),
            Size = new Size(508, 165),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = StudioTheme.BgSurface,
            ForeColor = StudioTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Text = "Pronto para verificar atualizações.\r\nNota: Todas as atualizações preservam integralmente a sua base de dados SQLite e fazem backup automático antes de qualquer migração."
        };

        UpdateCheckResult? lastCheck = null;
        var btnInstall = StudioTheme.CreatePrimaryButton("Transferir e Atualizar", 165, 34);
        btnInstall.Location = new Point(244, 292);
        btnInstall.Enabled = false;

        var btnCheck = StudioTheme.CreatePrimaryButton("Verificar Agora", 130, 34);
        btnCheck.Location = new Point(18, 292);
        btnCheck.Click += async (_, _) =>
        {
            btnCheck.Enabled = false;
            btnInstall.Enabled = false;
            txtLog.Text = "A verificar atualizações...";
            try
            {
                lastCheck = await UpdateService.CheckForUpdatesAsync(txtSource.Text.Trim());
                var lines = new List<string> { lastCheck.Message };
                if (lastCheck.Manifest != null)
                {
                    lines.Add($"Data: {lastCheck.Manifest.ReleaseDate} | Canal: {lastCheck.Manifest.Channel}");
                    if (!string.IsNullOrWhiteSpace(lastCheck.Manifest.Sha256))
                        lines.Add($"SHA-256: {lastCheck.Manifest.Sha256}");
                    if (lastCheck.Manifest.ReleaseNotes.Count > 0)
                    {
                        lines.Add("");
                        lines.Add("Novidades:");
                        foreach (var note in lastCheck.Manifest.ReleaseNotes)
                            lines.Add($" • {note}");
                    }
                }
                txtLog.Text = string.Join(Environment.NewLine, lines);
                btnInstall.Enabled = lastCheck.IsUpdateAvailable;
            }
            catch (Exception ex)
            {
                txtLog.Text = $"Erro ao verificar atualizações:\r\n{ex.Message}";
            }
            finally
            {
                btnCheck.Enabled = true;
            }
        };

        btnInstall.Click += async (_, _) =>
        {
            if (lastCheck == null || !lastCheck.IsUpdateAvailable) return;
            btnInstall.Enabled = false;
            txtLog.AppendText("\r\n\r\nA preparar instalador e validar integridade SHA-256...");
            try
            {
                string exePath = await UpdateService.PrepareInstallerAndVerifyAsync(lastCheck);
                txtLog.AppendText($"\r\nSHA-256 validado com sucesso! A iniciar instalador: {exePath}");
                UpdateService.LaunchInstallerAndExit(exePath);
                dlg.Close();
                Close();
            }
            catch (Exception ex)
            {
                txtLog.AppendText($"\r\nFalha na atualização: {ex.Message}");
                btnInstall.Enabled = true;
            }
        };

        var btnClose = StudioTheme.CreateSecondaryButton("Fechar", 105, 34);
        btnClose.Location = new Point(421, 292);
        btnClose.Click += (_, _) => dlg.Close();

        dlg.Controls.AddRange(new Control[] { lblCur, lblSrc, txtSource, btnBrowse, txtLog, btnCheck, btnInstall, btnClose });
        dlg.ShowDialog(this);
    }

    private void ShowAboutDialog()
    {
        var ver = UpdateService.GetCurrentAppVersion();
        using var frm = new Form
        {
            Text = "Sobre RotinaBordados Studio Pro",
            Size = new Size(460, 320),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = StudioTheme.BgDeep,
            ForeColor = StudioTheme.TextPrimary
        };
        var pic = new PictureBox { Size = new Size(96, 96), Location = new Point(24, 24), SizeMode = PictureBoxSizeMode.Zoom };
        string pngPath = Path.Combine(AppContext.BaseDirectory, "assets", "logo.png");
        if (File.Exists(pngPath)) pic.Image = Image.FromFile(pngPath);

        var lbl = new Label
        {
            Location = new Point(136, 24),
            Size = new Size(290, 200),
            Font = StudioTheme.FontBody,
            Text = $"RotinaBordados Studio Pro v{ver}\nEdição Premium (Arquitetura MVP)\n\n" +
                   "• Motor CAD TrueView 3D (Satin, Tatami, Run, Underlay, Letras)\n" +
                   "• Codecs reais: .DST, .PES, .EXP, .U01/.U03, .EMB, .SVG, .RBD\n" +
                   "• Base de dados SQLite com Migrações Automáticas e Backup\n" +
                   "• Auto-Graduação de tamanhos, Pen USB e Gestor de Atualizações"
        };
        var ok = StudioTheme.CreatePrimaryButton("Fechar", 110, 32);
        ok.Location = new Point(316, 236);
        ok.Click += (_, _) => frm.Close();

        frm.Controls.AddRange(new Control[] { pic, lbl, ok });
        frm.ShowDialog(this);
    }

    // ==================== Control Factory Helpers ====================

    private ToolStripMenuItem CreateMenu(string text) => new(text) { ForeColor = StudioTheme.TextPrimary };

    private ToolStripButton MakeToolBtn(string text, EventHandler onClick, bool highlight = false)
    {
        var b = new ToolStripButton(text)
        {
            ForeColor = highlight ? StudioTheme.GoldBright : StudioTheme.TextPrimary,
            Font = highlight ? StudioTheme.FontBold : StudioTheme.FontBody,
            DisplayStyle = ToolStripItemDisplayStyle.Text
        };
        b.Click += onClick;
        return b;
    }

    private ToolStripButton MakeToggleBtn(string text, bool initial, Action<bool> onChanged)
    {
        var b = new ToolStripButton(text)
        {
            CheckOnClick = true,
            Checked = initial,
            ForeColor = StudioTheme.TextPrimary
        };
        b.CheckedChanged += (_, _) => onChanged(b.Checked);
        return b;
    }

    private static TextBox CreateHeaderTextBox(string placeholder, int width) => new()
    {
        Width = width,
        BackColor = StudioTheme.BgInput,
        ForeColor = StudioTheme.TextPrimary,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = placeholder,
        Font = StudioTheme.FontBody
    };

    private static TextBox CreateInputBox(string value = "") => new()
    {
        Dock = DockStyle.Fill,
        BackColor = StudioTheme.BgInput,
        ForeColor = StudioTheme.TextPrimary,
        BorderStyle = BorderStyle.FixedSingle,
        Text = value
    };

    private static NumericUpDown CreateNum(decimal min, decimal max, decimal val, int decimals, decimal inc) => new()
    {
        Dock = DockStyle.Fill,
        Minimum = min,
        Maximum = max,
        Value = Math.Clamp(val, min, max),
        DecimalPlaces = decimals,
        Increment = inc,
        BackColor = StudioTheme.BgInput,
        ForeColor = StudioTheme.TextPrimary
    };

    private static TableLayoutPanel CreatePropTable()
    {
        var tbl = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        return tbl;
    }

    private static void AddPropRow(TableLayoutPanel tbl, int row, string label, Control editor)
    {
        tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        tbl.Controls.Add(new Label { Text = label, ForeColor = StudioTheme.TextMuted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        tbl.Controls.Add(editor, 1, row);
    }

    private static void AddPropRow(TableLayoutPanel tbl, int row, Control left, Control right)
    {
        tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        tbl.Controls.Add(left, 0, row);
        tbl.Controls.Add(right, 1, row);
    }

    private static void AddActionBtn(FlowLayoutPanel panel, string text, Action action)
    {
        var b = StudioTheme.CreateSecondaryButton(text, 134, 28);
        b.TextAlign = ContentAlignment.MiddleLeft;
        b.Padding = new Padding(6, 0, 0, 0);
        b.Margin = new Padding(1, 2, 1, 2);
        b.Click += (_, _) => action();
        panel.Controls.Add(b);
    }

    private static decimal ClampDec(float val, NumericUpDown n)
        => Math.Clamp((decimal)val, n.Minimum, n.Maximum);
}
