using System.Drawing;
using System.Windows.Forms;

namespace RotinaBordados.App.UI;

public static class StudioTheme
{
    public static readonly Color BgDeep = Color.FromArgb(15, 23, 42);        // #0F172A Midnight Navy
    public static readonly Color BgSurface = Color.FromArgb(26, 35, 53);     // #1A2335 Slate Panel
    public static readonly Color BgElevated = Color.FromArgb(36, 48, 71);    // #243047 Card / Header
    public static readonly Color BgInput = Color.FromArgb(19, 27, 44);       // Input background
    public static readonly Color BorderSubtle = Color.FromArgb(51, 65, 85);  // #334155
    public static readonly Color GoldAccent = Color.FromArgb(212, 175, 55);  // #D4AF37 Metallic Gold
    public static readonly Color GoldBright = Color.FromArgb(245, 198, 84);
    public static readonly Color RoseAccent = Color.FromArgb(236, 72, 153);  // #EC4899
    public static readonly Color EmeraldAccent = Color.FromArgb(16, 185, 129);// #10B981
    public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
    public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

    public static readonly Font FontBody = new("Segoe UI", 9.2f, FontStyle.Regular);
    public static readonly Font FontBold = new("Segoe UI", 9.2f, FontStyle.Bold);
    public static readonly Font FontSmall = new("Segoe UI", 8.2f, FontStyle.Regular);
    public static readonly Font FontHeading = new("Segoe UI", 11f, FontStyle.Bold);
    public static readonly Font FontBrand = new("Segoe UI", 12.5f, FontStyle.Bold);

    public static Button CreatePrimaryButton(string text, int width = 135, int height = 32)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = GoldAccent,
            ForeColor = BgDeep,
            Font = FontBold,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = GoldBright;
        return btn;
    }

    public static Button CreateSecondaryButton(string text, int width = 130, int height = 30)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgElevated,
            ForeColor = TextPrimary,
            Font = FontBody,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = BorderSubtle;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 68, 98);
        return btn;
    }

    public static void StyleDataGrid(DataGridView grid)
    {
        grid.BackgroundColor = BgSurface;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = BorderSubtle;
        grid.EnableHeadersVisualStyles = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.ColumnHeadersHeight = 34;
        grid.RowTemplate.Height = 32;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgDeep,
            ForeColor = GoldBright,
            Font = FontBold,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgSurface,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(58, 76, 112),
            SelectionForeColor = Color.White,
            Font = FontBody,
            Padding = new Padding(4, 2, 4, 2)
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(31, 41, 61),
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(58, 76, 112),
            SelectionForeColor = Color.White
        };
    }

    public static ToolStripProfessionalRenderer CreateDarkRenderer() => new(new DarkColorTable());

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => BgDeep;
        public override Color MenuStripGradientEnd => BgDeep;
        public override Color ToolStripGradientBegin => BgSurface;
        public override Color ToolStripGradientMiddle => BgSurface;
        public override Color ToolStripGradientEnd => BgSurface;
        public override Color ToolStripDropDownBackground => BgSurface;
        public override Color ImageMarginGradientBegin => BgSurface;
        public override Color ImageMarginGradientMiddle => BgSurface;
        public override Color ImageMarginGradientEnd => BgSurface;
        public override Color MenuItemSelected => BgElevated;
        public override Color MenuItemSelectedGradientBegin => BgElevated;
        public override Color MenuItemSelectedGradientEnd => BgElevated;
        public override Color MenuItemBorder => GoldAccent;
        public override Color MenuItemPressedGradientBegin => BgElevated;
        public override Color MenuItemPressedGradientEnd => BgElevated;
        public override Color ToolStripBorder => BorderSubtle;
        public override Color SeparatorDark => BorderSubtle;
        public override Color SeparatorLight => BgElevated;
        public override Color ButtonSelectedHighlight => BgElevated;
        public override Color ButtonSelectedBorder => GoldAccent;
        public override Color ButtonCheckedGradientBegin => Color.FromArgb(72, 60, 24);
        public override Color ButtonCheckedGradientEnd => Color.FromArgb(72, 60, 24);
    }
}
