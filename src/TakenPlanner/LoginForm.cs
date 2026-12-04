using TakenPlanner.Core;

namespace TakenPlanner;

public class LoginForm : Form
{
    private readonly TaskService _service;
    private readonly ComboBox _user = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly TextBox _password = new() { UseSystemPasswordChar = true, Width = 260 };
    public User? LoggedIn { get; private set; }

    public LoginForm(TaskService service)
    {
        _service = service;
        Ui.SetupDialog(this, Ui.AppName + " – Aanmelden");
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;

        var header = new Label
        {
            Text = Ui.AppName,
            Font = BrandFonts.Head(16F),
            ForeColor = Ui.Accent,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            Margin = new Padding(3, 0, 3, 12)
        };

        var grid = Ui.Grid();
        var logo = Ui.Logo();
        if (logo != null)
        {
            grid.Controls.Add(logo);
            grid.SetColumnSpan(logo, 2);
        }
        grid.Controls.Add(header);
        grid.SetColumnSpan(header, 2);
        Ui.AddRow(grid, "Gebruiker", _user);
        Ui.AddRow(grid, "Wachtwoord", _password);

        foreach (var u in service.ActiveUsers) _user.Items.Add(u);
        if (_user.Items.Count > 0) _user.SelectedIndex = 0;

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Aanmelden", DoLogin));
        Shown += (_, _) => _password.Focus();
    }

    private void DoLogin()
    {
        if (_user.SelectedItem is not User selected) throw new InvalidOperationException("Kies een gebruiker.");
        var u = _service.Login(selected.UserName, _password.Text);
        if (u == null)
        {
            _password.SelectAll();
            _password.Focus();
            throw new InvalidOperationException("Onjuist wachtwoord.");
        }
        if (u.MustChangePassword)
        {
            Ui.Info("Dit is de eerste keer dat u zich aanmeldt (of uw wachtwoord is gereset).\nKies een eigen wachtwoord.");
            using var cp = new ChangePasswordForm(_service, u, requireOld: false);
            if (cp.ShowDialog(this) != DialogResult.OK)
                throw new InvalidOperationException("U moet eerst een eigen wachtwoord kiezen.");
        }
        LoggedIn = u;
    }
}

public class ChangePasswordForm : Form
{
    private readonly TextBox _old = new() { UseSystemPasswordChar = true, Width = 240 };
    private readonly TextBox _new1 = new() { UseSystemPasswordChar = true, Width = 240 };
    private readonly TextBox _new2 = new() { UseSystemPasswordChar = true, Width = 240 };

    public ChangePasswordForm(TaskService service, User user, bool requireOld)
    {
        Ui.SetupDialog(this, $"Wachtwoord wijzigen – {user.DisplayName}");
        var grid = Ui.Grid();
        if (requireOld) Ui.AddRow(grid, "Huidig wachtwoord", _old);
        Ui.AddRow(grid, "Nieuw wachtwoord", _new1);
        Ui.AddRow(grid, "Herhaal nieuw wachtwoord", _new2);
        var hint = new Label { Text = "Minimaal 6 tekens.", AutoSize = true, ForeColor = Color.DimGray };
        grid.Controls.Add(new Label());
        grid.Controls.Add(hint);

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () =>
        {
            if (requireOld && service.Login(user.UserName, _old.Text) == null)
                throw new InvalidOperationException("Het huidige wachtwoord is onjuist.");
            if (_new1.Text != _new2.Text)
                throw new InvalidOperationException("De nieuwe wachtwoorden zijn niet gelijk.");
            service.ChangePassword(user.Id, _new1.Text);
        }));
    }
}
