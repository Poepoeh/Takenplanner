using TakenPlanner.Core;

namespace TakenPlanner;

/// <summary>Beheer van de 5 gebruikersaccounts (alleen voor beheerders).</summary>
public class UsersForm : Form
{
    private readonly TaskService _service;
    private readonly User _me;
    private readonly ListBox _list = new() { Width = 220, Height = 200 };
    private readonly TextBox _userName = new() { Width = 220 };
    private readonly TextBox _displayName = new() { Width = 220 };
    private readonly CheckBox _admin = new() { Text = "Beheerder", AutoSize = true };
    private readonly Label _state = new() { AutoSize = true, ForeColor = Color.DimGray };

    public UsersForm(TaskService service, User me)
    {
        _service = service;
        _me = me;
        Ui.SetupDialog(this, "Gebruikers beheren");

        var edit = Ui.Grid();
        Ui.AddRow(edit, "Inlognaam", _userName);
        Ui.AddRow(edit, "Weergavenaam", _displayName);
        Ui.AddRow(edit, "", _admin);
        Ui.AddRow(edit, "", _state);
        var save = new Button { Text = "Wijzigingen opslaan", AutoSize = true, MinimumSize = new Size(0, 32) };
        var reset = new Button { Text = $"Wachtwoord resetten naar '{DataStore.DefaultPassword}'", AutoSize = true, MinimumSize = new Size(0, 32) };
        save.Click += (_, _) => SaveSelected();
        reset.Click += (_, _) => ResetSelected();
        Ui.AddRow(edit, "", save);
        Ui.AddRow(edit, "", reset);

        var body = new TableLayoutPanel { ColumnCount = 2, AutoSize = true };
        body.Controls.Add(_list);
        body.Controls.Add(edit);
        var info = new Label
        {
            AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(560, 0), Margin = new Padding(3, 8, 3, 3),
            Text = $"Er zijn {DataStore.MaxUsers} vaste accounts. Wijzig de namen naar de mensen die met de Taakplanner werken. " +
                   "Na een reset moet de gebruiker bij het aanmelden zelf een nieuw wachtwoord kiezen."
        };
        body.Controls.Add(info);
        body.SetColumnSpan(info, 2);

        var close = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        var closeBtn = new Button { Text = "Sluiten", AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.OK };
        close.Controls.Add(closeBtn);
        CancelButton = closeBtn;
        Ui.WrapDialog(this, body, close);

        _list.SelectedIndexChanged += (_, _) => ShowSelected();
        FillList(null);
    }

    private User? Selected => _list.SelectedItem as User;

    private void FillList(Guid? keep)
    {
        _list.Items.Clear();
        foreach (var u in _service.Data.Users) _list.Items.Add(u);
        _list.SelectedItem = _service.Data.Users.FirstOrDefault(u => u.Id == keep) ?? _service.Data.Users.FirstOrDefault();
    }

    private void ShowSelected()
    {
        var u = Selected;
        if (u == null) return;
        _userName.Text = u.UserName;
        _displayName.Text = u.DisplayName;
        _admin.Checked = u.IsAdmin;
        _state.Text = u.MustChangePassword ? "Moet bij volgende aanmelding een wachtwoord kiezen." : "Heeft een eigen wachtwoord ingesteld.";
    }

    private void SaveSelected()
    {
        var u = Selected;
        if (u == null) return;
        if (u.Id == _me.Id && u.IsAdmin && !_admin.Checked && !Ui.Confirm("U neemt uzelf de beheerdersrechten af. Doorgaan?")) return;
        if (Ui.Try(() => _service.SaveUser(u.Id, _userName.Text, _displayName.Text, _admin.Checked)))
            FillList(u.Id);
    }

    private void ResetSelected()
    {
        var u = Selected;
        if (u == null) return;
        if (!Ui.Confirm($"Wachtwoord van {u.DisplayName} resetten naar '{DataStore.DefaultPassword}'?")) return;
        if (Ui.Try(() => _service.ResetPassword(u.Id)))
        {
            FillList(u.Id);
            Ui.Info($"Het wachtwoord van {u.DisplayName} is nu '{DataStore.DefaultPassword}'. Bij de volgende aanmelding moet een nieuw wachtwoord gekozen worden.");
        }
    }
}
