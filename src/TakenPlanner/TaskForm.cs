using System.Globalization;
using TakenPlanner.Core;

namespace TakenPlanner;

public class TaskForm : Form
{
    private static readonly DayOfWeek[] WeekOrder =
        { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };

    private readonly TaskService _service;
    private readonly TaskItem? _existing;

    private readonly TextBox _title = new() { Width = 420 };
    private readonly TextBox _desc = new() { Width = 420, Height = 80, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly ComboBox _project = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22 };
    private readonly TextBox _estimated = new() { Width = 100 };
    private readonly ComboBox _assigned = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly DateTimePicker _due = new() { Format = DateTimePickerFormat.Long, Width = 300 };
    private readonly ComboBox _type = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly NumericUpDown _interval = new() { Minimum = 1, Maximum = 365, Value = 1, Width = 70 };
    private readonly Label _unit = new() { AutoSize = true, Margin = new Padding(3, 7, 3, 3) };
    private readonly FlowLayoutPanel _intervalRow = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
    private readonly FlowLayoutPanel _daysRow = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
    private readonly CheckBox[] _days = new CheckBox[7];
    private readonly RadioButton _fixed = new() { Text = "Vast schema (vanaf de geplande datum)", AutoSize = true, Checked = true };
    private readonly RadioButton _after = new() { Text = "Opnieuw plannen vanaf de datum van gereedmelding", AutoSize = true };
    private readonly FlowLayoutPanel _modeRow = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = Padding.Empty };
    private readonly CheckBox _hasEnd = new() { Text = "Herhalen tot en met", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly DateTimePicker _end = new() { Format = DateTimePickerFormat.Short, Width = 140, Enabled = false };
    private readonly FlowLayoutPanel _endRow = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
    private readonly Label _preview = new() { AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(440, 0) };
    private readonly List<Control> _recurringRows = new();

    public TaskForm(TaskService service, User me, TaskItem? existing, Guid? projectId)
    {
        _service = service;
        _existing = existing;
        Ui.SetupDialog(this, existing == null ? "Nieuwe taak" : "Taak wijzigen");

        foreach (var p in service.Data.Projects.Where(p => !p.Archived || p.Id == projectId)
                     .OrderBy(p => service.CustomerOf(p)?.Name ?? "", StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var c = service.CustomerOf(p);
            _project.Items.Add(new ColoredItem(p, $"{c?.Name ?? "?"} / {p.Name}", c?.Color ?? ""));
        }
        _project.DrawItem += Ui.DrawCustomerItem;
        _assigned.Items.Add("Iedereen");
        foreach (var u in service.ActiveUsers) _assigned.Items.Add(u);
        _type.Items.AddRange(new object[] { "Eenmalig", "Dagelijks", "Wekelijks", "Maandelijks", "Jaarlijks" });

        var nl = CultureInfo.CurrentCulture.DateTimeFormat;
        for (int i = 0; i < 7; i++)
        {
            _days[i] = new CheckBox { Text = nl.GetAbbreviatedDayName(WeekOrder[i]), AutoSize = true, Tag = WeekOrder[i], Margin = new Padding(3, 3, 6, 3) };
            _days[i].CheckedChanged += (_, _) => UpdatePreview();
            _daysRow.Controls.Add(_days[i]);
        }
        _intervalRow.Controls.Add(new Label { Text = "Elke", AutoSize = true, Margin = new Padding(0, 7, 3, 3) });
        _intervalRow.Controls.Add(_interval);
        _intervalRow.Controls.Add(_unit);
        _modeRow.Controls.Add(_fixed);
        _modeRow.Controls.Add(_after);
        _endRow.Controls.Add(_hasEnd);
        _endRow.Controls.Add(_end);

        var grid = Ui.Grid();
        Ui.AddRow(grid, "Titel", _title);
        Ui.AddRow(grid, "Omschrijving", _desc);
        Ui.AddRow(grid, "Klant / project", _project);
        Ui.AddRow(grid, "Toegewezen aan", _assigned);
        Ui.AddRow(grid, existing == null ? "Eerste datum" : "Volgende datum", _due);
        var estRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        estRow.Controls.Add(_estimated);
        estRow.Controls.Add(new Label { Text = "uu:mm per keer, bv. 1:30 of 1,5 (mag leeg)", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(6, 7, 3, 3) });
        Ui.AddRow(grid, "Geschatte tijd", estRow);
        var sep = new Label { BorderStyle = BorderStyle.Fixed3D, Height = 2, Dock = DockStyle.Fill, Margin = new Padding(3, 10, 3, 6) };
        grid.Controls.Add(sep);
        grid.SetColumnSpan(sep, 2);
        Ui.AddRow(grid, "Terugkeerpatroon", _type);
        AddRecurringRow(grid, "Interval", _intervalRow);
        AddRecurringRow(grid, "Op de dagen", _daysRow);
        AddRecurringRow(grid, "Planning", _modeRow);
        AddRecurringRow(grid, "Einde", _endRow);
        Ui.AddRow(grid, "Voorbeeld", _preview);

        // Waarden invullen
        if (existing != null)
        {
            _title.Text = existing.Title;
            _desc.Text = existing.Description;
            _estimated.Text = existing.EstimatedMinutes.HasValue ? TimeFormat.Format(existing.EstimatedMinutes) : "";
            _due.Value = existing.DueDate.Date;
            var r = existing.Recurrence;
            _type.SelectedIndex = (int)r.Type;
            _interval.Value = Math.Clamp(r.Interval, 1, 365);
            foreach (var cb in _days) cb.Checked = r.DaysOfWeek.Contains((DayOfWeek)cb.Tag!);
            _after.Checked = r.Mode == RecurrenceMode.AfterCompletion;
            _hasEnd.Checked = r.EndDate.HasValue;
            if (r.EndDate.HasValue) _end.Value = r.EndDate.Value;
        }
        else
        {
            _due.Value = DateTime.Today;
            _type.SelectedIndex = 0;
            _end.Value = DateTime.Today.AddYears(1);
        }
        _project.SelectedItem = _project.Items.Cast<ColoredItem>().FirstOrDefault(i => ((Project)i.Value!).Id == projectId);
        if (_project.SelectedIndex < 0 && _project.Items.Count > 0) _project.SelectedIndex = 0;
        _assigned.SelectedItem = existing?.AssignedUserId is Guid uid
            ? _assigned.Items.OfType<User>().FirstOrDefault(u => u.Id == uid) ?? (object)"Iedereen"
            : "Iedereen";
        if (existing == null) _assigned.SelectedItem = _assigned.Items.OfType<User>().FirstOrDefault(u => u.Id == me.Id);

        _type.SelectedIndexChanged += (_, _) => UpdateVisibility();
        _interval.ValueChanged += (_, _) => UpdatePreview();
        _due.ValueChanged += (_, _) => UpdatePreview();
        _after.CheckedChanged += (_, _) => UpdatePreview();
        _hasEnd.CheckedChanged += (_, _) => { _end.Enabled = _hasEnd.Checked; UpdatePreview(); };
        _end.ValueChanged += (_, _) => UpdatePreview();
        UpdateVisibility();

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () => Save(me)));
    }

    private void AddRecurringRow(TableLayoutPanel grid, string label, Control c)
    {
        var l = Ui.Label(label);
        grid.Controls.Add(l);
        c.Margin = new Padding(3, 4, 3, 4);
        grid.Controls.Add(c);
        _recurringRows.Add(l);
        _recurringRows.Add(c);
    }

    private RecurrenceType SelectedType => (RecurrenceType)Math.Max(0, _type.SelectedIndex);

    private void UpdateVisibility()
    {
        var t = SelectedType;
        bool rec = t != RecurrenceType.None;
        foreach (var c in _recurringRows) c.Visible = rec;
        bool weekly = t == RecurrenceType.Weekly;
        _daysRow.Visible = weekly;
        _recurringRows[_recurringRows.IndexOf(_daysRow) - 1].Visible = weekly;
        UpdatePreview();
    }

    private Recurrence BuildRecurrence()
    {
        var t = SelectedType;
        var r = new Recurrence
        {
            Type = t,
            Interval = (int)_interval.Value,
            Mode = _after.Checked ? RecurrenceMode.AfterCompletion : RecurrenceMode.FixedSchedule,
            EndDate = t != RecurrenceType.None && _hasEnd.Checked ? _end.Value.Date : null,
            DaysOfWeek = t == RecurrenceType.Weekly
                ? _days.Where(c => c.Checked).Select(c => (DayOfWeek)c.Tag!).ToList()
                : new List<DayOfWeek>()
        };
        if (t is RecurrenceType.Monthly or RecurrenceType.Yearly)
        {
            // Behoud de oorspronkelijke dag (bv. 31) zolang de gebruiker de datum niet heeft aangepast.
            bool sameDate = _existing != null && _existing.DueDate.Date == _due.Value.Date && _existing.Recurrence.AnchorDay > 0
                            && _existing.Recurrence.Type == t;
            r.AnchorDay = sameDate ? _existing!.Recurrence.AnchorDay : _due.Value.Day;
        }
        return r;
    }

    private void UpdatePreview()
    {
        var t = SelectedType;
        _unit.Text = t switch
        {
            RecurrenceType.Daily => _interval.Value == 1 ? "dag" : "dagen",
            RecurrenceType.Weekly => _interval.Value == 1 ? "week" : "weken",
            RecurrenceType.Monthly => _interval.Value == 1 ? "maand" : "maanden",
            RecurrenceType.Yearly => "jaar",
            _ => ""
        };
        var r = BuildRecurrence();
        var start = _due.Value.Date;
        // Bij wekelijks met gekozen dagen: eerste datum moet op een gekozen dag vallen, anders de eerstvolgende.
        if (t == RecurrenceType.Weekly && r.DaysOfWeek.Count > 0 && !r.DaysOfWeek.Contains(start.DayOfWeek))
            start = r.Next(start.AddDays(-1)) ?? start;
        var dates = r.Preview(start, t == RecurrenceType.None ? 1 : 5).ToList();
        string list = string.Join(", ", dates.Select(d => d.ToString("ddd d MMM yyyy")));
        _preview.Text = t == RecurrenceType.None
            ? $"Eenmalige taak op {list}."
            : $"{r.Describe()}.\nVolgende keren: {list}{(dates.Count == 5 ? ", …" : ".")}" +
              (r.Mode == RecurrenceMode.AfterCompletion ? "\n(De werkelijke datums hangen af van wanneer de taak gereed wordt gemeld.)" : "");
    }

    private void Save(User me)
    {
        if ((_project.SelectedItem as ColoredItem)?.Value is not Project p) throw new InvalidOperationException("Kies een project.");
        int? estimated = TimeFormat.Parse(_estimated.Text);
        var r = BuildRecurrence();
        if (r.Type == RecurrenceType.Weekly && r.DaysOfWeek.Count == 0)
            r.DaysOfWeek.Add(_due.Value.DayOfWeek);
        var due = _due.Value.Date;
        if (r.Type == RecurrenceType.Weekly && !r.DaysOfWeek.Contains(due.DayOfWeek))
            due = r.Next(due.AddDays(-1)) ?? due;
        if (r.EndDate.HasValue && r.EndDate.Value < due)
            throw new InvalidOperationException("De einddatum ligt vóór de eerste datum.");

        var task = new TaskItem
        {
            Id = _existing?.Id ?? Guid.NewGuid(),
            ProjectId = p.Id,
            Title = _title.Text.Trim(),
            Description = _desc.Text.Trim(),
            AssignedUserId = (_assigned.SelectedItem as User)?.Id,
            DueDate = due,
            Recurrence = r,
            EstimatedMinutes = estimated,
            Closed = false
        };
        if (_existing is { Closed: true } && !Ui.Confirm("Deze taak is afgerond. Door op te slaan wordt de taak weer geopend. Doorgaan?"))
            throw new OperationCanceledException("Niet opgeslagen.");
        _service.SaveTask(task, me.Id);
    }
}
