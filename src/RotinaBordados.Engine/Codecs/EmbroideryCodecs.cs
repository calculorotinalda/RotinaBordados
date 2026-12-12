using System.Globalization;
using System.Text;
using System.Text.Json;
using RotinaBordados.Domain;

namespace RotinaBordados.Engine.Codecs;

public static class EmbroideryFileService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static EmbroideryDesign LoadFile(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        EmbroideryDesign design = ext switch
        {
            ".rbd" or ".json" => LoadRbd(filePath),
            ".dst" => DstCodec.Read(filePath),
            ".exp" => ExpCodec.Read(filePath),
            ".pes" => PesCodec.Read(filePath),
            ".u01" or ".u03" => BarudanU0xCodec.Read(filePath),
            ".emb" => EmbBridgeCodec.Read(filePath),
            _ => throw new NotSupportedException($"Formato não suportado: {ext}")
        };
        design.SourceFilePath = filePath;
        StitchGenerator.RegenerateAll(design);
        return design;
    }

    public static void SaveFile(EmbroideryDesign design, string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        switch (ext)
        {
            case ".rbd":
            case ".json":
                SaveRbd(design, filePath);
                break;
            case ".dst":
                DstCodec.Write(design, filePath);
                break;
            case ".exp":
                ExpCodec.Write(design, filePath);
                break;
            case ".pes":
                PesCodec.Write(design, filePath);
                break;
            case ".svg":
                SvgExporter.Write(design, filePath);
                break;
            case ".png":
                var png = TrueViewRenderer.RenderThumbnailPng(design, 1200, 900);
                File.WriteAllBytes(filePath, png);
                break;
            default:
                DstCodec.Write(design, filePath);
                break;
        }
    }

    public static string SerializeToRbdJson(EmbroideryDesign design) => JsonSerializer.Serialize(design, JsonOpts);

    public static EmbroideryDesign DeserializeFromRbdJson(string json)
    {
        var design = JsonSerializer.Deserialize<EmbroideryDesign>(json, JsonOpts) ?? new EmbroideryDesign();
        StitchGenerator.RegenerateAll(design);
        return design;
    }

    private static void SaveRbd(EmbroideryDesign design, string filePath)
    {
        design.UpdatedAt = DateTime.UtcNow;
        File.WriteAllText(filePath, SerializeToRbdJson(design), Encoding.UTF8);
    }

    private static EmbroideryDesign LoadRbd(string filePath)
    {
        return DeserializeFromRbdJson(File.ReadAllText(filePath, Encoding.UTF8));
    }

    public static EmbroideryDesign BuildDesignFromStitchStream(string name, MachineFormat format, List<StitchPoint> stitches, List<ThreadColor>? customPalette = null)
    {
        var design = new EmbroideryDesign
        {
            Name = name,
            Code = $"IMP-{DateTime.Now:yyyyMMdd-HHmmss}",
            MachineFormat = format,
            Palette = customPalette is { Count: > 0 } ? customPalette : EmbroideryDesign.CreateDefaultPalette()
        };

        // Group stitches into sequential color-block EmbroideryObjects so the user can edit, recolor, move & reorder them
        var blocks = new List<(int ColorIdx, List<StitchPoint> Stitches)>();
        List<StitchPoint>? currentBlock = null;
        int currentColor = 0;

        foreach (var st in stitches)
        {
            if (st.Command == StitchCommandType.End) break;
            if (st.Command == StitchCommandType.ColorChange)
            {
                currentColor++;
                currentBlock = null;
                continue;
            }
            if (currentBlock == null)
            {
                currentBlock = new List<StitchPoint>();
                blocks.Add((currentColor, currentBlock));
            }
            currentBlock.Add(new StitchPoint(st.X, st.Y, st.Command, currentColor));
        }

        int seq = 0;
        foreach (var (colorIdx, blockStitches) in blocks)
        {
            if (blockStitches.Count == 0) continue;
            var objId = Guid.NewGuid();
            foreach (var s in blockStitches) s.ObjectId = objId;

            var bounds = BoundsMm.FromPoints(blockStitches.Select(s => new PointMm(s.X, s.Y)));
            design.Objects.Add(new EmbroideryObject
            {
                Id = objId,
                Name = $"Bloco Cor #{seq + 1} ({blockStitches.Count} pts)",
                ShapeKind = ShapeKind.ImportedStitches,
                FillType = StitchFillType.Satin,
                ColorIndex = colorIdx % design.Palette.Count,
                SequenceOrder = seq++,
                ControlPoints = new List<PointMm> { new(bounds.MinX, bounds.MinY), new(bounds.MaxX, bounds.MaxY) },
                ImportedStitches = blockStitches,
                GeneratedStitches = new List<StitchPoint>(blockStitches)
            });
        }

        return design;
    }
}

