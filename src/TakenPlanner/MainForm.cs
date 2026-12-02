using TakenPlanner.Core;
using TaskStatus = TakenPlanner.Core.TaskStatus;

namespace TakenPlanner;

public class MainForm : Form
{
    private readonly TaskService _service;
    private User _me;
    public bool LogoutRequested { get; private set; }

    private static readonly Font BoldFont = new("Segoe UI", 10F, FontStyle.Bold);
    private static readonly Project AllProjects = new() { Id = Guid.Empty, Name = "★ Alle projecten" };

    private readonly ListBox _projects = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
    private readonly CheckBox _showArchived = new() { Text = "Toon gearchiveerde projecten", AutoSize = true };
    private readonly ComboBox _filter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly CheckBox _onlyMine = new() { Text = "Alleen mijn taken", AutoSize = true, Margin = new Padding(12, 7, 3, 3) };
    private readonly TextBox _search = new() { Width = 180, PlaceholderText = "Zoeken…" };
    private readonly DataGridView _tasks = MakeGrid();
    private readonly DataGridView _history = MakeGrid();
    private readonly Label _historyTitle = new() { Text = "Geschiedenis", AutoSize = true, Font = new Font("Segoe UI Semibold", 10F), Margin = new Padding(3, 6, 3, 3) };
    private readonly ToolStripStatusLabel _statusUser = new();
    private readonly ToolStripStatusLabel _statusCounts = new() { Spring = true, TextAlign = ContentAlignment.MiddleRight };
    private readonly Button _btnComplete = new() { Text = "✔  Gereed melden", AutoSize = true, MinimumSize = new Size(150, 34) };
    private readonly System.Windows.Forms.Timer _autoRefresh = new() { Interval = 30_000 };
    private bool _dialogOpen;

    public MainForm(TaskService service, User me)
    {
        _service = service;
        _me = me;
        Text = "TakenPlanner";
        Font = Ui.BaseFont;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 780);
        MinimumSize = new Size(900, 560);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        BuildLayout();

