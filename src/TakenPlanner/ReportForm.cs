using System.Text;
using TakenPlanner.Core;

namespace TakenPlanner;

/// <summary>Urenoverzicht per maand: totalen per klant/project, alle gereedmeldingen en export naar CSV (Excel).</summary>
public class ReportForm : Form
{
    private readonly TaskService _service;
    private readonly DateTimePicker _month = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "MMMM yyyy", ShowUpDown = true, Width = 170 };
    private readonly ComboBox _customer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22 };
    private readonly Label _totals = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 11F), Margin = new Padding(3, 8, 3, 6) };
    private readonly Panel _chart = new() { Dock = DockStyle.Fill, Height = 130, Margin = new Padding(3, 0, 3, 6) };
    private readonly DataGridView _groups = Grid();
    private readonly DataGridView _rows = Grid();
    private MonthTotal[] _year = Array.Empty<MonthTotal>();

    public ReportForm(TaskService service)
    {
        _service = service;
        Text = "Urenoverzicht";
        Font = Ui.BaseFont;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1100, 760);
        MinimumSize = new Size(760, 520);
        ShowInTaskbar = false;
        MinimizeBox = false;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        _month.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _customer.Items.Add(new ColoredItem(null, "Alle klanten", ""));
        foreach (var c in service.Data.Customers.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase))
            _customer.Items.Add(new ColoredItem(c.Id, c.Name + (c.Archived ? " (archief)" : ""), c.Color));
        _customer.SelectedIndex = 0;
        _customer.DrawItem += Ui.DrawCustomerItem;

        var prev = new Button { Text = "◀", Width = 36, Height = 30 };
        var next = new Button { Text = "▶", Width = 36, Height = 30 };
        prev.Click += (_, _) => _month.Value = _month.Value.AddMonths(-1);
        next.Click += (_, _) => _month.Value = _month.Value.AddMonths(1);
        var export = new Button { Text = "Exporteren naar Excel (CSV)…", AutoSize = true, MinimumSize = new Size(0, 32), Margin = new Padding(16, 3, 3, 3) };
        export.Click += (_, _) => Export();
        var close = new Button { Text = "Sluiten", AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        CancelButton = close;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        bar.Controls.Add(new Label { Text = "Maand:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
        bar.Controls.Add(prev);
        bar.Controls.Add(_month);
        bar.Controls.Add(next);
        bar.Controls.Add(new Label { Text = "Klant:", AutoSize = true, Margin = new Padding(16, 8, 3, 3) });
        bar.Controls.Add(_customer);
        bar.Controls.Add(export);

        _groups.Columns.AddRange(
            Col("GCustomer", "Klant", 120), Col("GProject", "Project", 120),
            Col("GCount", "Aantal keer", 50, right: true), Col("GEst", "Geschat", 50, right: true), Col("GWorked", "Gewerkt", 50, right: true));
        _rows.Columns.AddRange(
            Col("RDate", "Gereed op", 70), Col("RCustomer", "Klant", 100), Col("RProject", "Project", 100), Col("RTask", "Taak", 150),
            Col("RBy", "Door", 70), Col("REst", "Geschat", 45, right: true), Col("RWorked", "Gewerkt", 45, right: true), Col("RNote", "Opmerking", 140));
        _groups.CellPainting += PaintColorBar;
        _rows.CellPainting += PaintColorBar;

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_groups);
        split.Panel2.Controls.Add(_rows);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(close);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(bar);
        root.Controls.Add(_chart);
        root.Controls.Add(_totals);
        root.Controls.Add(split);
        root.Controls.Add(bottom);
        Controls.Add(root);

        _chart.Paint += PaintChart;
        _chart.MouseClick += (_, e) =>
        {
            int m = MonthAt(e.X);
            if (m >= 1) _month.Value = new DateTime(_month.Value.Year, m, 1);
        };
        _chart.Resize += (_, _) => _chart.Invalidate();
        _chart.Cursor = Cursors.Hand;
        _month.ValueChanged += (_, _) => Fill();
        _customer.SelectedIndexChanged += (_, _) => Fill();
        Load += (_, _) => split.SplitterDistance = Math.Max(120, split.Height / 3);
        Fill();
    }

    private Guid? CustomerId => (_customer.SelectedItem as ColoredItem)?.Value as Guid?;

    private static DataGridView Grid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize, EnableHeadersVisualStyles = false,
        };
        g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 10F);
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(235, 240, 245);
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(204, 228, 247);
        g.DefaultCellStyle.SelectionForeColor = Color.Black;
        g.RowTemplate.Height = 28;
        return g;
    }

    private static DataGridViewTextBoxColumn Col(string name, string header, float weight, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        return c;
    }

    private void Fill()
    {
        int y = _month.Value.Year, m = _month.Value.Month;
        var list = _service.CompletionsInMonth(y, m, CustomerId);
        _year = _service.YearTotals(y, CustomerId);

        int worked = list.Sum(c => c.WorkedMinutes ?? 0), est = list.Sum(c => c.EstimatedMinutes ?? 0);
        int missing = list.Count(c => c.WorkedMinutes == null);
        _totals.Text = list.Count == 0
            ? $"{_month.Value:MMMM yyyy}: geen gereedmeldingen."
            : $"{_month.Value:MMMM yyyy}:  gewerkt {TimeFormat.Format(worked)} uur   ·   geschat {TimeFormat.Format(est)} uur   ·   {list.Count}× gereed gemeld" +
              (missing > 0 ? $"   ·   {missing}× zonder gewerkte tijd" : "");

        _groups.Rows.Clear();
        foreach (var g in list.GroupBy(c => (Customer: _service.CustomerNameOf(c), Project: _service.ProjectNameOf(c)))
                     .OrderBy(g => g.Key.Customer, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Key.Project, StringComparer.CurrentCultureIgnoreCase))
        {
            int i = _groups.Rows.Add(g.Key.Customer, g.Key.Project, g.Count(),
                TimeFormat.Format(g.Sum(c => c.EstimatedMinutes ?? 0)), TimeFormat.Format(g.Sum(c => c.WorkedMinutes ?? 0)));
            _groups.Rows[i].Tag = _service.CustomerColorOf(g.First());
        }
        if (list.Count > 0)
        {
            int i = _groups.Rows.Add("Totaal", "", list.Count, TimeFormat.Format(est), TimeFormat.Format(worked));
            _groups.Rows[i].DefaultCellStyle.Font = new Font("Segoe UI Semibold", 10F);
        }

        _rows.Rows.Clear();
        foreach (var c in list)
        {
            int i = _rows.Rows.Add(c.CompletedAt.ToString("ddd dd-MM-yyyy"), _service.CustomerNameOf(c), _service.ProjectNameOf(c), _service.TaskTitleOf(c),
                _service.UserName(c.CompletedBy), c.EstimatedMinutes.HasValue ? TimeFormat.Format(c.EstimatedMinutes) : "",
                c.WorkedMinutes.HasValue ? TimeFormat.Format(c.WorkedMinutes) : "–", c.Note);
            _rows.Rows[i].Tag = _service.CustomerColorOf(c);
        }
        _chart.Invalidate();
    }

    /// <summary>Gekleurd streepje van de klant links in de eerste kolom.</summary>
    private static void PaintColorBar(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || sender is not DataGridView g || g.Rows[e.RowIndex].Tag is not string hex) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
        using var b = new SolidBrush(Ui.ColorOf(hex));
        e.Graphics!.FillRectangle(b, e.CellBounds.X, e.CellBounds.Y + 3, 5, e.CellBounds.Height - 6);
        e.Handled = true;
    }

    private Rectangle ChartArea => new(40, 8, Math.Max(10, _chart.Width - 50), Math.Max(10, _chart.Height - 30));

    private int MonthAt(int x)
    {
        var a = ChartArea;
        if (x < a.Left || x >= a.Right) return 0;
        return Math.Clamp((x - a.Left) * 12 / a.Width + 1, 1, 12);
    }

    private void PaintChart(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(SystemColors.Window);
        var a = ChartArea;
        int max = Math.Max(60, _year.Length == 0 ? 0 : _year.Max(t => Math.Max(t.WorkedMinutes, t.EstimatedMinutes)));
        int maxHours = (int)Math.Ceiling(max / 60.0);
        using var small = new Font("Segoe UI", 8.5F);
        using var grid = new Pen(Color.FromArgb(225, 228, 232));
        TextRenderer.DrawText(g, $"{maxHours} u", small, new Rectangle(0, a.Top - 6, 36, 14), Color.Gray, TextFormatFlags.Right);
        TextRenderer.DrawText(g, "0", small, new Rectangle(0, a.Bottom - 7, 36, 14), Color.Gray, TextFormatFlags.Right);
        g.DrawLine(grid, a.Left, a.Top, a.Right, a.Top);
        g.DrawLine(grid, a.Left, a.Bottom, a.Right, a.Bottom);

        float slot = a.Width / 12f;
        var monthNames = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames;
        for (int i = 0; i < _year.Length; i++)
        {
            var t = _year[i];
            bool sel = t.Month == _month.Value.Month;
            float x = a.Left + i * slot;
            if (sel)
                using (var hb = new SolidBrush(Color.FromArgb(232, 242, 250))) g.FillRectangle(hb, x, a.Top, slot, a.Height + 22);
            float bw = Math.Max(4, slot * 0.28f);
            float he = a.Height * t.EstimatedMinutes / (float)(maxHours * 60);
            float hw = a.Height * t.WorkedMinutes / (float)(maxHours * 60);
            using (var eb = new SolidBrush(Color.FromArgb(190, 205, 220))) g.FillRectangle(eb, x + slot / 2 - bw - 1, a.Bottom - he, bw, he);
            using (var wb = new SolidBrush(Ui.Accent)) g.FillRectangle(wb, x + slot / 2 + 1, a.Bottom - hw, bw, hw);
            TextRenderer.DrawText(g, monthNames[i], small, new Rectangle((int)x, a.Bottom + 3, (int)slot, 16),
                sel ? Ui.Accent : Color.DimGray, TextFormatFlags.HorizontalCenter);
            if (t.WorkedMinutes > 0)
                TextRenderer.DrawText(g, TimeFormat.Format(t.WorkedMinutes), small, new Rectangle((int)x, (int)(a.Bottom - hw) - 15, (int)slot, 14),
                    Color.DimGray, TextFormatFlags.HorizontalCenter);
        }
        using var legend = new Font("Segoe UI", 8.5F);
        TextRenderer.DrawText(g, $"{_month.Value.Year}:  ■ gewerkt   ■ geschat   (klik op een maand)", legend, new Point(a.Left + 4, 0), Color.Gray);
    }

    private void Export()
    {
        int y = _month.Value.Year, m = _month.Value.Month;
        var customer = _customer.SelectedItem as ColoredItem;
        string suffix = CustomerId == null ? "" : "-" + string.Concat(customer!.Text.Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
        using var dlg = new SaveFileDialog
        {
            Title = "Urenoverzicht opslaan",
            Filter = "CSV voor Excel (*.csv)|*.csv",
            FileName = $"uren-{y:D4}-{m:D2}{suffix}.csv",
            OverwritePrompt = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (Ui.Try(() => File.WriteAllText(dlg.FileName, _service.MonthCsv(y, m, CustomerId), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))))
            Ui.Info($"Opgeslagen:\n{dlg.FileName}\n\nDit bestand opent u met Excel.");
    }
}
