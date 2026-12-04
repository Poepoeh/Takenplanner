using TakenPlanner.Core;

namespace TakenPlanner;

internal static class Ui
{
    public const string AppName = "Servicekantoor Schoonmaak Taakplanner";
    public static readonly Font BaseFont = BrandFonts.Regular(10F);

    // Huisstijl Servicekantoor Schoonmaak
    /// <summary>Fairclean-blauw #3366A1 (primaire kleur).</summary>
    public static readonly Color Accent = Color.FromArgb(0x33, 0x66, 0xA1);
    /// <summary>Lichtblauw #B5CBE4.</summary>
    public static readonly Color LightBlue = Color.FromArgb(0xB5, 0xCB, 0xE4);
    /// <summary>Marine #142B4A, voor tekst.</summary>
    public static readonly Color Navy = Color.FromArgb(0x14, 0x2B, 0x4A);
    /// <summary>Lichtgroen accent #93D58E.</summary>
    public static readonly Color Green = Color.FromArgb(0x93, 0xD5, 0x8E);
    /// <summary>Achtergrond van kolomkoppen.</summary>
    public static readonly Color HeaderBack = Color.FromArgb(0xE8, 0xEE, 0xF7);
    /// <summary>Achtergrond van een geselecteerde regel (lichte tint van lichtblauw).</summary>
    public static readonly Color SelectionBack = Color.FromArgb(0xD3, 0xE0, 0xF0);
    public static readonly Color OverdueBack = Color.FromArgb(253, 226, 226);
    public static readonly Color TodayBack = Color.FromArgb(255, 243, 205);
    public static readonly Color ClosedFore = Color.Gray;

    /// <summary>#RRGGBB naar Color; ongeldig wordt grijs.</summary>
    public static Color ColorOf(string? hex)
    {
        try { return ColorTranslator.FromHtml(hex ?? ""); }
        catch { return Color.SlateGray; }
    }

    /// <summary>Lichte tint van een kleur (voor achtergronden).</summary>
    public static Color Tint(Color c, double amount = 0.85) =>
        Color.FromArgb((int)(c.R + (255 - c.R) * amount), (int)(c.G + (255 - c.G) * amount), (int)(c.B + (255 - c.B) * amount));

    /// <summary>Tekent een klant (of project) in een ComboBox met een gekleurd vierkantje.</summary>
    public static void DrawCustomerItem(object? sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index >= 0 && sender is ComboBox cb)
        {
            var item = cb.Items[e.Index];
            string color = item switch { Customer c => c.Color, ColoredItem ci => ci.Color, _ => "" };
            var r = e.Bounds;
            if (color != "")
            {
                using var b = new SolidBrush(ColorOf(color));
                e.Graphics.FillRectangle(b, r.X + 4, r.Y + (r.Height - 12) / 2, 12, 12);
            }
            TextRenderer.DrawText(e.Graphics, Convert.ToString(item) ?? "", e.Font ?? BaseFont, new Rectangle(r.X + 22, r.Y, r.Width - 22, r.Height),
                (e.State & DrawItemState.Selected) != 0 ? SystemColors.HighlightText : SystemColors.ControlText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        }
        e.DrawFocusRectangle();
    }

    /// <summary>Het stempel-logo van Servicekantoor Schoonmaak (96 punten, meegeschaald met de schermresolutie), of null.</summary>
    public static PictureBox? Logo()
    {
        try
        {
            using var stream = typeof(Ui).Assembly.GetManifestResourceStream("TakenPlanner.Assets.logo-stempel@2x.png");
            if (stream == null) return null;
            using var source = Image.FromStream(stream);
            float scale;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            int size = Math.Max(48, (int)Math.Round(96 * scale));
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, size, size);
            }
            return new PictureBox
            {
                Image = bmp,
                SizeMode = PictureBoxSizeMode.AutoSize,
                Anchor = AnchorStyles.None,
                Margin = new Padding(3, 0, 3, 8),
                AccessibleName = "Servicekantoor Schoonmaak",
            };
        }
        catch
        {
            return null;
        }
    }

    public static void Error(string msg) =>
        MessageBox.Show(msg, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void Info(string msg) =>
        MessageBox.Show(msg, AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(string msg) =>
        MessageBox.Show(msg, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Voert een actie uit en toont een foutmelding in plaats van te crashen.</summary>
    public static bool Try(Action a)
    {
        try { a(); return true; }
        catch (Exception ex) { Error(ex.Message); return false; }
    }

    public static void SetupDialog(Form f, string title)
    {
        f.Text = title;
        f.Font = BaseFont;
        f.AutoScaleMode = AutoScaleMode.Font;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = false;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        f.StartPosition = FormStartPosition.CenterParent;
        f.AutoSize = true;
        f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        f.Padding = new Padding(12);
        try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
    }

    public static TableLayoutPanel Grid(int columns = 2)
    {
        var t = new TableLayoutPanel
        {
            ColumnCount = columns,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        for (int i = 0; i < columns; i++)
            t.ColumnStyles.Add(new ColumnStyle(i == columns - 1 ? SizeType.Percent : SizeType.AutoSize, 100));
        return t;
    }

    public static Label Label(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 8, 8, 3)
    };

    public static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(Label(label));
        c.Margin = new Padding(3, 4, 3, 4);
        t.Controls.Add(c);
    }

    /// <summary>OK/Annuleren-knoppen rechts onderin.</summary>
    public static FlowLayoutPanel Buttons(Form f, string okText, Action? onOk)
    {
        var ok = new Button { Text = okText, AutoSize = true, MinimumSize = new Size(100, 32) };
        var cancel = new Button { Text = "Annuleren", AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            if (onOk == null) { f.DialogResult = DialogResult.OK; return; }
            if (Try(onOk)) f.DialogResult = DialogResult.OK;
        };
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        var p = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 10, 0, 0)
        };
        p.Controls.Add(cancel);
        p.Controls.Add(ok);
        return p;
    }

    /// <summary>Eenvoudige invoervraag. Geeft null bij Annuleren. <paramref name="validate"/> mag een fout gooien.</summary>
    public static string? Prompt(IWin32Window owner, string title, string question, string value, Action<string>? validate = null)
    {
        using var f = new Form();
        SetupDialog(f, title);
        var box = new TextBox { Width = 160, Text = value };
        var grid = Grid();
        var q = new Label { Text = question, AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(3, 0, 3, 8) };
        grid.Controls.Add(q);
        grid.SetColumnSpan(q, 2);
        AddRow(grid, "Tijd", box);
        WrapDialog(f, grid, Buttons(f, "Opslaan", () => validate?.Invoke(box.Text)));
        f.Shown += (_, _) => { box.Focus(); box.SelectAll(); };
        return f.ShowDialog(owner) == DialogResult.OK ? box.Text : null;
    }

    public static Form WrapDialog(Form f, Control body, FlowLayoutPanel buttons)
    {
        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(12, 12) };
        root.Controls.Add(body);
        root.Controls.Add(buttons);
        f.Controls.Add(root);
        return f;
    }
}

/// <summary>Keuze-item met tekst en kleur, voor lijsten met klanten en projecten.</summary>
internal sealed record ColoredItem(object? Value, string Text, string Color)
{
    public override string ToString() => Text;
}
