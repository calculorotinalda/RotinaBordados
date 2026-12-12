namespace RotinaBordados.Domain;

public enum StitchCommandType
{
    Normal = 0,
    Jump = 1,
    Trim = 2,
    ColorChange = 3,
    Stop = 4,
    End = 5
}

public enum StitchFillType
{
    Run = 0,
    TripleRun = 1,
    Backstitch = 2,
    Satin = 3,
    Tatami = 4,
    SatinBorder = 5
}

public enum UnderlayType
{
    None = 0,
    CenterRun = 1,
    EdgeRun = 2,
    Zigzag = 3,
    Tatami = 4
}

public enum ShapeKind
{
    Polyline = 0,
    Polygon = 1,
    Rectangle = 2,
    Ellipse = 3,
    CollarArc = 4,
    FloralCluster = 5,
    Bow = 6,
    Star = 7,
    Heart = 8,
    Text = 9,
    ImportedStitches = 10
}

public enum MachineFormat
{
    TajimaDst = 0,
    MelcoExp = 1,
    BrotherPes = 2,
    BarudanU01 = 3,
    BarudanU03 = 4,
    WilcomEmb = 5,
    NativeRbd = 6
}

public enum OrderStatus
{
    Pendente = 0,
    EmMaquina = 1,
    Concluido = 2,
    Entregue = 3,
    Cancelado = 4
}

public enum CanvasTool
{
    Select = 0,
    Pan = 1,
    RunLine = 2,
    SatinColumn = 3,
    TatamiPolygon = 4,
    Rectangle = 5,
    Ellipse = 6,
    CollarTemplate = 7,
    FloralStamp = 8,
    Lettering = 9,
    Measure = 10
}

public enum ViewRenderMode
{
    TrueView3D = 0,
    NormalStitches = 1,
    OutlineVector = 2,
    NeedlePoints = 3
}
