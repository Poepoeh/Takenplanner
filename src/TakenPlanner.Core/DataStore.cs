using System.Text.Json;
using System.Text.Json.Serialization;

namespace TakenPlanner.Core;

/// <summary>
/// Slaat alle gegevens op in één JSON-bestand. Elke wijziging leest het bestand opnieuw in onder
/// een exclusieve bestandsvergrendeling, zodat meerdere gebruikers (ook vanaf verschillende pc's
/// met een gedeelde netwerkmap) tegelijk kunnen werken zonder elkaars wijzigingen te overschrijven.
/// </summary>
public class DataStore
{
    public const int MaxUsers = 5;
    public const string DefaultPassword = "welkom";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string FilePath { get; }

    public DataStore(string folder)
    {
        Directory.CreateDirectory(folder);
        FilePath = Path.Combine(folder, "takenplanner-data.json");
        // Alleen schrijven als het bestand nog niet bestaat (eerste start): maakt de 5 standaardgebruikers aan.
        if (!File.Exists(FilePath) || Load().Users.Count == 0) Update(_ => { });
    }

    /// <summary>Tijdstempel van de laatste wijziging, om te zien of een andere gebruiker iets heeft aangepast.</summary>
    public DateTime LastWriteUtc => File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;

    public AppData Load()
    {
        return WithRetry(() =>
        {
            if (!File.Exists(FilePath)) return Seed(new AppData());
            using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Read(fs);
        });
    }

    /// <summary>Voert een wijziging atomair uit en geeft de nieuwe stand terug.</summary>
    public AppData Update(Action<AppData> change)
    {
        return WithRetry(() =>
        {
            using var fs = new FileStream(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var data = fs.Length == 0 ? new AppData() : Read(fs);
            Seed(data);
            change(data);
            fs.SetLength(0);
            fs.Position = 0;
            JsonSerializer.Serialize(fs, data, JsonOptions);
            fs.Flush(true);
            return data;
        });
    }

    private static AppData Read(Stream s)
    {
        s.Position = 0;
        return JsonSerializer.Deserialize<AppData>(s, JsonOptions) ?? new AppData();
    }

    private static AppData Seed(AppData data)
    {
        if (data.Users.Count == 0)
        {
            for (int i = 1; i <= MaxUsers; i++)
            {
                data.Users.Add(new User
                {
                    UserName = $"gebruiker{i}",
                    DisplayName = i == 1 ? "Beheerder" : $"Gebruiker {i}",
                    PasswordHash = PasswordHasher.Hash(DefaultPassword),
                    IsAdmin = i == 1,
                    MustChangePassword = true
                });
            }
        }
        return data;
    }

    private static T WithRetry<T>(Func<T> action)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return action(); }
            catch (IOException) when (attempt < 40) { Thread.Sleep(50 + Random.Shared.Next(50)); }
        }
    }
}