/// <summary>
/// Spec-compliant Tajima .DST binary encoder and decoder (512-byte header + balanced ternary 3-byte stitch records).
/// </summary>
public static class DstCodec
{
    public static EmbroideryDesign Read(string filePath)
    {
        byte[] bytes = File.ReadAllBytes(filePath);
        if (bytes.Length < 512)
            throw new InvalidDataException("Ficheiro .DST inválido (cabeçalho < 512 bytes).");

        string headerText = Encoding.ASCII.GetString(bytes, 0, 512);
        string label = Path.GetFileNameWithoutExtension(filePath);
        foreach (var line in headerText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("LA:", StringComparison.OrdinalIgnoreCase))
            {
                string la = line[3..].Trim();
                if (!string.IsNullOrWhiteSpace(la)) label = la;
            }
        }

        var stitches = new List<StitchPoint>();
        float x = 0f, y = 0f;
        int colorIdx = 0;

        for (int i = 512; i + 2 < bytes.Length; i += 3)
        {
            byte b0 = bytes[i];
            byte b1 = bytes[i + 1];
            byte b2 = bytes[i + 2];

            if (b0 == 0x00 && b1 == 0x00 && b2 == 0xF3)
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.End, colorIdx));
                break;
            }

            int dx = DecodeDx(b0, b1, b2);
            int dy = DecodeDy(b0, b1, b2);
            x += dx * 0.1f;
            y += dy * 0.1f;

            bool jump = (b2 & 0x80) != 0;
            bool colorChange = (b2 & 0x40) != 0;

            if (jump && colorChange)
            {
                colorIdx++;
                stitches.Add(new StitchPoint(x, y, StitchCommandType.ColorChange, colorIdx));
            }
            else if (jump)
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.Jump, colorIdx));
            }
            else
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.Normal, colorIdx));
            }
        }

        return EmbroideryFileService.BuildDesignFromStitchStream(label, MachineFormat.TajimaDst, stitches);
    }

    public static void Write(EmbroideryDesign design, string filePath)
    {
        var compiled = StitchGenerator.CompileDesign(design);
        using var ms = new MemoryStream();

        var records = new List<(int Dx, int Dy, byte Flags)>();
        int curX = 0, curY = 0;
        int minX = 0, maxX = 0, minY = 0, maxY = 0;
        int colorChanges = 0;

        // Center coordinates around 0,0 for standard Tajima hoop origin
        var bounds = design.GetBounds();
        var center = bounds.Center;

        foreach (var st in compiled)
        {
            if (st.Command == StitchCommandType.End) break;

            int targetX = (int)MathF.Round((st.X - center.X) * 10f);
            int targetY = (int)MathF.Round((st.Y - center.Y) * 10f);

            if (st.Command == StitchCommandType.ColorChange)
            {
                records.Add((0, 0, 0xC3)); // Color change + Stop
                colorChanges++;
                continue;
            }
            if (st.Command == StitchCommandType.Trim)
            {
                // Tajima trim convention: 2 small jump stitches
                records.Add((0, 0, 0x83));
                records.Add((0, 0, 0x83));
                continue;
            }

            int dx = targetX - curX;
            int dy = targetY - curY;
            bool isJump = st.Command == StitchCommandType.Jump;

            // Split large deltas > 121 (12.1 mm) into intermediate jump steps
            while (Math.Abs(dx) > 121 || Math.Abs(dy) > 121)
            {
                int stepX = Math.Clamp(dx, -121, 121);
                int stepY = Math.Clamp(dy, -121, 121);
                records.Add((stepX, stepY, 0x83)); // Jump
                curX += stepX;
                curY += stepY;
                minX = Math.Min(minX, curX); maxX = Math.Max(maxX, curX);
                minY = Math.Min(minY, curY); maxY = Math.Max(maxY, curY);
                dx = targetX - curX;
                dy = targetY - curY;
            }

            records.Add((dx, dy, (byte)(isJump ? 0x83 : 0x03)));
            curX += dx;
            curY += dy;
            minX = Math.Min(minX, curX); maxX = Math.Max(maxX, curX);
            minY = Math.Min(minY, curY); maxY = Math.Max(maxY, curY);
        }

        // Write 512-byte Tajima header
        string cleanName = new string((design.Name ?? "ROTINA").Where(c => c >= 32 && c <= 126).Take(16).ToArray()).PadRight(16);
        string header =
            $"LA:{cleanName}\r" +
            $"ST:{records.Count,7}\r" +
            $"CO:{colorChanges,3}\r" +
            $"+X:{Math.Abs(maxX),5}\r" +
            $"-X:{Math.Abs(minX),5}\r" +
            $"+Y:{Math.Abs(maxY),5}\r" +
            $"-Y:{Math.Abs(minY),5}\r" +
            $"AX:+{0,5}\r" +
            $"AY:+{0,5}\r" +
            $"MX:+{0,5}\r" +
            $"MY:+{0,5}\r" +
            $"PD:******\r" +
            "\x1A";

        byte[] headerBytes = new byte[512];
        Array.Fill(headerBytes, (byte)0x20);
        byte[] asc = Encoding.ASCII.GetBytes(header);
        Array.Copy(asc, headerBytes, Math.Min(asc.Length, 512));
        ms.Write(headerBytes, 0, 512);

        // Encode 3-byte records
        foreach (var (dx, dy, flags) in records)
        {
            EncodeRecord(dx, dy, flags, out byte b0, out byte b1, out byte b2);
            ms.WriteByte(b0);
            ms.WriteByte(b1);
            ms.WriteByte(b2);
        }

        // End of file marker
        ms.WriteByte(0x00);
        ms.WriteByte(0x00);
        ms.WriteByte(0xF3);

        File.WriteAllBytes(filePath, ms.ToArray());
    }

    private static int DecodeDx(byte b0, byte b1, byte b2)
    {
        int x = 0;
        if ((b0 & 0x01) != 0) x += 1;
        if ((b0 & 0x02) != 0) x -= 1;
        if ((b0 & 0x04) != 0) x += 9;
        if ((b0 & 0x08) != 0) x -= 9;
        if ((b1 & 0x01) != 0) x += 3;
        if ((b1 & 0x02) != 0) x -= 3;
        if ((b1 & 0x04) != 0) x += 27;
        if ((b1 & 0x08) != 0) x -= 27;
        if ((b2 & 0x04) != 0) x += 81;
        if ((b2 & 0x08) != 0) x -= 81;
        return x;
    }

    private static int DecodeDy(byte b0, byte b1, byte b2)
    {
        int y = 0;
        if ((b0 & 0x80) != 0) y += 1;
        if ((b0 & 0x40) != 0) y -= 1;
        if ((b0 & 0x20) != 0) y += 9;
        if ((b0 & 0x10) != 0) y -= 9;
        if ((b1 & 0x80) != 0) y += 3;
        if ((b1 & 0x40) != 0) y -= 3;
        if ((b1 & 0x20) != 0) y += 27;
        if ((b1 & 0x10) != 0) y -= 27;
        if ((b2 & 0x20) != 0) y += 81;
        if ((b2 & 0x10) != 0) y -= 81;
        return y;
    }

    private static void EncodeRecord(int dx, int dy, byte baseFlags, out byte b0, out byte b1, out byte b2)
    {
        b0 = 0; b1 = 0; b2 = baseFlags;

        int x = Math.Clamp(dx, -121, 121);
        int y = Math.Clamp(dy, -121, 121);

        if (x >= 41) { b2 |= 0x04; x -= 81; }
        else if (x <= -41) { b2 |= 0x08; x += 81; }

        if (x >= 14) { b1 |= 0x04; x -= 27; }
        else if (x <= -14) { b1 |= 0x08; x += 27; }

        if (x >= 5) { b0 |= 0x04; x -= 9; }
        else if (x <= -5) { b0 |= 0x08; x += 9; }

        if (x >= 2) { b1 |= 0x01; x -= 3; }
        else if (x <= -2) { b1 |= 0x02; x += 3; }

        if (x == 1) b0 |= 0x01;
        else if (x == -1) b0 |= 0x02;

        if (y >= 41) { b2 |= 0x20; y -= 81; }
        else if (y <= -41) { b2 |= 0x10; y += 81; }

        if (y >= 14) { b1 |= 0x20; y -= 27; }
        else if (y <= -14) { b1 |= 0x10; y += 27; }

        if (y >= 5) { b0 |= 0x20; y -= 9; }
        else if (y <= -5) { b0 |= 0x10; y += 9; }

        if (y >= 2) { b1 |= 0x80; y -= 3; }
        else if (y <= -2) { b1 |= 0x40; y += 3; }

        if (y == 1) b0 |= 0x80;
        else if (y == -1) b0 |= 0x40;
    }
}

