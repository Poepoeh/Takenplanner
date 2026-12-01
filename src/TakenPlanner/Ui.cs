namespace TakenPlanner;

internal static class Ui
{
    public const string AppName = "TakenPlanner";
    public static readonly Font BaseFont = new("Segoe UI", 10F);
    public static readonly Color Accent = Color.FromArgb(0, 102, 153);
    public static readonly Color OverdueBack = Color.FromArgb(253, 226, 226);
    public static readonly Color TodayBack = Color.FromArgb(255, 243, 205);
    public static readonly Color ClosedFore = Color.Gray;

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

    public static Form WrapDialog(Form f, Control body, FlowLayoutPanel buttons)
    {
        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(12, 12) };
        root.Controls.Add(body);
        root.Controls.Add(buttons);
        f.Controls.Add(root);
        return f;
    }
}
