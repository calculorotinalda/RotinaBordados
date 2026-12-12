using System.Globalization;
using System.Text;
using RotinaBordados.Domain;

namespace RotinaBordados.Engine;

public static class CostAndTimeEstimator
{
    public static CostEstimate Calculate(EmbroideryDesign design, MachineProfile? machine = null, decimal pricePerThousandStitches = 0.45m, decimal hourlyMachineRate = 18.00m)
    {
        machine ??= new MachineProfile();
        var compiled = StitchGenerator.CompileDesign(design);

        int stitches = 0;
        int trims = 0;
        int colorChanges = 0;
        double upperMm = 0;

        var perColorStitches = new Dictionary<int, int>();
        var perColorMm = new Dictionary<int, double>();

        StitchPoint? prev = null;
        foreach (var st in compiled)
        {
            if (st.Command == StitchCommandType.ColorChange)
            {
                colorChanges++;
                prev = st;
                continue;
            }
            if (st.Command == StitchCommandType.Trim)
            {
                trims++;
                prev = st;
                continue;
            }
            if (st.Command == StitchCommandType.Normal)
            {
                stitches++;
                double segMm = 1.6; // fallback lock stitch consumption
                if (prev != null && prev.Command == StitchCommandType.Normal)
                {
                    double dx = st.X - prev.X;
                    double dy = st.Y - prev.Y;
                    double planar = Math.Sqrt(dx * dx + dy * dy);
                    // Real thread consumes top length + 2x fabric penetration depth (~0.65mm)
                    segMm = planar + 0.65;
                }
                upperMm += segMm;
                perColorStitches[st.ColorIndex] = perColorStitches.GetValueOrDefault(st.ColorIndex) + 1;
                perColorMm[st.ColorIndex] = perColorMm.GetValueOrDefault(st.ColorIndex) + segMm;
            }
            prev = st;
        }

        double upperMeters = upperMm / 1000.0;
        double bobbinMeters = upperMeters * 0.34;
        double spm = Math.Max(200, machine.SpeedSpm);
        double sewMinutes = (stitches / spm)
                          + (trims * machine.TrimTimeSeconds / 60.0)
                          + (colorChanges * machine.ColorChangeSeconds / 60.0)
                          + 0.35; // hooping/start overhead

        decimal threadCost = (decimal)((upperMeters + bobbinMeters) * 0.008); // ~0.8 cents/meter premium rayon/poly
        decimal machineCost = (decimal)(sewMinutes / 60.0) * hourlyMachineRate;
        decimal stitchPricing = (stitches / 1000m) * pricePerThousandStitches;
        decimal suggested = Math.Max(stitchPricing + threadCost, machineCost + threadCost);

        var usage = new List<ColorThreadUsage>();
        foreach (var kvp in perColorStitches.OrderBy(k => k.Key))
        {
            var tc = design.GetThreadColor(kvp.Key);
            usage.Add(new ColorThreadUsage
            {
                ColorIndex = kvp.Key,
                ColorCode = tc.Code,
                ColorName = tc.Name,
                Brand = tc.Brand,
                Hex = tc.Hex,
                Stitches = kvp.Value,
                ThreadMeters = Math.Round(perColorMm[kvp.Key] / 1000.0, 2)
            });
        }

        return new CostEstimate
        {
            TotalStitches = stitches,
            TrimCount = trims,
            ColorChangeCount = colorChanges,
            UpperThreadMeters = Math.Round(upperMeters, 2),
            BobbinThreadMeters = Math.Round(bobbinMeters, 2),
            MachineMinutesPerPiece = Math.Round(sewMinutes, 2),
            ThreadCostPerPiece = Math.Round(threadCost, 2),
            LaborAndMachineCostPerPiece = Math.Round(machineCost, 2),
            SuggestedUnitPrice = Math.Round(Math.Max(suggested, 1.00m), 2),
            PerColorUsage = usage
        };
    }
}