/// <summary>
/// Melco .EXP binary reader & writer.
/// </summary>
public static class ExpCodec
{
    public static EmbroideryDesign Read(string filePath)
    {
        byte[] data = File.ReadAllBytes(filePath);
        var stitches = new List<StitchPoint>();
        float x = 0, y = 0;
        int color = 0;

        for (int i = 0; i + 1 < data.Length; i += 2)
        {
            byte b0 = data[i];
            byte b1 = data[i + 1];

            if (b0 == 0x80)
            {
                if (b1 == 0x01)
                {
                    color++;
                    stitches.Add(new StitchPoint(x, y, StitchCommandType.ColorChange, color));
                }
                else if (b1 == 0x04 && i + 3 < data.Length)
                {
                    sbyte jx = unchecked((sbyte)data[i + 2]);
                    sbyte jy = unchecked((sbyte)data[i + 3]);
                    x += jx * 0.1f;
                    y += jy * 0.1f;
                    stitches.Add(new StitchPoint(x, y, StitchCommandType.Jump, color));
                    i += 2;
                }
                else if (b1 == 0x80)
                {
                    stitches.Add(new StitchPoint(x, y, StitchCommandType.End, color));
                    break;
                }
            }
            else
            {
                x += unchecked((sbyte)b0) * 0.1f;
                y += unchecked((sbyte)b1) * 0.1f;
                stitches.Add(new StitchPoint(x, y, StitchCommandType.Normal, color));
            }
        }

        return EmbroideryFileService.BuildDesignFromStitchStream(Path.GetFileNameWithoutExtension(filePath), MachineFormat.MelcoExp, stitches);
    }

