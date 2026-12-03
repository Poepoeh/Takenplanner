using TakenPlanner.Core;

namespace TakenPlanner;

/// <summary>Klant aanmaken of wijzigen, met een eigen kleur die ook voor de projecten van de klant gebruikt wordt.</summary>
public class CustomerForm : Form
{
    private readonly TextBox _name = new() { Width = 380 };
    private readonly TextBox _desc = new() { Width = 380, Height = 80, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly CheckBox _archived = new() { Text = "Gearchiveerd (verbergen in de lijst)", AutoSize = true };
    private readonly FlowLayoutPanel _swatches = new() { AutoSize = true, WrapContents = true, MaximumSize = new Size(400, 0), Margin = Padding.Empty };
    private readonly Panel _preview = new() { Size = new Size(380, 30), BorderStyle = BorderStyle.FixedSingle };
    private string _color;

    public Customer? Saved { get; private set; }

    public CustomerForm(TaskService service, Customer? existing)
    {
        Ui.SetupDialog(this, existing == null ? "Nieuwe klant" : "Klant wijzigen");
        _color = existing?.Color ?? service.NextCustomerColor();

        foreach (var hex in Customer.Palette)
        {
            var b = new Button { Size = new Size(30, 30), FlatStyle = FlatStyle.Flat, BackColor = Ui.ColorOf(hex), Tag = hex, Margin = new Padding(2), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = SystemColors.ControlDark;
            b.Click += (_, _) => SetColor((string)b.Tag!);
            _swatches.Controls.Add(b);
        }
        var more = new Button { Text = "Andere kleur…", AutoSize = true, MinimumSize = new Size(0, 30), Margin = new Padding(6, 2, 2, 2) };
        more.Click += (_, _) =>
        {
            using var dlg = new ColorDialog { Color = Ui.ColorOf(_color), FullOpen = true };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                SetColor($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
        };
        _swatches.Controls.Add(more);
        _preview.Paint += (_, e) =>
        {
            var c = Ui.ColorOf(_color);
            using var bar = new SolidBrush(c);
            e.Graphics.FillRectangle(bar, 0, 0, 8, _preview.Height);
            TextRenderer.DrawText(e.Graphics, string.IsNullOrWhiteSpace(_name.Text) ? "Voorbeeld" : _name.Text.Trim(), Ui.BaseFont,
                new Rectangle(14, 0, _preview.Width - 16, _preview.Height), c, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        _name.TextChanged += (_, _) => _preview.Invalidate();

        var grid = Ui.Grid();
        Ui.AddRow(grid, "Naam", _name);
        Ui.AddRow(grid, "Omschrijving", _desc);
        Ui.AddRow(grid, "Kleur", _swatches);
        Ui.AddRow(grid, "", _preview);
        Ui.AddRow(grid, "", new Label { Text = "De projecten van deze klant krijgen dezelfde kleur.", AutoSize = true, ForeColor = Color.DimGray });
        if (existing != null)
        {
            Ui.AddRow(grid, "", _archived);
            _name.Text = existing.Name;
            _desc.Text = existing.Description;
            _archived.Checked = existing.Archived;
        }
        SetColor(_color);

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () =>
        {
            Saved = service.SaveCustomer(new Customer
            {
                Id = existing?.Id ?? Guid.NewGuid(),
                Name = _name.Text.Trim(),
                Description = _desc.Text.Trim(),
                Color = _color,
                Archived = _archived.Checked
            });
        }));
    }

    private void SetColor(string hex)
    {
        _color = hex.ToUpperInvariant();
        foreach (Control c in _swatches.Controls)
            if (c is Button { Tag: string h } b)
            {
                bool sel = string.Equals(h, _color, StringComparison.OrdinalIgnoreCase);
                b.FlatAppearance.BorderSize = sel ? 3 : 1;
                b.FlatAppearance.BorderColor = sel ? Color.Black : SystemColors.ControlDark;
                b.Text = sel ? "✔" : "";
                b.ForeColor = Color.White;
            }
        _preview.Invalidate();
    }
}
