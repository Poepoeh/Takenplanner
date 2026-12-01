using System.Globalization;
using TakenPlanner.Core;

namespace TakenPlanner;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var nl = new CultureInfo("nl-NL");
        CultureInfo.DefaultThreadCurrentCulture = nl;
        CultureInfo.DefaultThreadCurrentUICulture = nl;
        Thread.CurrentThread.CurrentCulture = nl;
        Thread.CurrentThread.CurrentUICulture = nl;

        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => Ui.Error(e.Exception.Message);

        while (true)
        {
            TaskService service;
            var config = AppConfig.Load();
            try
            {
                service = new TaskService(new DataStore(config.DataFolder));
            }
            catch (Exception ex)
            {
                Ui.Error($"Het gegevensbestand in '{config.DataFolder}' kan niet worden geopend:\n{ex.Message}\n\n" +
                         "Kies een andere gegevensmap.");
                using var sf = new SettingsForm(config);
                if (sf.ShowDialog() != DialogResult.OK) return;
                continue;
            }

            using var login = new LoginForm(service);
            if (login.ShowDialog() != DialogResult.OK || login.LoggedIn == null) return;

            using var main = new MainForm(service, login.LoggedIn);
            Application.Run(main);
            if (!main.LogoutRequested) return;
        }
    }
}