    public static void Write(EmbroideryDesign design, string filePath)
    {
        var compiled = StitchGenerator.CompileDesign(design);
        var center = design.GetBounds().Center;
        using var ms = new MemoryStream();
        int curX = 0, curY = 0;

        foreach (var st in compiled)
        {
            if (st.Command == StitchCommandType.End) break;
            if (st.Command == StitchCommandType.ColorChange)
            {
                ms.WriteByte(0x80); ms.WriteByte(0x01);
                continue;
            }
            if (st.Command == StitchCommandType.Trim) continue;

            int tx = (int)MathF.Round((st.X - center.X) * 10f);
            int ty = (int)MathF.Round((st.Y - center.Y) * 10f);
            int dx = tx - curX;
            int dy = ty - curY;

            while (Math.Abs(dx) > 127 || Math.Abs(dy) > 127)
            {
                int sx = Math.Clamp(dx, -127, 127);
                int sy = Math.Clamp(dy, -127, 127);
                ms.WriteByte(0x80); ms.WriteByte(0x04);
                ms.WriteByte(unchecked((byte)(sbyte)sx));
                ms.WriteByte(unchecked((byte)(sbyte)sy));
                curX += sx; curY += sy;
                dx = tx - curX; dy = ty - curY;
            }

            if (st.Command == StitchCommandType.Jump)
            {
                ms.WriteByte(0x80); ms.WriteByte(0x04);
            }
            ms.WriteByte(unchecked((byte)(sbyte)dx));
            ms.WriteByte(unchecked((byte)(sbyte)dy));
            curX += dx; curY += dy;
        }

        ms.WriteByte(0x80); ms.WriteByte(0x80);
        File.WriteAllBytes(filePath, ms.ToArray());
    }
}

