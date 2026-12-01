using TakenPlanner.Core;

namespace TakenPlanner;

public class CompleteForm : Form
{
    private readonly TextBox _note = new() { Width = 380, Height = 80, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly DateTimePicker _when = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd-MM-yyyy HH:mm", Width = 200 };

    public string Note => _note.Text;
    public DateTime CompletedAt => _when.Value;

    public CompleteForm(TaskItem t, string assignedTo)
    {
        Ui.SetupDialog(this, "Taak gereed melden");
        _when.Value = DateTime.Now;
        _when.MaxDate = DateTime.Now.AddMinutes(5);

        var grid = Ui.Grid();
        var title = new Label { Text = t.Title, AutoSize = true, Font = new Font("Segoe UI Semibold", 12F), MaximumSize = new Size(500, 0), Margin = new Padding(3, 0, 3, 8) };
        grid.Controls.Add(title);
        grid.SetColumnSpan(title, 2);
        Ui.AddRow(grid, "Gepland voor", new Label { Text = t.DueDate.ToString("dddd d MMMM yyyy"), AutoSize = true });
        Ui.AddRow(grid, "Toegewezen aan", new Label { Text = assignedTo, AutoSize = true });
        Ui.AddRow(grid, "Herhaling", new Label { Text = t.Recurrence.Describe(), AutoSize = true });
        Ui.AddRow(grid, "Gereed op", _when);
        Ui.AddRow(grid, "Opmerking", _note);

        string after;
        if (!t.Recurrence.IsRecurring) after = "Na gereedmelding is deze eenmalige taak afgerond.";
        else
        {
            var basis = t.Recurrence.Mode == RecurrenceMode.AfterCompletion ? DateTime.Today : t.DueDate;
            var next = t.Recurrence.Next(basis);
            after = next.HasValue ? $"De taak komt daarna terug op {next.Value:dddd d MMMM yyyy}." : "Dit is de laatste keer in de reeks; de taak wordt daarna afgerond.";
        }
        Ui.AddRow(grid, "", new Label { Text = after, AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(400, 0) });

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "✔ Gereed melden", null));
        Shown += (_, _) => _note.Focus();
    }
}
