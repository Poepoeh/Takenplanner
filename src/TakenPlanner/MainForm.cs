using TakenPlanner.Core;
using TaskStatus = TakenPlanner.Core.TaskStatus;

namespace TakenPlanner;

public class MainForm : Form
{
    private readonly TaskService _service;
    private User _me;
    public bool LogoutRequested { get; private set; }

    private static readonly Font BoldFont = new("Segoe UI", 10F, FontStyle.Bold);
    private const string AllKey = "all";

    private readonly TreeView _projects = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, HideSelection = false, FullRowSelect = true,
        ShowLines = false, ItemHeight = 26, Indent = 18,
        Font = BoldFont // vetgedrukte klantnamen worden anders afgekapt; projecten krijgen NodeFont = normaal
    };
    private readonly ImageList _swatches = new() { ImageSize = new Size(14, 14), ColorDepth = ColorDepth.Depth32Bit };
    private readonly HashSet<Guid> _collapsed = new();
    private readonly CheckBox _showArchived = new() { Text = "Toon gearchiveerde klanten/projecten", AutoSize = true };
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
    private bool _filling;

    public MainForm(TaskService service, User me)
    {
        _service = service;
        _me = me;
        Text = Ui.AppName;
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
        _projects.AfterSelect += (_, _) => { if (!_filling) FillTasks(); };
        _projects.NodeMouseDoubleClick += (_, _) => EditProject();
        _projects.AfterCollapse += (_, e) => { if (!_filling && e.Node?.Tag is Customer c) _collapsed.Add(c.Id); };
        _projects.AfterExpand += (_, e) => { if (!_filling && e.Node?.Tag is Customer c) _collapsed.Remove(c.Id); };
        _projects.ImageList = _swatches;
        _history.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditWorkedTime(); };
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
        var mProject = new ToolStripMenuItem("&Klant/project");
        mProject.DropDownItems.Add(new ToolStripMenuItem("Nieuwe &klant…", null, (_, _) => NewCustomer()) { ShortcutKeys = Keys.Control | Keys.K });
        mProject.DropDownItems.Add(new ToolStripMenuItem("Nieuw &project…", null, (_, _) => NewProject()) { ShortcutKeys = Keys.Control | Keys.P });
        mProject.DropDownItems.Add(new ToolStripSeparator());
        mProject.DropDownItems.Add(new ToolStripMenuItem("&Wijzigen…", null, (_, _) => EditProject()));
        mProject.DropDownItems.Add(new ToolStripMenuItem("&Verwijderen", null, (_, _) => DeleteProject()));
        var mTask = new ToolStripMenuItem("&Taak");
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Nieuwe taak…", null, (_, _) => NewTask()) { ShortcutKeys = Keys.Control | Keys.N });
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Wijzigen…", null, (_, _) => EditTask()) { ShortcutKeys = Keys.Control | Keys.E });
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Gereed melden…", null, (_, _) => CompleteSelected()) { ShortcutKeys = Keys.Control | Keys.G });
        mTask.DropDownItems.Add(new ToolStripMenuItem("Laatste gereedmelding &terugdraaien", null, (_, _) => UndoCompletion()));
        mTask.DropDownItems.Add(new ToolStripMenuItem("Gewerkte tijd wijzigen…", null, (_, _) => EditWorkedTime()));
        mTask.DropDownItems.Add(new ToolStripSeparator());
        mTask.DropDownItems.Add(new ToolStripMenuItem("&Verwijderen", null, (_, _) => DeleteTask()));
        var mAccount = new ToolStripMenuItem("&Account");
        mAccount.DropDownItems.Add(new ToolStripMenuItem("&Wachtwoord wijzigen…", null, (_, _) => ShowDialogSafe(new ChangePasswordForm(_service, _me, requireOld: true))));
        var mHours = new ToolStripMenuItem("&Uren");
        mHours.DropDownItems.Add(new ToolStripMenuItem("&Urenoverzicht per maand…", null, (_, _) => ShowReport()) { ShortcutKeys = Keys.Control | Keys.U });
        menu.Items.AddRange(new ToolStripItem[] { mFile, mProject, mTask, mHours, mAccount });
        if (_me.IsAdmin)
        {
            var mAdmin = new ToolStripMenuItem("B&eheer");
            mAdmin.DropDownItems.Add(new ToolStripMenuItem("&Gebruikers…", null, (_, _) => { ShowDialogSafe(new UsersForm(_service, _me)); ReloadAll(); }));
            mAdmin.DropDownItems.Add(new ToolStripMenuItem("Gegevens&map…", null, (_, _) => ChangeDataFolder()));
            menu.Items.Add(mAdmin);
        }
        var mHelp = new ToolStripMenuItem("&Help");
        mHelp.DropDownItems.Add(new ToolStripMenuItem("&Over " + Ui.AppName, null, (_, _) =>
            Ui.Info($"{Ui.AppName} {Application.ProductVersion}\n\nKlanten, projecten en terugkerende taken bijhouden, met urenregistratie.\n\nGegevensbestand:\n{AppConfig.Load().DataFolder}")));
        menu.Items.Add(mHelp);
        MainMenuStrip = menu;

        // Linkerkant: projecten
        var projButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        projButtons.Controls.Add(MakeButton("+ Klant", NewCustomer));
        projButtons.Controls.Add(MakeButton("+ Project", NewProject));
        projButtons.Controls.Add(MakeButton("Wijzigen", EditProject));
        projButtons.Controls.Add(MakeButton("Verwijderen", DeleteProject));
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(new Label { Text = "Klanten en projecten", AutoSize = true, Font = new Font("Segoe UI Semibold", 12F), ForeColor = Ui.Accent, Margin = new Padding(3, 0, 3, 6) });
        left.Controls.Add(_projects);
        left.Controls.Add(_showArchived);
        left.Controls.Add(projButtons);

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
        toolbar.Controls.Add(MakeButton("⏱ Uren", ShowReport));
        toolbar.Controls.Add(new Label { Text = "Toon:", AutoSize = true, Margin = new Padding(16, 8, 3, 3) });
        toolbar.Controls.Add(_filter);
        toolbar.Controls.Add(_onlyMine);
        _search.Margin = new Padding(12, 4, 3, 3);
        toolbar.Controls.Add(_search);

        _tasks.Columns.AddRange(
            Col("Status", "Status", 60),
            Col("Due", "Datum", 62, "ddd dd-MM-yyyy"),
            Col("Title", "Taak", 150),
            Col("Customer", "Klant", 80),
            Col("Project", "Project", 80),
            Col("Assigned", "Toegewezen aan", 70),
            Col("Recurrence", "Herhaling", 105),
            Col("Est", "Geschat", 42),
            Col("Worked", "Gewerkt (totaal)", 52),
            Col("Last", "Vorige keer gereed", 80, "dd-MM-yyyy HH:mm"));
        _tasks.Columns["Est"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _tasks.Columns["Worked"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _tasks.CellFormatting += TaskCellFormatting;
        _tasks.CellPainting += TaskCellPainting;

        _history.Columns.AddRange(
            Col("HDue", "Gepland voor", 60, "ddd dd-MM-yyyy"),
            Col("HDone", "Gereed gemeld op", 70, "dd-MM-yyyy HH:mm"),
            Col("HBy", "Door", 60),
            Col("HWorked", "Gewerkt", 40),
            Col("HNote", "Opmerking", 200));
        _history.Columns["HWorked"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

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

    /// <summary>Gekleurd vierkantje voor de boom, één per kleur.</summary>
    private string SwatchKey(string hex, bool small = false)
    {
        string key = (small ? "s" : "b") + hex.ToUpperInvariant();
        if (_swatches.Images.ContainsKey(key)) return key;
        var bmp = new Bitmap(14, 14);
        using (var g = Graphics.FromImage(bmp))
        using (var b = new SolidBrush(Ui.ColorOf(hex)))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (small) g.FillEllipse(b, 3, 3, 8, 8);
            else g.FillRectangle(b, 1, 1, 12, 12);
        }
        _swatches.Images.Add(key, bmp);
        return key;
    }

    private static string CountText(IEnumerable<TaskItem> tasks)
    {
        var today = DateTime.Today;
        var list = tasks.ToList();
        int open = list.Count(t => !t.Closed);
        int late = list.Count(t => TaskService.StatusOf(t, today) == TaskStatus.Overdue);
        return late > 0 ? $"  ({open} open, {late} te laat)" : $"  ({open})";
    }

    /// <summary>Gekleurd streepje van de klant links in de statuskolom.</summary>
    private void TaskCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || _tasks.Rows[e.RowIndex].Tag is not TaskItem t) return;
        var c = _service.CustomerOf(t);
        if (c == null) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
        using var b = new SolidBrush(Ui.ColorOf(c.Color));
        e.Graphics!.FillRectangle(b, e.CellBounds.X, e.CellBounds.Y + 2, 6, e.CellBounds.Height - 4);
        e.Handled = true;
    }

    private void TaskCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _tasks.Rows[e.RowIndex].Tag is not TaskItem t) return;
        string col = _tasks.Columns[e.ColumnIndex].Name;
        if (col == "Status") e.CellStyle!.Padding = new Padding(10, 0, 0, 0);
        if (col is "Customer" or "Project" && _service.CustomerOf(t) is { } cust)
        {
            e.CellStyle!.ForeColor = Ui.ColorOf(cust.Color);
            e.CellStyle.SelectionForeColor = Ui.ColorOf(cust.Color);
        }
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
        if (p == null) return false;
        if (_showArchived.Checked) return true;
        return !p.Archived && _service.CustomerOf(p) is not { Archived: true };
    }

    /// <summary>Haalt wijzigingen van andere gebruikers op, alleen als het gegevensbestand veranderd is.</summary>
    private void RefreshIfChanged()
    {
        if (_dialogOpen) return;
        bool changed = false;
        try { changed = _service.RefreshIfChanged(); } catch { /* bestand tijdelijk niet bereikbaar: volgende keer opnieuw */ }
        if (changed) ShowData();
    }

    private void ReloadAll(string? select = null)
    {
        Ui.Try(_service.Refresh);
        ShowData(select);
    }

    private void ShowData(string? select = null)
    {
        var meNow = _service.Data.Users.FirstOrDefault(u => u.Id == _me.Id);
        if (meNow != null) _me = meNow;
        _statusUser.Text = $"Aangemeld als: {_me.DisplayName}" + (_me.IsAdmin ? " (beheerder)" : "");
        FillProjects(select);
    }

    private object? SelectedNode => _projects.SelectedNode?.Tag;
    private Project? SelectedProject => SelectedNode as Project;
    private Customer? SelectedCustomer => SelectedNode as Customer ?? _service.CustomerOf(SelectedProject);
    private TaskItem? SelectedTask => _tasks.SelectedRows.Count > 0 ? _tasks.SelectedRows[0].Tag as TaskItem : null;

    private static string KeyOf(object? tag) => tag switch
    {
        Customer c => "c:" + c.Id,
        Project p => "p:" + p.Id,
        _ => AllKey
    };

    private void FillProjects(string? select = null)
    {
        string keep = select ?? KeyOf(SelectedNode);
        bool arch = _showArchived.Checked;
        var tasks = _service.Data.Tasks;
        _filling = true;
        _projects.BeginUpdate();
        _projects.Nodes.Clear();
        var all = new TreeNode("★ Alle klanten" + CountText(tasks.Where(t => IsVisibleProject(t.ProjectId))))
        {
            Name = AllKey, Tag = null, NodeFont = BoldFont, ImageKey = SwatchKey("#FFFFFF"), SelectedImageKey = SwatchKey("#FFFFFF")
        };
        _projects.Nodes.Add(all);
        foreach (var c in _service.Data.Customers.Where(c => !c.Archived || arch)
                     .OrderBy(c => c.Archived).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var projects = _service.Data.Projects.Where(p => p.CustomerId == c.Id && (!p.Archived || arch))
                .OrderBy(p => p.Archived).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var ids = projects.Select(p => p.Id).ToHashSet();
            var color = Ui.ColorOf(c.Color);
            var cn = new TreeNode(c.Name + (c.Archived ? " (archief)" : "") + CountText(tasks.Where(t => ids.Contains(t.ProjectId))))
            {
                Name = KeyOf(c), Tag = c, NodeFont = BoldFont, ForeColor = c.Archived ? Color.Gray : color,
                ImageKey = SwatchKey(c.Color), SelectedImageKey = SwatchKey(c.Color), ToolTipText = c.Description
            };
            foreach (var p in projects)
                cn.Nodes.Add(new TreeNode(p.Name + (p.Archived ? " (archief)" : "") + CountText(tasks.Where(t => t.ProjectId == p.Id)))
                {
                    Name = KeyOf(p), Tag = p, NodeFont = Ui.BaseFont, ForeColor = p.Archived ? Color.Gray : SystemColors.ControlText,
                    ImageKey = SwatchKey(c.Color, small: true), SelectedImageKey = SwatchKey(c.Color, small: true), ToolTipText = p.Description
                });
            _projects.Nodes.Add(cn);
            if (!_collapsed.Contains(c.Id)) cn.Expand();
        }
        _projects.ShowNodeToolTips = true;
        var found = _projects.Nodes.Find(keep, true).FirstOrDefault() ?? all;
        if (found.Parent is { IsExpanded: false } parent) parent.Expand();
        _projects.SelectedNode = found;
        _projects.EndUpdate();
        _filling = false;
        FillTasks();
    }

    private void FillTasks()
    {
        Guid? keep = SelectedTask?.Id;
        var today = DateTime.Today;
        IEnumerable<TaskItem> q = _service.Data.Tasks.Where(t => IsVisibleProject(t.ProjectId));
        switch (SelectedNode)
        {
            case Project proj: q = _service.Data.Tasks.Where(t => t.ProjectId == proj.Id); break;
            case Customer cust: q = q.Where(t => _service.ProjectOf(t)?.CustomerId == cust.Id); break;
        }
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

        var byTask = _service.Data.Completions.GroupBy(c => c.TaskId).ToDictionary(g => g.Key, g => (
            Last: g.Max(c => c.CompletedAt), Worked: g.Sum(c => c.WorkedMinutes ?? 0)));

        _tasks.SuspendLayout();
        _tasks.Rows.Clear();
        foreach (var t in q.OrderBy(t => t.Closed).ThenBy(t => t.DueDate).ThenBy(t => t.Title))
        {
            var st = TaskService.StatusOf(t, today);
            var proj = _service.ProjectOf(t);
            bool done = byTask.TryGetValue(t.Id, out var info);
            int i = _tasks.Rows.Add(
                TaskService.StatusText(st),
                t.Closed ? null : t.DueDate,
                t.Title,
                _service.CustomerOf(proj)?.Name ?? "",
                proj?.Name ?? "",
                _service.UserName(t.AssignedUserId),
                t.Recurrence.Describe(),
                t.EstimatedMinutes.HasValue ? TimeFormat.Format(t.EstimatedMinutes) : "",
                done && info.Worked > 0 ? TimeFormat.Format(info.Worked) : "",
                done ? info.Last : null);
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
        FillHistory();
    }

    private void FillHistory()
    {
        var t = SelectedTask;
        _history.Rows.Clear();
        _btnComplete.Enabled = t != null && !t.Closed;
        if (t == null) { _historyTitle.Text = "Geschiedenis"; return; }
        int total = _service.TotalWorked(t.Id);
        _historyTitle.Text = $"Geschiedenis – {t.Title}" + (total > 0 ? $"   ·   totaal gewerkt {TimeFormat.Format(total)} uur" : "") +
                             "   (dubbelklik om de gewerkte tijd te wijzigen)";
        foreach (var c in _service.History(t.Id))
        {
            int i = _history.Rows.Add(c.DueDate, c.CompletedAt, _service.UserName(c.CompletedBy),
                c.WorkedMinutes.HasValue ? TimeFormat.Format(c.WorkedMinutes) : "–", c.Note);
            _history.Rows[i].Tag = c;
        }
    }

    // ------------------------------------------------------------------ acties

    private DialogResult ShowDialogSafe(Form f)
    {
        _dialogOpen = true;
        try { using (f) return f.ShowDialog(this); }
        finally { _dialogOpen = false; }
    }

    private void NewCustomer()
    {
        using var f = new CustomerForm(_service, null);
        if (ShowDialogSafe(f) == DialogResult.OK && f.Saved != null) ReloadAll(KeyOf(f.Saved));
    }

    private void NewProject()
    {
        using var f = new ProjectForm(_service, _me, null, SelectedCustomer?.Id);
        if (ShowDialogSafe(f) == DialogResult.OK && f.Saved != null) ReloadAll(KeyOf(f.Saved));
    }

    private void EditProject()
    {
        switch (SelectedNode)
        {
            case Customer c:
                if (ShowDialogSafe(new CustomerForm(_service, c)) == DialogResult.OK) ReloadAll();
                break;
            case Project p:
                if (ShowDialogSafe(new ProjectForm(_service, _me, p)) == DialogResult.OK) ReloadAll();
                break;
            default:
                Ui.Info("Selecteer eerst een klant of project.");
                break;
        }
    }

    private void DeleteProject()
    {
        switch (SelectedNode)
        {
            case Customer c:
                int np = _service.Data.Projects.Count(p => p.CustomerId == c.Id);
                if (np > 0)
                {
                    Ui.Info($"Klant '{c.Name}' heeft nog {np} project(en).\nVerwijder die eerst of zet ze bij een andere klant (project → Wijzigen).\n\n" +
                            "Tip: u kunt een klant ook archiveren via 'Wijzigen'.");
                    return;
                }
                if (!Ui.Confirm($"Klant '{c.Name}' verwijderen?")) return;
                Ui.Try(() => _service.DeleteCustomer(c.Id));
                ReloadAll(AllKey);
                break;
            case Project p:
                int n = _service.Data.Tasks.Count(t => t.ProjectId == p.Id);
                if (!Ui.Confirm($"Project '{p.Name}' verwijderen?\n\nDaarmee worden ook {n} taak/taken verwijderd. " +
                                "De geregistreerde uren blijven bewaard in het urenoverzicht.\n" +
                                "Tip: u kunt een project ook archiveren via 'Wijzigen'.")) return;
                Ui.Try(() => _service.DeleteProject(p.Id));
                ReloadAll(KeyOf(_service.CustomerOf(p)));
                break;
            default:
                Ui.Info("Selecteer eerst een klant of project.");
                break;
        }
    }

    private void ShowReport() => ShowDialogSafe(new ReportForm(_service));

    private void EditWorkedTime()
    {
        if (_history.SelectedRows.Count == 0 || _history.SelectedRows[0].Tag is not Completion c)
        {
            Ui.Info("Selecteer eerst een gereedmelding in de geschiedenis.");
            return;
        }
        _dialogOpen = true;
        try
        {
            string? input = Ui.Prompt(this, "Gewerkte tijd wijzigen",
                $"Gewerkte tijd voor de gereedmelding van {c.CompletedAt:dddd d MMMM yyyy HH:mm} (uu:mm, bv. 1:30 of 1,5; leeg = geen tijd).",
                c.WorkedMinutes.HasValue ? TimeFormat.Format(c.WorkedMinutes) : "",
                text => _service.SetWorkedTime(c.Id, TimeFormat.Parse(text)));
            if (input != null) ReloadAll();
        }
        finally { _dialogOpen = false; }
    }

    private void NewTask()
    {
        if (!_service.Data.Projects.Any(p => !p.Archived))
        {
            Ui.Info("Maak eerst een klant en een project aan.");
            if (!_service.Data.Customers.Any(c => !c.Archived)) NewCustomer();
            if (_service.Data.Customers.Any(c => !c.Archived)) NewProject();
            if (!_service.Data.Projects.Any(p => !p.Archived)) return;
        }
        Guid? projectId = SelectedProject?.Id
                          ?? (SelectedNode is Customer c ? _service.Data.Projects.Where(p => p.CustomerId == c.Id && !p.Archived).OrderBy(p => p.Name).FirstOrDefault()?.Id : null);
        if (ShowDialogSafe(new TaskForm(_service, _me, null, projectId)) == DialogResult.OK) ReloadAll();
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
        if (!Ui.Confirm($"Taak '{t.Title}' verwijderen?\n\nDe geregistreerde uren blijven bewaard in het urenoverzicht.")) return;
        Ui.Try(() => _service.DeleteTask(t.Id));
        ReloadAll();
    }

    private void CompleteSelected()
    {
        var t = SelectedTask;
        if (t == null) { Ui.Info("Selecteer eerst een taak."); return; }
        if (t.Closed) { Ui.Info("Deze taak is al afgerond."); return; }
        var proj = _service.ProjectOf(t);
        using var f = new CompleteForm(t, _service.UserName(t.AssignedUserId), $"{_service.CustomerOf(proj)?.Name} / {proj?.Name}");
        _dialogOpen = true;
        try
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
        }
        finally { _dialogOpen = false; }
        DateTime? next = null;
        if (Ui.Try(() => next = _service.CompleteTask(t.Id, _me.Id, f.Note, f.CompletedAt, f.WorkedMinutes)))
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