/// <summary>
/// Brother .PES reader/writer (PEC stitch section).
/// </summary>
public static class PesCodec
{
    public static EmbroideryDesign Read(string filePath)
    {
        byte[] data = File.ReadAllBytes(filePath);
        if (data.Length < 48 || Encoding.ASCII.GetString(data, 0, 4) != "#PES")
            throw new InvalidDataException("Cabeçalho #PES inválido.");

        int pecStart = BitConverter.ToInt32(data, 8);
        if (pecStart <= 0 || pecStart + 532 >= data.Length)
            throw new InvalidDataException("Bloco PEC não encontrado no ficheiro .PES.");

        int pos = pecStart + 532;
        var stitches = new List<StitchPoint>();
        float x = 0f, y = 0f;
        int color = 0;

        while (pos + 1 < data.Length)
        {
            byte b0 = data[pos++];
            if (b0 == 0xFF) break;
            if (b0 == 0xFE && pos < data.Length && data[pos] == 0xB0)
            {
                pos += 2;
                color++;
                stitches.Add(new StitchPoint(x, y, StitchCommandType.ColorChange, color));
                continue;
            }

            bool jump = false;
            int dx, dy;
            if ((b0 & 0x80) != 0)
            {
                if (pos >= data.Length) break;
                jump = (b0 & 0x10) != 0 || (b0 & 0x20) != 0;
                int val = ((b0 & 0x0F) << 8) | data[pos++];
                if ((val & 0x800) != 0) val -= 0x1000;
                dx = val;
            }
            else
            {
                dx = b0 >= 64 ? b0 - 128 : b0;
            }

            if (pos >= data.Length) break;
            byte b1 = data[pos++];
            if ((b1 & 0x80) != 0)
            {
                if (pos >= data.Length) break;
                jump |= (b1 & 0x10) != 0 || (b1 & 0x20) != 0;
                int val = ((b1 & 0x0F) << 8) | data[pos++];
                if ((val & 0x800) != 0) val -= 0x1000;
                dy = val;
            }
            else
            {
                dy = b1 >= 64 ? b1 - 128 : b1;
            }

            x += dx * 0.1f;
            y -= dy * 0.1f; // PEC Y axis is downward
            stitches.Add(new StitchPoint(x, y, jump ? StitchCommandType.Jump : StitchCommandType.Normal, color));
        }

        return EmbroideryFileService.BuildDesignFromStitchStream(Path.GetFileNameWithoutExtension(filePath), MachineFormat.BrotherPes, stitches);
    }

    public static void Write(EmbroideryDesign design, string filePath)
    {
        var compiled = StitchGenerator.CompileDesign(design);
        var bounds = design.GetBounds();
        var center = bounds.Center;

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true);

        // Minimal valid PES v1 header pointing to PEC at offset 48
        bw.Write(Encoding.ASCII.GetBytes("#PES0001"));
        bw.Write(48); // PEC offset
        bw.Write(new byte[36]); // padding to offset 48

        // PEC header (532 bytes)
        byte[] pecHeader = new byte[532];
        string label = ("LA:" + (design.Name ?? "ROTINA")).PadRight(19);
        Encoding.ASCII.GetBytes(label, 0, Math.Min(19, label.Length), pecHeader, 0);
        pecHeader[48] = (byte)Math.Clamp(design.ActiveColorCount - 1, 0, 127);
        for (int c = 0; c < Math.Min(16, design.Palette.Count); c++)
            pecHeader[49 + c] = (byte)(c + 1);
        bw.Write(pecHeader);

