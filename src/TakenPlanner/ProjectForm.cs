using TakenPlanner.Core;

namespace TakenPlanner;

public class ProjectForm : Form
{
    private readonly ComboBox _customer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22 };
    private readonly TextBox _name = new() { Width = 380 };
    private readonly TextBox _desc = new() { Width = 380, Height = 110, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly CheckBox _archived = new() { Text = "Gearchiveerd (verbergen in de lijst)", AutoSize = true };

    public Project? Saved { get; private set; }

    public ProjectForm(TaskService service, User me, Project? existing, Guid? customerId = null)
    {
        Ui.SetupDialog(this, existing == null ? "Nieuw project" : "Project wijzigen");
        Guid? current = existing?.CustomerId ?? customerId;
        foreach (var c in service.Data.Customers.Where(c => !c.Archived || c.Id == current).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase))
            _customer.Items.Add(c);
        _customer.DrawItem += Ui.DrawCustomerItem;

        var newCustomer = new Button { Text = "+ Klant", AutoSize = true, MinimumSize = new Size(0, 28) };
        newCustomer.Click += (_, _) =>
        {
            using var f = new CustomerForm(service, null);
            if (f.ShowDialog(this) == DialogResult.OK && f.Saved != null)
            {
                _customer.Items.Add(f.Saved);
                _customer.SelectedItem = f.Saved;
            }
        };
        var customerRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        customerRow.Controls.Add(_customer);
        customerRow.Controls.Add(newCustomer);

        var grid = Ui.Grid();
        Ui.AddRow(grid, "Klant", customerRow);
        Ui.AddRow(grid, "Naam", _name);
        Ui.AddRow(grid, "Omschrijving", _desc);
        if (existing != null)
        {
            Ui.AddRow(grid, "", _archived);
            _name.Text = existing.Name;
            _desc.Text = existing.Description;
            _archived.Checked = existing.Archived;
            var info = new Label
            {
                AutoSize = true, ForeColor = Color.DimGray,
                Text = $"Aangemaakt op {existing.CreatedAt:dd-MM-yyyy} door {service.UserName(existing.CreatedBy)}"
            };
            Ui.AddRow(grid, "", info);
        }
        _customer.SelectedItem = _customer.Items.Cast<Customer>().FirstOrDefault(c => c.Id == current);
        if (_customer.SelectedIndex < 0 && _customer.Items.Count == 1) _customer.SelectedIndex = 0;

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () =>
        {
            if (_customer.SelectedItem is not Customer c) throw new InvalidOperationException("Kies een klant voor het project.");
            Saved = service.SaveProject(new Project
            {
                Id = existing?.Id ?? Guid.NewGuid(),
                CustomerId = c.Id,
                Name = _name.Text.Trim(),
                Description = _desc.Text.Trim(),
                Archived = _archived.Checked
            }, me.Id);
        }));
        Shown += (_, _) => (_customer.SelectedIndex < 0 ? (Control)_customer : _name).Focus();
    }
}