public static class WorksheetGenerator
{
    public static string GenerateProductionHtml(EmbroideryDesign design, MachineProfile? machine = null, string? logoPngPath = null)
    {
        var est = CostAndTimeEstimator.Calculate(design, machine);
        var bounds = design.GetBounds();
        byte[] previewBytes = TrueViewRenderer.RenderThumbnailPng(design, 820, 500, darkBg: false);
        string previewB64 = Convert.ToBase64String(previewBytes);

        string logoImg = string.Empty;
        if (!string.IsNullOrEmpty(logoPngPath) && File.Exists(logoPngPath))
        {
            string lb64 = Convert.ToBase64String(File.ReadAllBytes(logoPngPath));
            logoImg = $"<img src=\"data:image/png;base64,{lb64}\" style=\"height:54px;border-radius:10px;\" alt=\"RotinaBordados\"/>";
        }

        var rows = new StringBuilder();
        int stop = 1;
        foreach (var u in est.PerColorUsage)
        {
            rows.AppendLine($@"<tr>
                <td><strong>#{stop++}</strong></td>
                <td><span style='display:inline-block;width:22px;height:14px;border-radius:3px;border:1px solid #94a3b8;background:{u.Hex};vertical-align:middle;margin-right:6px;'></span>{System.Net.WebUtility.HtmlEncode(u.ColorName)}</td>
                <td>{System.Net.WebUtility.HtmlEncode(u.Brand)}</td>
                <td><code>{System.Net.WebUtility.HtmlEncode(u.ColorCode)}</code></td>
                <td style='text-align:right'>{u.Stitches:N0}</td>
                <td style='text-align:right'>{u.ThreadMeters.ToString("F2", CultureInfo.InvariantCulture)} m</td>
            </tr>");
        }

        return $@"<!DOCTYPE html>
<html lang=""pt"">
<head>
<meta charset=""utf-8""/>
<title>Ficha de Produção - {System.Net.WebUtility.HtmlEncode(design.Name)} | RotinaBordados Studio Pro</title>
<style>
  body {{ font-family: 'Segoe UI', Arial, sans-serif; color:#0f172a; background:#f8fafc; margin:0; padding:24px; }}
  .sheet {{ max-width:960px; margin:0 auto; background:#fff; border:1px solid #cbd5e1; border-radius:12px; padding:28px; box-shadow:0 10px 30px rgba(15,23,42,.08); }}
  .hdr {{ display:flex; align-items:center; justify-content:space-between; border-bottom:3px solid #d4af37; padding-bottom:14px; margin-bottom:20px; }}
  .brand {{ display:flex; align-items:center; gap:14px; }}
  .brand h1 {{ margin:0; font-size:22px; color:#0f172a; }}
  .brand p {{ margin:2px 0 0; color:#64748b; font-size:12px; letter-spacing:1px; text-transform:uppercase; }}
  .meta-grid {{ display:grid; grid-template-columns: repeat(4, 1fr); gap:12px; margin-bottom:18px; }}
  .card {{ background:#f1f5f9; border-radius:8px; padding:10px 14px; border-left:4px solid #0f172a; }}
  .card.gold {{ border-left-color:#d4af37; }}
  .card label {{ display:block; font-size:11px; color:#64748b; text-transform:uppercase; }}
  .card strong {{ font-size:16px; color:#0f172a; }}
  .preview {{ text-align:center; background:#f8fafc; border:1px solid #e2e8f0; border-radius:10px; padding:12px; margin-bottom:20px; }}
  .preview img {{ max-width:100%; height:auto; border-radius:6px; }}
  table {{ width:100%; border-collapse:collapse; font-size:13px; }}
  th {{ background:#0f172a; color:#fff; padding:9px 10px; text-align:left; }}
  td {{ padding:8px 10px; border-bottom:1px solid #e2e8f0; }}
  .footer {{ margin-top:20px; font-size:11px; color:#64748b; display:flex; justify-content:space-between; }}
  @media print {{ body {{ background:#fff; padding:0; }} .sheet {{ box-shadow:none; border:none; }} }}
</style>
</head>
<body>
  <div class=""sheet"">
    <div class=""hdr"">
      <div class=""brand"">
        {logoImg}
        <div>
          <h1>RotinaBordados Studio Pro</h1>
          <p>Ficha Técnica de Produção de Bordado</p>
        </div>
      </div>
      <div style=""text-align:right"">
        <div style=""font-size:18px;font-weight:700"">{System.Net.WebUtility.HtmlEncode(design.Name)}</div>
        <div style=""font-size:12px;color:#475569"">Código: <strong>{System.Net.WebUtility.HtmlEncode(design.Code)}</strong> | Versão v{design.VersionNumber}</div>
        <div style=""font-size:12px;color:#475569"">Data: {DateTime.Now:dd/MM/yyyy HH:mm}</div>
      </div>
    </div>

    <div class=""meta-grid"">
      <div class=""card gold""><label>Total de Pontos</label><strong>{est.TotalStitches:N0} pts</strong></div>
      <div class=""card""><label>Dimensões (L × A)</label><strong>{bounds.Width:F1} × {bounds.Height:F1} mm</strong></div>
      <div class=""card""><label>Cores / Cortes</label><strong>{est.PerColorUsage.Count} cores / {est.TrimCount} cortes</strong></div>
      <div class=""card gold""><label>Tempo Est. Máquina</label><strong>{est.MachineMinutesPerPiece:F1} min ({machine?.SpeedSpm ?? 850} SPM)</strong></div>
      <div class=""card""><label>Cliente</label><strong>{System.Net.WebUtility.HtmlEncode(design.CustomerName)}</strong></div>
      <div class=""card""><label>Peça / Tamanho</label><strong>{System.Net.WebUtility.HtmlEncode(design.GarmentType)} ({System.Net.WebUtility.HtmlEncode(design.SizeLabel)})</strong></div>
      <div class=""card""><label>Linha Superior / Bobina</label><strong>{est.UpperThreadMeters:F1} m / {est.BobbinThreadMeters:F1} m</strong></div>
      <div class=""card gold""><label>Preço Sugerido / Peça</label><strong>€ {est.SuggestedUnitPrice:F2}</strong></div>
    </div>

    <div class=""preview"">
      <img src=""data:image/png;base64,{previewB64}"" alt=""TrueView 3D Preview""/>
    </div>

    <h3 style=""margin:0 0 10px"">Sequência de Cores e Consumo de Linha</h3>
    <table>
      <thead>
        <tr><th>Paragem</th><th>Cor</th><th>Carta / Marca</th><th>Código</th><th style=""text-align:right"">Pontos</th><th style=""text-align:right"">Linha Est.</th></tr>
      </thead>
      <tbody>
        {rows}
      </tbody>
    </table>

    <div style=""margin-top:16px;padding:10px 14px;background:#fefce8;border:1px solid #fde047;border-radius:8px;font-size:12px;"">
      <strong>Notas de Produção:</strong> {System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(design.Notes) ? "Sem observações adicionais." : design.Notes)}
    </div>

    <div class=""footer"">
      <span>Gerado por RotinaBordados Studio Pro (SQLite + TrueView 3D Engine)</span>
      <span>Formato de Máquina: {design.MachineFormat} | Bastidor: {design.HoopWidthMm:F0}×{design.HoopHeightMm:F0} mm</span>
    </div>
  </div>
</body>
</html>";
    }
}