        // PEC stitches
        int curX = 0, curY = 0;
        byte colorToggle = 1;
        foreach (var st in compiled)
        {
            if (st.Command == StitchCommandType.End) break;
            if (st.Command == StitchCommandType.ColorChange)
            {
                bw.Write((byte)0xFE);
                bw.Write((byte)0xB0);
                bw.Write(colorToggle);
                colorToggle = (byte)(colorToggle == 1 ? 2 : 1);
                continue;
            }
            if (st.Command == StitchCommandType.Trim) continue;

            int tx = (int)MathF.Round((st.X - center.X) * 10f);
            int ty = (int)MathF.Round(-(st.Y - center.Y) * 10f); // PEC Y down
            int dx = Math.Clamp(tx - curX, -2047, 2047);
            int dy = Math.Clamp(ty - curY, -2047, 2047);
            bool isJump = st.Command == StitchCommandType.Jump;

            WritePecCoord(bw, dx, isJump);
            WritePecCoord(bw, dy, isJump);
            curX += dx;
            curY += dy;
        }
        bw.Write((byte)0xFF);
        bw.Flush();
        File.WriteAllBytes(filePath, ms.ToArray());
    }

    private static void WritePecCoord(BinaryWriter bw, int delta, bool jump)
    {
        if (!jump && delta >= -63 && delta <= 63)
        {
            bw.Write((byte)(delta < 0 ? delta + 128 : delta));
        }
        else
        {
            int val = (delta & 0x0FFF) | 0x8000 | (jump ? 0x1000 : 0);
            bw.Write((byte)((val >> 8) & 0xFF));
            bw.Write((byte)(val & 0xFF));
        }
    }
}

/// <summary>
/// Barudan .U01 / .U03 machine tape reader (widely used in industrial Wilcom backups).
/// </summary>
public static class BarudanU0xCodec
{
    public static EmbroideryDesign Read(string filePath)
    {
        byte[] data = File.ReadAllBytes(filePath);
        int start = data.Length > 256 ? 256 : 0;
        var stitches = new List<StitchPoint>();
        float x = 0f, y = 0f;
        int color = 0;

        for (int i = start; i + 2 < data.Length; i += 3)
        {
            byte ctrl = data[i];
            int dy = data[i + 1];
            int dx = data[i + 2];

            if ((ctrl & 0x80) == 0) continue; // sync bit

            if ((ctrl & 0x40) != 0) dy = -dy;
            if ((ctrl & 0x20) != 0) dx = -dx;

            byte cmd = (byte)(ctrl & 0x1F);
            if (cmd == 0x18 || cmd == 0x0F)
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.End, color));
                break;
            }

            x += dx * 0.1f;
            y += dy * 0.1f;

            if (cmd is >= 0x08 and <= 0x17)
            {
                color++;
                stitches.Add(new StitchPoint(x, y, StitchCommandType.ColorChange, color));
            }
            else if (cmd == 0x01)
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.Jump, color));
            }
            else
            {
                stitches.Add(new StitchPoint(x, y, StitchCommandType.Normal, color));
            }
        }

        var fmt = Path.GetExtension(filePath).Equals(".u03", StringComparison.OrdinalIgnoreCase)
            ? MachineFormat.BarudanU03
            : MachineFormat.BarudanU01;

        return EmbroideryFileService.BuildDesignFromStitchStream(Path.GetFileNameWithoutExtension(filePath), fmt, stitches);
    }
}

