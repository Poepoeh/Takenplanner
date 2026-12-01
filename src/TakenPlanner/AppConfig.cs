using System.Text.Json;

namespace TakenPlanner;

/// <summary>Instellingen van deze pc: waar staat het gegevensbestand?</summary>
public class AppConfig
{
    public string DataFolder { get; set; } = DefaultDataFolder;

    public static string BaseFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TakenPlanner");
    public static string DefaultDataFolder => BaseFolder;
    private static string ConfigPath => Path.Combine(BaseFolder, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
                return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath)) ?? new AppConfig();
        }
        catch { /* val terug op standaard */ }
        return new AppConfig();
    }

    public void Save()
    {
        Directory.CreateDirectory(BaseFolder);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
