using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TakenPlanner.Core;

/// <summary>Het gegevensbestand kan niet gelezen of geschreven worden (meestal: ontbrekende Windows-rechten).</summary>
public class DataAccessException : Exception
{
    public DataAccessException(string message, Exception? inner = null) : base(message, inner) { }
}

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

    public string Folder { get; }

    public DataStore(string folder)
    {
        Folder = Path.GetFullPath(folder);
        FilePath = Path.Combine(Folder, "takenplanner-data.json");
        try { Directory.CreateDirectory(Folder); }
        catch (UnauthorizedAccessException ex) { throw NoAccess(ex); }

        // In C:\ProgramData mag standaard alleen degene die een bestand aanmaakte het wijzigen.
        // Geef alle gebruikers van deze pc (en de webserver-service) schrijfrechten, zodat de Windows-app
        // en de webversie onder verschillende accounts met hetzelfde bestand kunnen werken.
        if (OperatingSystem.IsWindows() && IsUnderProgramData(Folder)) TryGrantUsersModify();

        // Alleen schrijven als het bestand nog niet bestaat (eerste start): maakt de 5 standaardgebruikers aan.
        if (!File.Exists(FilePath) || Load().Users.Count == 0) Update(_ => { });
        EnsureWritable();
    }

    private static bool IsUnderProgramData(string folder)
    {
        string pd = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        return pd.Length > 0 && folder.StartsWith(pd, StringComparison.OrdinalIgnoreCase);
    }

    [SupportedOSPlatform("windows")]
    private void TryGrantUsersModify()
    {
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        const FileSystemRights rights = FileSystemRights.Modify | FileSystemRights.Synchronize;
        try
        {
            var dir = new DirectoryInfo(Folder);
            var acl = dir.GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(users, rights,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            dir.SetAccessControl(acl);
        }
        catch { /* geen eigenaar/beheerder: dan kan het niet, EnsureWritable meldt het zo nodig */ }
        try
        {
            if (!File.Exists(FilePath)) return;
            var file = new FileInfo(FilePath);
            var acl = file.GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(users, rights, AccessControlType.Allow));
            file.SetAccessControl(acl);
        }
        catch { /* idem */ }
    }

    /// <summary>Controleert bij het opstarten dat er geschreven mag worden, met een duidelijke melding als dat niet zo is.</summary>
    private void EnsureWritable()
    {
        try
        {
            using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        }
        catch (UnauthorizedAccessException ex) { throw NoAccess(ex); }
        catch (IOException) { /* tijdelijk in gebruik door een ander: geen probleem */ }
    }

    private DataAccessException NoAccess(Exception inner)
    {
        string msg = $"Geen schrijfrechten op het gegevensbestand '{FilePath}' voor het account '{Environment.UserDomainName}\\{Environment.UserName}'.";
        if (OperatingSystem.IsWindows())
            msg += "\n\nOplossing: open een Opdrachtprompt als administrator en voer uit:\n" +
                   $"icacls \"{Folder}\" /grant *S-1-5-32-545:(OI)(CI)M /T\n\n" +
                   "Daarna het programma opnieuw starten.";
        return new DataAccessException(msg, inner);
    }

    /// <summary>Tijdstempel van de laatste wijziging, om te zien of een andere gebruiker iets heeft aangepast.</summary>
    public DateTime LastWriteUtc => File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;

    public AppData Load()
    {
        return WithRetry(() =>
        {
            if (!File.Exists(FilePath)) return Seed(new AppData());
            using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Seed(Read(fs));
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

    /// <summary>Brengt gegevens van een oudere versie naar de huidige opzet (zonder iets weg te gooien).</summary>
    private static void Migrate(AppData data)
    {
        // Elk project hoort bij een klant. Projecten zonder (bestaande) klant komen onder "Algemeen".
        var customerIds = data.Customers.Select(c => c.Id).ToHashSet();
        if (data.Projects.Any(p => !customerIds.Contains(p.CustomerId)))
        {
            if (!customerIds.Contains(Customer.DefaultId))
                data.Customers.Add(new Customer { Id = Customer.DefaultId, Name = Customer.DefaultName, Color = Customer.Palette[^1] });
            foreach (var p in data.Projects.Where(p => !customerIds.Contains(p.CustomerId)))
                p.CustomerId = Customer.DefaultId;
        }
        // Oude gereedmeldingen aanvullen met namen voor de urenhistorie.
        foreach (var c in data.Completions.Where(c => c.TaskTitle.Length == 0))
        {
            var t = data.Tasks.FirstOrDefault(x => x.Id == c.TaskId);
            var p = t == null ? null : data.Projects.FirstOrDefault(x => x.Id == t.ProjectId);
            var k = p == null ? null : data.Customers.FirstOrDefault(x => x.Id == p.CustomerId);
            c.TaskTitle = t?.Title ?? "(verwijderde taak)";
            c.ProjectId = p?.Id ?? Guid.Empty;
            c.ProjectName = p?.Name ?? "";
            c.CustomerId = k?.Id ?? Guid.Empty;
            c.CustomerName = k?.Name ?? "";
        }
        data.Version = AppData.CurrentVersion;
    }

    private static AppData Seed(AppData data)
    {
        Migrate(data);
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

    private T WithRetry<T>(Func<T> action)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return action(); }
            catch (UnauthorizedAccessException ex) { throw NoAccess(ex); }
            catch (IOException) when (attempt < 40) { Thread.Sleep(50 + Random.Shared.Next(50)); }
        }
    }
}