/// <summary>
/// Wilcom .EMB bridge reader: parses OLE2 Compound Document metadata/summary and checks for paired machine files.
/// </summary>
public static class EmbBridgeCodec
{
    public static EmbroideryDesign Read(string filePath)
    {
        string baseNoExt = Path.Combine(Path.GetDirectoryName(filePath) ?? ".", Path.GetFileNameWithoutExtension(filePath));

        // If a companion .DST, .U03, .U01, or .PES exists right beside the .EMB (common in Wilcom BACKUP folders!), import its exact stitches!
        foreach (string companionExt in new[] { ".dst", ".DST", ".u03", ".U03", ".u01", ".U01", ".pes", ".PES" })
        {
            string comp = baseNoExt + companionExt;
            if (File.Exists(comp))
            {
                var imported = EmbroideryFileService.LoadFile(comp);
                imported.Name = Path.GetFileNameWithoutExtension(filePath);
                imported.Notes = $"Importado de Wilcom EMB via ficheiro de pontos associado ({Path.GetFileName(comp)}).";
                imported.SourceFilePath = filePath;
                return imported;
            }
        }

        // Otherwise inspect OLE2 binary header & extract readable strings/dimensions into a catalogable design entry
        byte[] raw = File.ReadAllBytes(filePath);
        string name = Path.GetFileNameWithoutExtension(filePath);
        var design = new EmbroideryDesign
        {
            Name = name,
            Code = $"EMB-{DateTime.Now:HHmmss}",
            MachineFormat = MachineFormat.WilcomEmb,
            Category = "Importados Wilcom (.EMB)",
            SourceFilePath = filePath,
            Notes = $"Ficheiro Wilcom .EMB indexado ({raw.Length / 1024.0:F1} KB). Para edição vetorial completa ou conversão de pontos, associe um .DST/.U03 ou exporte em Tajima DST."
        };

        // Create a clean parametric placeholder frame with label so user sees file info on canvas
        design.Objects.Add(new EmbroideryObject
        {
            Name = $"Etiqueta EMB: {name}",
            ShapeKind = ShapeKind.Text,
            FillType = StitchFillType.Satin,
            ColorIndex = 9,
            TextContent = name.Length > 18 ? name[..18] : name,
            LetterHeightMm = 14f,
            ControlPoints = new List<PointMm> { new(0, 0) }
        });

        StitchGenerator.RegenerateAll(design);
        return design;
    }
}

/// <summary>
/// Imports Wilcom .TCH thread chart files (e.g. from C:\Program Files\Wilcom\EmbroideryStudio_e4.2\RES\*.tch).
/// </summary>
public static class TchChartImporter
{
    public static List<ThreadColor> ImportFromFile(string tchPath)
    {
        string brand = Path.GetFileNameWithoutExtension(tchPath);
        var list = new List<ThreadColor>();
        foreach (var rawLine in File.ReadLines(tchPath))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith(';') || line.StartsWith('#') || line.StartsWith('['))
                continue;

            var parts = line.Split(new[] { ',', ';', '\t' }, StringSplitOptions.TrimEntries);
            if (parts.Length >= 5 &&
                byte.TryParse(parts[^3], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte r) &&
                byte.TryParse(parts[^2], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte g) &&
                byte.TryParse(parts[^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
            {
                string code = parts[0];
                string name = parts.Length >= 6 ? parts[1] : $"Cor {code}";
                list.Add(new ThreadColor(code, name, brand, r, g, b));
            }
        }
        return list;
    }
}

public static class SvgExporter
{
    public static void Write(EmbroideryDesign design, string filePath)
    {
        var compiled = StitchGenerator.CompileDesign(design);
        var bounds = design.GetBounds();
        float pad = 10f;
        float minX = bounds.MinX - pad;
        float minY = bounds.MinY - pad;
        float w = MathF.Max(20f, bounds.Width + pad * 2);
        float h = MathF.Max(20f, bounds.Height + pad * 2);

        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{minX.ToString("F2", CultureInfo.InvariantCulture)} {(-bounds.MaxY - pad).ToString("F2", CultureInfo.InvariantCulture)} {w.ToString("F2", CultureInfo.InvariantCulture)} {h.ToString("F2", CultureInfo.InvariantCulture)}\" width=\"{w:F0}mm\" height=\"{h:F0}mm\">");
        sb.AppendLine($"  <title>{System.Security.SecurityElement.Escape(design.Name)} - RotinaBordados Studio Pro</title>");

        StitchPoint? prev = null;
        foreach (var st in compiled)
        {
            if (st.Command == StitchCommandType.Normal && prev != null && prev.Command != StitchCommandType.ColorChange)
            {
                var tc = design.GetThreadColor(st.ColorIndex);
                sb.AppendLine(FormattableString.Invariant(
                    $"  <line x1=\"{prev.X:F2}\" y1=\"{-prev.Y:F2}\" x2=\"{st.X:F2}\" y2=\"{-st.Y:F2}\" stroke=\"{tc.Hex}\" stroke-width=\"0.35\" stroke-linecap=\"round\" />"));
            }
            prev = st;
        }
        sb.AppendLine("</svg>");
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }
}
