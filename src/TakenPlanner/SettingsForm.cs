namespace TakenPlanner;

/// <summary>Kies waar het gegevensbestand staat (lokaal of op een gedeelde netwerkmap).</summary>
public class SettingsForm : Form
{
    private readonly TextBox _folder = new() { Width = 420 };

    public SettingsForm(AppConfig config)
    {
        Ui.SetupDialog(this, "Gegevensmap");
        _folder.Text = config.DataFolder;
        var browse = new Button { Text = "Bladeren…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _folder.Text, Description = "Kies de map voor het gegevensbestand" };
            if (dlg.ShowDialog(this) == DialogResult.OK) _folder.Text = dlg.SelectedPath;
        };
        var def = new Button { Text = "Standaard", AutoSize = true };
        def.Click += (_, _) => _folder.Text = AppConfig.DefaultDataFolder;

        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(_folder);
        row.Controls.Add(browse);
        row.Controls.Add(def);
        var grid = Ui.Grid();
        Ui.AddRow(grid, "Map", row);
        var info = new Label
        {
            AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(560, 0),
            Text = "Standaard staan de gegevens op deze pc en kunnen alle Windows-gebruikers van deze pc ermee werken.\n" +
                   "Werkt u met meerdere pc's? Kies dan op elke pc dezelfde gedeelde netwerkmap (bijv. \\\\server\\TakenPlanner)."
        };
        Ui.AddRow(grid, "", info);

        Ui.WrapDialog(this, grid, Ui.Buttons(this, "Opslaan", () =>
        {
            string f = _folder.Text.Trim();
            if (f.Length == 0) throw new InvalidOperationException("Kies een map.");
            Directory.CreateDirectory(f);
            string test = Path.Combine(f, ".schrijftest");
            File.WriteAllText(test, "ok");
            File.Delete(test);
            config.DataFolder = f;
            config.Save();
        }));
    }
}
