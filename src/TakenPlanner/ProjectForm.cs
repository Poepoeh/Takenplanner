using TakenPlanner.Core;

namespace TakenPlanner;

public class ProjectForm : Form
{
    private readonly TextBox _name = new() { Width = 380 };
    private readonly TextBox _desc = new() { Width = 380, Height = 110, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly CheckBox _archived = new() { Text = "Gearchiveerd (verbergen in de lijst)", AutoSize = true };

    public ProjectForm(TaskService service, User me, Project? existing)
    {
        Ui.SetupDialog(this, existing == null ? "Nieuw project" : "Project wijzigen");
        var grid = Ui.Grid();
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
        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () =>
        {
            var p = new Project
            {
                Id = existing?.Id ?? Guid.NewGuid(),
                Name = _name.Text.Trim(),
                Description = _desc.Text.Trim(),
                Archived = _archived.Checked
            };
            service.SaveProject(p, me.Id);
        }));
    }
}