        _filter.Items.AddRange(new object[] { "Openstaand", "Te laat en vandaag", "Komende 7 dagen", "Afgerond", "Alles" });
        _filter.SelectedIndex = 0;
        _filter.SelectedIndexChanged += (_, _) => FillTasks();
        _onlyMine.CheckedChanged += (_, _) => FillTasks();
        _search.TextChanged += (_, _) => FillTasks();
        _showArchived.CheckedChanged += (_, _) => FillProjects();
        _projects.SelectedIndexChanged += (_, _) => FillTasks();
        _projects.DoubleClick += (_, _) => EditProject();
        _tasks.SelectionChanged += (_, _) => FillHistory();
        _tasks.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditTask(); };
        _tasks.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; CompleteSelected(); }
            if (e.KeyCode == Keys.Delete) { e.Handled = true; DeleteTask(); }
        };
        _autoRefresh.Tick += (_, _) => RefreshIfChanged();
        _autoRefresh.Start();
        Activated += (_, _) => RefreshIfChanged();

        ReloadAll();
    }

    // ------------------------------------------------------------------ layout

    private static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            EnableHeadersVisualStyles = false,
        };
        g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 10F);
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(235, 240, 245);
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(204, 228, 247);
        g.DefaultCellStyle.SelectionForeColor = Color.Black;
        g.RowTemplate.Height = 30;
        return g;
    }

    private static DataGridViewTextBoxColumn Col(string name, string header, float weight, string? format = null)
    {
        var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.Automatic };
        if (format != null) c.DefaultCellStyle.Format = format;
        return c;
    }

    private void BuildLayout()
    {
        // Menu
        var menu = new MenuStrip { Font = Ui.BaseFont };
        var mFile = new ToolStripMenuItem("&Bestand");
        mFile.DropDownItems.Add(new ToolStripMenuItem("&Vernieuwen", null, (_, _) => ReloadAll()) { ShortcutKeys = Keys.F5 });
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(new ToolStripMenuItem("&Afmelden", null, (_, _) => { LogoutRequested = true; Close(); }));
        mFile.DropDownItems.Add(new ToolStripMenuItem("A&fsluiten", null, (_, _) => Close()));
        var mProject = new ToolStripMenuItem("&Project");
        mProject.DropDownItems.Add(new ToolStripMenuItem("&Nieuw project…", null, (_, _) => NewProject()) { ShortcutKeys = Keys.Control | Keys.P });
        mProject.DropDownItems.Add(new ToolStripMenuItem("&Wijzigen…", null, (_, _) => EditProject()));
        mProject.DropDownItems.Add(new ToolStripMenuItem("&Verwijderen", null, (_, _) => DeleteProject()));
        var mTask = new ToolStripMenuItem("&Taak");
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Nieuwe taak…", null, (_, _) => NewTask()) { ShortcutKeys = Keys.Control | Keys.N });
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Wijzigen…", null, (_, _) => EditTask()) { ShortcutKeys = Keys.Control | Keys.E });
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Gereed melden…", null, (_, _) => CompleteSelected()) { ShortcutKeys = Keys.Control | Keys.G });
        mTask.DropDownItems.Add(new ToolStripMenuItem("Laatste gereedmelding &terugdraaien", null, (_, _) => UndoCompletion()));
        mTask.DropDownItems.Add(new ToolStripSeparator());
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Verwijderen", null, (_, _) => DeleteTask()));
        var mAccount = new ToolStripMenuItem("&Account");
        mAccount.DropDownItems.Add(new ToolStripMenuItem("&Wachtwoord wijzigen…", null, (_, _) => ShowDialogSafe(new ChangePasswordForm(_service, _me, requireOld: true))));
        menu.Items.AddRange(new ToolStripItem[] { mFile, mProject, mTask, mAccount });
        if (_me.IsAdmin)
        {
            var mAdmin = new ToolStripMenuItem("B&eheer");
            mAdmin.DropDownItems.Add(new ToolStripMenuItem("&Gebruikers…", null, (_, _) => { ShowDialogSafe(new UsersForm(_service, _me)); ReloadAll(); }));
            mAdmin.DropDownItems.Add(new ToolStripMenuItem("Gegevens&map…", null, (_, _) => ChangeDataFolder()));
            menu.Items.Add(mAdmin);
        }
        var mHelp = new ToolStripMenuItem("&Help");
        mHelp.DropDownItems.Add(new ToolStripMenuItem("&Over TakenPlanner", null, (_, _) =>
            Ui.Info($"TakenPlanner {Application.ProductVersion}\n\nProjecten en terugkerende taken bijhouden.\n\nGegevensbestand:\n{AppConfig.Load().DataFolder}")));
        menu.Items.Add(mHelp);
        MainMenuStrip = menu;

        // Linkerkant: projecten
        var projButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        projButtons.Controls.Add(MakeButton("+ Nieuw", NewProject));
        projButtons.Controls.Add(MakeButton("Wijzigen", EditProject));
        projButtons.Controls.Add(MakeButton("Verwijderen", DeleteProject));
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(new Label { Text = "Projecten", AutoSize = true, Font = new Font("Segoe UI Semibold", 12F), ForeColor = Ui.Accent, Margin = new Padding(3, 0, 3, 6) });
        left.Controls.Add(_projects);
        left.Controls.Add(_showArchived);
        left.Controls.Add(projButtons);
        _projects.ItemHeight = 26;
        _projects.DrawMode = DrawMode.OwnerDrawFixed;
        _projects.DrawItem += DrawProjectItem;

        // Rechterkant: taken
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        _btnComplete.BackColor = Color.FromArgb(46, 125, 50);
        _btnComplete.ForeColor = Color.White;
        _btnComplete.FlatStyle = FlatStyle.Flat;
        _btnComplete.Font = new Font("Segoe UI Semibold", 10F);
        _btnComplete.Click += (_, _) => CompleteSelected();
        toolbar.Controls.Add(_btnComplete);
        toolbar.Controls.Add(MakeButton("+ Nieuwe taak", NewTask));
        toolbar.Controls.Add(MakeButton("Wijzigen", EditTask));
        toolbar.Controls.Add(MakeButton("Verwijderen", DeleteTask));
        toolbar.Controls.Add(MakeButton("Terugdraaien", UndoCompletion));
        toolbar.Controls.Add(new Label { Text = "Toon:", AutoSize = true, Margin = new Padding(16, 8, 3, 3) });
        toolbar.Controls.Add(_filter);
        toolbar.Controls.Add(_onlyMine);
        _search.Margin = new Padding(12, 4, 3, 3);
        toolbar.Controls.Add(_search);

        _tasks.Columns.AddRange(
            Col("Status", "Status", 55),
            Col("Due", "Datum", 60, "ddd dd-MM-yyyy"),
            Col("Title", "Taak", 160),
            Col("Project", "Project", 90),
            Col("Assigned", "Toegewezen aan", 80),
            Col("Recurrence", "Herhaling", 120),
            Col("Last", "Vorige keer gereed", 95, "dd-MM-yyyy HH:mm"));
        _tasks.CellFormatting += TaskCellFormatting;

        _history.Columns.AddRange(
            Col("HDue", "Gepland voor", 60, "ddd dd-MM-yyyy"),
            Col("HDone", "Gereed gemeld op", 70, "dd-MM-yyyy HH:mm"),
            Col("HBy", "Door", 60),
            Col("HNote", "Opmerking", 200));

        var historyPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        historyPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        historyPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        historyPanel.Controls.Add(_historyTitle);
        historyPanel.Controls.Add(_history);

        var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        rightSplit.Panel1.Controls.Add(_tasks);
        rightSplit.Panel2.Controls.Add(historyPanel);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.Controls.Add(toolbar);
        right.Controls.Add(rightSplit);

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 6 };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);

        var status = new StatusStrip { Font = Ui.BaseFont };
        status.Items.Add(_statusUser);
        status.Items.Add(_statusCounts);

        Controls.Add(split);
        Controls.Add(status);
        Controls.Add(menu);

        Load += (_, _) =>
        {
            split.SplitterDistance = 280;
            rightSplit.SplitterDistance = Math.Max(200, (int)(rightSplit.Height * 0.68));
        };
    }

    private Button MakeButton(string text, Action action)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(0, 34) };
        b.Click += (_, _) => action();
        return b;
    }

    private void DrawProjectItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        e.DrawBackground();
        var p = (Project)_projects.Items[e.Index];
        int open = p.Id == Guid.Empty
            ? _service.Data.Tasks.Count(t => !t.Closed && IsVisibleProject(t.ProjectId))
            : _service.Data.Tasks.Count(t => !t.Closed && t.ProjectId == p.Id);
        int late = (p.Id == Guid.Empty
                ? _service.Data.Tasks.Where(t => IsVisibleProject(t.ProjectId))
                : _service.Data.Tasks.Where(t => t.ProjectId == p.Id))
            .Count(t => TaskService.StatusOf(t, DateTime.Today) == TaskStatus.Overdue);
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var fore = selected ? SystemColors.HighlightText : (p.Archived ? Color.Gray : SystemColors.ControlText);
        var font = p.Id == Guid.Empty ? BoldFont : e.Font!;
        var r = e.Bounds;
        TextRenderer.DrawText(e.Graphics, p.Name + (p.Archived ? " (archief)" : ""), font, new Rectangle(r.X + 6, r.Y, r.Width - 70, r.Height), fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        string badge = late > 0 ? $"{open} ({late}!)" : open.ToString();
        TextRenderer.DrawText(e.Graphics, badge, e.Font!, new Rectangle(r.Right - 70, r.Y, 64, r.Height),
            selected ? fore : (late > 0 ? Color.Firebrick : Color.DimGray), TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        e.DrawFocusRectangle();
    }

    private void TaskCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _tasks.Rows[e.RowIndex].Tag is not TaskItem t) return;
        switch (TaskService.StatusOf(t, DateTime.Today))
        {
            case TaskStatus.Overdue:
                e.CellStyle!.BackColor = Ui.OverdueBack;
                if (_tasks.Columns[e.ColumnIndex].Name == "Status") e.CellStyle.ForeColor = Color.Firebrick;
                break;
            case TaskStatus.Today:
                e.CellStyle!.BackColor = Ui.TodayBack;
                break;
            case TaskStatus.Closed:
                e.CellStyle!.ForeColor = Ui.ClosedFore;
                break;
        }
    }

    // ------------------------------------------------------------------ data tonen

    private bool IsVisibleProject(Guid projectId)
    {
        var p = _service.Data.Projects.FirstOrDefault(x => x.Id == projectId);
        return p != null && (!p.Archived || _showArchived.Checked);
    }

    /// <summary>Haalt wijzigingen van andere gebruikers op, alleen als het gegevensbestand veranderd is.</summary>
    private void RefreshIfChanged()
    {
        if (_dialogOpen) return;
        bool changed = false;
        try { changed = _service.RefreshIfChanged(); } catch { /* bestand tijdelijk niet bereikbaar: volgende keer opnieuw */ }
        if (changed) ShowData();
    }

    private void ReloadAll()
    {
        Ui.Try(_service.Refresh);
        ShowData();
    }

    private void ShowData()
    {
        var meNow = _service.Data.Users.FirstOrDefault(u => u.Id == _me.Id);
        if (meNow != null) _me = meNow;
        _statusUser.Text = $"Aangemeld als: {_me.DisplayName}" + (_me.IsAdmin ? " (beheerder)" : "");
        FillProjects();
    }

    private Project? SelectedProject => _projects.SelectedItem as Project;
    private TaskItem? SelectedTask => _tasks.SelectedRows.Count > 0 ? _tasks.SelectedRows[0].Tag as TaskItem : null;

    private void FillProjects()
    {
        Guid? keep = SelectedProject?.Id;
        _projects.BeginUpdate();
        _projects.Items.Clear();
        _projects.Items.Add(AllProjects);
        foreach (var p in _service.Data.Projects.Where(p => !p.Archived || _showArchived.Checked).OrderBy(p => p.Archived).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
            _projects.Items.Add(p);
        int idx = 0;
        for (int i = 0; i < _projects.Items.Count; i++)
            if (((Project)_projects.Items[i]).Id == keep) idx = i;
        _projects.SelectedIndex = idx;
        _projects.EndUpdate();
        FillTasks();
    }

    private void FillTasks()
    {
        Guid? keep = SelectedTask?.Id;
        var today = DateTime.Today;
        var proj = SelectedProject;
        IEnumerable<TaskItem> q = _service.Data.Tasks;
        q = proj == null || proj.Id == Guid.Empty ? q.Where(t => IsVisibleProject(t.ProjectId)) : q.Where(t => t.ProjectId == proj.Id);
        if (_onlyMine.Checked) q = q.Where(t => t.AssignedUserId == null || t.AssignedUserId == _me.Id);
        q = _filter.SelectedIndex switch
        {
            0 => q.Where(t => !t.Closed),
            1 => q.Where(t => !t.Closed && t.DueDate.Date <= today),
            2 => q.Where(t => !t.Closed && t.DueDate.Date <= today.AddDays(7)),
            3 => q.Where(t => t.Closed),
            _ => q
        };
        string s = _search.Text.Trim();
        if (s.Length > 0)
            q = q.Where(t => t.Title.Contains(s, StringComparison.CurrentCultureIgnoreCase) || t.Description.Contains(s, StringComparison.CurrentCultureIgnoreCase));

        var lastDone = _service.Data.Completions.GroupBy(c => c.TaskId).ToDictionary(g => g.Key, g => g.Max(c => c.CompletedAt));

        _tasks.SuspendLayout();
        _tasks.Rows.Clear();
        foreach (var t in q.OrderBy(t => t.Closed).ThenBy(t => t.DueDate).ThenBy(t => t.Title))
        {
            var st = TaskService.StatusOf(t, today);
            int i = _tasks.Rows.Add(
                TaskService.StatusText(st),
                t.Closed ? null : t.DueDate,
                t.Title,
                _service.Data.Projects.FirstOrDefault(p => p.Id == t.ProjectId)?.Name ?? "",
                _service.UserName(t.AssignedUserId),
                t.Recurrence.Describe(),
                lastDone.TryGetValue(t.Id, out var ld) ? ld : null);
            _tasks.Rows[i].Tag = t;
            if (!string.IsNullOrWhiteSpace(t.Description))
                foreach (DataGridViewCell c in _tasks.Rows[i].Cells) c.ToolTipText = t.Description;
        }
        _tasks.ResumeLayout();
        var select = _tasks.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ((TaskItem)r.Tag!).Id == keep)
                     ?? (_tasks.Rows.Count > 0 ? _tasks.Rows[0] : null);
        if (select != null) _tasks.CurrentCell = select.Cells[2];

        var all = _service.Data.Tasks.Where(t => IsVisibleProject(t.ProjectId) && (t.AssignedUserId == null || t.AssignedUserId == _me.Id)).ToList();
        int late = all.Count(t => TaskService.StatusOf(t, today) == TaskStatus.Overdue);
        int tod = all.Count(t => TaskService.StatusOf(t, today) == TaskStatus.Today);
        _statusCounts.Text = $"Voor mij: {late} te laat, {tod} vandaag   |   {DateTime.Now:dddd d MMMM yyyy}";
        _statusCounts.ForeColor = late > 0 ? Color.Firebrick : SystemColors.ControlText;
        _projects.Invalidate();
        FillHistory();
    }

    private void FillHistory()
    {
        var t = SelectedTask;
        _history.Rows.Clear();
        _btnComplete.Enabled = t != null && !t.Closed;
        if (t == null) { _historyTitle.Text = "Geschiedenis"; return; }
        _historyTitle.Text = $"Geschiedenis – {t.Title}";
        foreach (var c in _service.History(t.Id))
            _history.Rows.Add(c.DueDate, c.CompletedAt, _service.UserName(c.CompletedBy), c.Note);
    }

    // ------------------------------------------------------------------ acties

    private DialogResult ShowDialogSafe(Form f)
    {
        _dialogOpen = true;
        try { using (f) return f.ShowDialog(this); }
        finally { _dialogOpen = false; }
    }

    private void NewProject()
    {
        if (ShowDialogSafe(new ProjectForm(_service, _me, null)) == DialogResult.OK) ReloadAll();
    }

    private void EditProject()
    {
        var p = SelectedProject;
        if (p == null || p.Id == Guid.Empty) { Ui.Info("Selecteer eerst een project."); return; }
        if (ShowDialogSafe(new ProjectForm(_service, _me, p)) == DialogResult.OK) ReloadAll();
    }

    private void DeleteProject()
    {
        var p = SelectedProject;
        if (p == null || p.Id == Guid.Empty) { Ui.Info("Selecteer eerst een project."); return; }
        int n = _service.Data.Tasks.Count(t => t.ProjectId == p.Id);
        if (!Ui.Confirm($"Project '{p.Name}' verwijderen?\n\nDaarmee worden ook {n} taak/taken en hun geschiedenis verwijderd.\n" +
                        "Tip: u kunt een project ook archiveren via 'Wijzigen'.")) return;
        Ui.Try(() => _service.DeleteProject(p.Id));
        ReloadAll();
    }

    private void NewTask()
    {
        if (!_service.Data.Projects.Any(p => !p.Archived))
        {
            Ui.Info("Maak eerst een project aan.");
            NewProject();
            if (!_service.Data.Projects.Any(p => !p.Archived)) return;
        }
        var proj = SelectedProject is { Id: var id } sp && id != Guid.Empty ? sp : null;
        if (ShowDialogSafe(new TaskForm(_service, _me, null, proj?.Id)) == DialogResult.OK) ReloadAll();
    }

    private void EditTask()
    {
        var t = SelectedTask;
        if (t == null) { Ui.Info("Selecteer eerst een taak."); return; }
        if (ShowDialogSafe(new TaskForm(_service, _me, t, t.ProjectId)) == DialogResult.OK) ReloadAll();
    }

    private void DeleteTask()
    {
        var t = SelectedTask;
        if (t == null) { Ui.Info("Selecteer eerst een taak."); return; }
        if (!Ui.Confirm($"Taak '{t.Title}' en de bijbehorende geschiedenis verwijderen?")) return;
        Ui.Try(() => _service.DeleteTask(t.Id));
        ReloadAll();
    }

    private void CompleteSelected()
    {
        var t = SelectedTask;
        if (t == null) { Ui.Info("Selecteer eerst een taak."); return; }
        if (t.Closed) { Ui.Info("Deze taak is al afgerond."); return; }
        using var f = new CompleteForm(t, _service.UserName(t.AssignedUserId));
        _dialogOpen = true;
        try
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
        }
        finally { _dialogOpen = false; }
        DateTime? next = null;
        if (Ui.Try(() => next = _service.CompleteTask(t.Id, _me.Id, f.Note, f.CompletedAt)))
        {
            ReloadAll();
            string msg = next.HasValue
                ? $"'{t.Title}' is gereedgemeld.\nDe taak komt terug op {next.Value:dddd d MMMM yyyy}."
                : $"'{t.Title}' is gereedgemeld en afgerond.";
            _statusCounts.Text = msg.Replace('\n', ' ');
        }
    }

    private void UndoCompletion()
    {
        var t = SelectedTask;
        if (t == null) { Ui.Info("Selecteer eerst een taak."); return; }
        var last = _service.History(t.Id).FirstOrDefault();
        if (last == null) { Ui.Info("Deze taak is nog niet gereedgemeld."); return; }
        if (!Ui.Confirm($"De laatste gereedmelding van '{t.Title}' ({last.CompletedAt:dd-MM-yyyy HH:mm} door {_service.UserName(last.CompletedBy)}) terugdraaien?\n" +
                        $"De taak komt dan weer op {last.DueDate:dd-MM-yyyy} te staan.")) return;
        Ui.Try(() => _service.UndoLastCompletion(t.Id));
        ReloadAll();
    }

    private void ChangeDataFolder()
    {
        var cfg = AppConfig.Load();
        if (ShowDialogSafe(new SettingsForm(cfg)) == DialogResult.OK)
        {
            Ui.Info("De gegevensmap is gewijzigd. U wordt afgemeld zodat de nieuwe map geladen wordt.");
            LogoutRequested = true;
            Close();
        }
    }
}
