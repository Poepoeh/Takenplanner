namespace TakenPlanner.Core;

public enum TaskStatus { Overdue, Today, Upcoming, Closed }

public record MonthTotal(int Year, int Month, int Count, int WorkedMinutes, int EstimatedMinutes);

/// <summary>Bedrijfslogica bovenop de <see cref="DataStore"/>.</summary>
public class TaskService
{
    private readonly DataStore _store;
    public AppData Data { get; private set; } = new();

    private DateTime _stamp;

    public TaskService(DataStore store)
    {
        _store = store;
        Refresh();
    }

    public void Refresh()
    {
        _stamp = _store.LastWriteUtc;
        Data = _store.Load();
    }

    /// <summary>Laadt opnieuw als het bestand (door iemand anders) gewijzigd is. Geeft true als er iets nieuws is.</summary>
    public bool RefreshIfChanged()
    {
        if (_store.LastWriteUtc == _stamp) return false;
        Refresh();
        return true;
    }

    private void Update(Action<AppData> change)
    {
        Data = _store.Update(change);
        _stamp = _store.LastWriteUtc;
    }

    // ---------- Gebruikers ----------

    public IReadOnlyList<User> ActiveUsers => Data.Users.Where(u => u.Active).ToList();

    public User? Login(string userName, string password)
    {
        Refresh();
        var u = Data.Users.FirstOrDefault(x => x.Active &&
            string.Equals(x.UserName, userName, StringComparison.OrdinalIgnoreCase));
        return u != null && PasswordHasher.Verify(password, u.PasswordHash) ? u : null;
    }

    public void ChangePassword(Guid userId, string newPassword)
    {
        ValidatePassword(newPassword);
        string hash = PasswordHasher.Hash(newPassword);
        Update(d =>
        {
            var u = d.Users.Single(x => x.Id == userId);
            u.PasswordHash = hash;
            u.MustChangePassword = false;
        });
    }

    public void ResetPassword(Guid userId)
    {
        string hash = PasswordHasher.Hash(DataStore.DefaultPassword);
        Update(d =>
        {
            var u = d.Users.Single(x => x.Id == userId);
            u.PasswordHash = hash;
            u.MustChangePassword = true;
        });
    }

    public void SaveUser(Guid userId, string userName, string displayName, bool isAdmin)
    {
        userName = userName.Trim();
        displayName = displayName.Trim();
        if (userName.Length == 0 || displayName.Length == 0)
            throw new InvalidOperationException("Gebruikersnaam en naam zijn verplicht.");
        Update(d =>
        {
            if (d.Users.Any(x => x.Id != userId && string.Equals(x.UserName, userName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"De gebruikersnaam '{userName}' bestaat al.");
            var u = d.Users.Single(x => x.Id == userId);
            if (u.IsAdmin && !isAdmin && d.Users.Count(x => x.IsAdmin) == 1)
                throw new InvalidOperationException("Er moet minimaal één beheerder overblijven.");
            u.UserName = userName;
            u.DisplayName = displayName;
            u.IsAdmin = isAdmin;
        });
    }

    public static void ValidatePassword(string pw)
    {
        if (pw.Length < 6) throw new InvalidOperationException("Het wachtwoord moet minimaal 6 tekens lang zijn.");
        if (pw == DataStore.DefaultPassword) throw new InvalidOperationException("Kies een ander wachtwoord dan het standaardwachtwoord.");
    }

    public string UserName(Guid? id) =>
        id == null ? "Iedereen" : Data.Users.FirstOrDefault(u => u.Id == id)?.DisplayName ?? "(onbekend)";

    // ---------- Klanten ----------

    public Customer? CustomerOf(Project? p) => p == null ? null : Data.Customers.FirstOrDefault(c => c.Id == p.CustomerId);
    public Project? ProjectOf(TaskItem t) => Data.Projects.FirstOrDefault(p => p.Id == t.ProjectId);
    public Customer? CustomerOf(TaskItem t) => CustomerOf(ProjectOf(t));

    /// <summary>Eerste kleur uit het palet die nog niet door een klant gebruikt wordt.</summary>
    public string NextCustomerColor()
    {
        var used = Data.Customers.Select(c => c.Color.ToUpperInvariant()).ToHashSet();
        return Customer.Palette.FirstOrDefault(c => !used.Contains(c.ToUpperInvariant()))
               ?? Customer.Palette[Data.Customers.Count % Customer.Palette.Length];
    }

    public static string NormalizeColor(string? color)
    {
        string c = (color ?? "").Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$"))
            throw new InvalidOperationException("Kies een geldige kleur.");
        return c.ToUpperInvariant();
    }

    public Customer SaveCustomer(Customer c)
    {
        if (string.IsNullOrWhiteSpace(c.Name)) throw new InvalidOperationException("Geef de klant een naam.");
        string color = NormalizeColor(c.Color);
        Update(d =>
        {
            if (d.Customers.Any(x => x.Id != c.Id && string.Equals(x.Name.Trim(), c.Name.Trim(), StringComparison.CurrentCultureIgnoreCase)))
                throw new InvalidOperationException($"Er is al een klant met de naam '{c.Name.Trim()}'.");
            var existing = d.Customers.FirstOrDefault(x => x.Id == c.Id);
            if (existing == null)
            {
                c.Name = c.Name.Trim();
                c.Color = color;
                c.CreatedAt = DateTime.Now;
                d.Customers.Add(c);
            }
            else
            {
                existing.Name = c.Name.Trim();
                existing.Description = c.Description;
                existing.Color = color;
                existing.Archived = c.Archived;
            }
        });
        return c;
    }

    public void DeleteCustomer(Guid customerId)
    {
        Update(d =>
        {
            int n = d.Projects.Count(p => p.CustomerId == customerId);
            if (n > 0)
                throw new InvalidOperationException($"Deze klant heeft nog {n} project(en). Verplaats of verwijder die eerst.");
            d.Customers.RemoveAll(c => c.Id == customerId);
        });
    }

    // ---------- Projecten ----------

    public Project SaveProject(Project p, Guid currentUser)
    {
        if (string.IsNullOrWhiteSpace(p.Name)) throw new InvalidOperationException("Geef het project een naam.");
        Update(d =>
        {
            if (!d.Customers.Any(c => c.Id == p.CustomerId))
                throw new InvalidOperationException("Kies een klant voor het project.");
            var existing = d.Projects.FirstOrDefault(x => x.Id == p.Id);
            if (existing == null)
            {
                p.Name = p.Name.Trim();
                p.CreatedBy = currentUser;
                p.CreatedAt = DateTime.Now;
                d.Projects.Add(p);
            }
            else
            {
                existing.Name = p.Name.Trim();
                existing.Description = p.Description;
                existing.Archived = p.Archived;
                existing.CustomerId = p.CustomerId;
            }
        });
        return p;
    }

    /// <summary>Verwijdert een project en de taken. De urenhistorie (gereedmeldingen) blijft bewaard voor de overzichten.</summary>
    public void DeleteProject(Guid projectId)
    {
        Update(d =>
        {
            d.Tasks.RemoveAll(t => t.ProjectId == projectId);
            d.Projects.RemoveAll(p => p.Id == projectId);
        });
    }

    // ---------- Taken ----------

    public TaskItem SaveTask(TaskItem t, Guid currentUser)
    {
        if (string.IsNullOrWhiteSpace(t.Title)) throw new InvalidOperationException("Geef de taak een titel.");
        if (t.Recurrence.Interval < 1) t.Recurrence.Interval = 1;
        if (t.Recurrence.Type is RecurrenceType.Monthly or RecurrenceType.Yearly && t.Recurrence.AnchorDay == 0)
            t.Recurrence.AnchorDay = t.DueDate.Day;
        ValidateMinutes(t.EstimatedMinutes, "geschatte tijd");
        Update(d =>
        {
            if (!d.Projects.Any(p => p.Id == t.ProjectId))
                throw new InvalidOperationException("Het project bestaat niet meer.");
            var existing = d.Tasks.FirstOrDefault(x => x.Id == t.Id);
            if (existing == null)
            {
                t.CreatedBy = currentUser;
                t.CreatedAt = DateTime.Now;
                d.Tasks.Add(t);
            }
            else
            {
                existing.ProjectId = t.ProjectId;
                existing.Title = t.Title.Trim();
                existing.Description = t.Description;
                existing.AssignedUserId = t.AssignedUserId;
                existing.DueDate = t.DueDate.Date;
                existing.Recurrence = t.Recurrence.Clone();
                existing.EstimatedMinutes = t.EstimatedMinutes;
                existing.Closed = t.Closed;
            }
        });
        return t;
    }

    /// <summary>Verwijdert een taak. De urenhistorie (gereedmeldingen) blijft bewaard voor de overzichten.</summary>
    public void DeleteTask(Guid taskId)
    {
        Update(d => d.Tasks.RemoveAll(t => t.Id == taskId));
    }

    private static void ValidateMinutes(int? minutes, string what)
    {
        if (minutes is < 0 or > TimeFormat.MaxMinutes)
            throw new InvalidOperationException($"De {what} moet tussen 0 en 999 uur liggen.");
    }

    /// <summary>
    /// Meldt de huidige uitvoering gereed, met de gewerkte tijd (die telt op de dag van gereedmelding).
    /// Bij een terugkerende taak schuift de taak door naar de volgende datum; een eenmalige taak wordt
    /// afgesloten. Geeft de nieuwe datum terug (of null).
    /// </summary>
    public DateTime? CompleteTask(Guid taskId, Guid userId, string note, DateTime? completedAt = null, int? workedMinutes = null)
    {
        DateTime when = completedAt ?? DateTime.Now;
        ValidateMinutes(workedMinutes, "gewerkte tijd");
        DateTime? next = null;
        Update(d =>
        {
            var t = d.Tasks.FirstOrDefault(x => x.Id == taskId)
                ?? throw new InvalidOperationException("De taak bestaat niet meer.");
            if (t.Closed) throw new InvalidOperationException("Deze taak is al afgerond.");
            var p = d.Projects.FirstOrDefault(x => x.Id == t.ProjectId);
            var k = p == null ? null : d.Customers.FirstOrDefault(x => x.Id == p.CustomerId);
            d.Completions.Add(new Completion
            {
                TaskId = t.Id,
                DueDate = t.DueDate,
                CompletedAt = when,
                CompletedBy = userId,
                Note = note.Trim(),
                WorkedMinutes = workedMinutes,
                EstimatedMinutes = t.EstimatedMinutes,
                TaskTitle = t.Title,
                ProjectId = p?.Id ?? Guid.Empty,
                ProjectName = p?.Name ?? "",
                CustomerId = k?.Id ?? Guid.Empty,
                CustomerName = k?.Name ?? ""
            });
            DateTime basis = t.Recurrence.Mode == RecurrenceMode.AfterCompletion ? when.Date : t.DueDate;
            next = t.Recurrence.Next(basis);
            if (next.HasValue) t.DueDate = next.Value;
            else t.Closed = true;
        });
        return next;
    }

    /// <summary>Past de gewerkte tijd van een eerdere gereedmelding aan (bijv. een tikfout).</summary>
    public void SetWorkedTime(Guid completionId, int? workedMinutes)
    {
        ValidateMinutes(workedMinutes, "gewerkte tijd");
        Update(d =>
        {
            var c = d.Completions.FirstOrDefault(x => x.Id == completionId)
                ?? throw new InvalidOperationException("Deze gereedmelding bestaat niet meer.");
            c.WorkedMinutes = workedMinutes;
        });
    }

    /// <summary>Draait de laatste gereedmelding van een taak terug.</summary>
    public void UndoLastCompletion(Guid taskId)
    {
        Update(d =>
        {
            var t = d.Tasks.FirstOrDefault(x => x.Id == taskId)
                ?? throw new InvalidOperationException("De taak bestaat niet meer.");
            var last = d.Completions.Where(c => c.TaskId == taskId).OrderByDescending(c => c.CompletedAt).FirstOrDefault()
                ?? throw new InvalidOperationException("Deze taak is nog nooit gereedgemeld.");
            d.Completions.Remove(last);
            t.DueDate = last.DueDate;
            t.Closed = false;
        });
    }

    public IEnumerable<Completion> History(Guid taskId) =>
        Data.Completions.Where(c => c.TaskId == taskId).OrderByDescending(c => c.CompletedAt);

    /// <summary>Totaal gewerkte tijd van een taak over alle gereedmeldingen.</summary>
    public int TotalWorked(Guid taskId) => Data.Completions.Where(c => c.TaskId == taskId).Sum(c => c.WorkedMinutes ?? 0);

    // ---------- Urenoverzicht ----------

    /// <summary>Alle gereedmeldingen in een maand (op datum van gereedmelding), optioneel voor één klant.</summary>
    public List<Completion> CompletionsInMonth(int year, int month, Guid? customerId = null) =>
        Data.Completions
            .Where(c => c.CompletedAt.Year == year && c.CompletedAt.Month == month)
            .Where(c => customerId == null || c.CustomerId == customerId)
            .OrderBy(c => c.CompletedAt).ToList();

    /// <summary>Totalen per maand van een jaar (index 0 = januari).</summary>
    public MonthTotal[] YearTotals(int year, Guid? customerId = null)
    {
        var result = Enumerable.Range(1, 12).Select(m => new MonthTotal(year, m, 0, 0, 0)).ToArray();
        foreach (var c in Data.Completions.Where(c => c.CompletedAt.Year == year && (customerId == null || c.CustomerId == customerId)))
        {
            var r = result[c.CompletedAt.Month - 1];
            result[c.CompletedAt.Month - 1] = r with
            {
                Count = r.Count + 1,
                WorkedMinutes = r.WorkedMinutes + (c.WorkedMinutes ?? 0),
                EstimatedMinutes = r.EstimatedMinutes + (c.EstimatedMinutes ?? 0)
            };
        }
        return result;
    }

    /// <summary>Huidige naam van klant/project als die nog bestaat, anders de naam van toen.</summary>
    public string CustomerNameOf(Completion c) => Data.Customers.FirstOrDefault(x => x.Id == c.CustomerId)?.Name ?? c.CustomerName;
    public string ProjectNameOf(Completion c) => Data.Projects.FirstOrDefault(x => x.Id == c.ProjectId)?.Name ?? c.ProjectName;
    public string TaskTitleOf(Completion c) => Data.Tasks.FirstOrDefault(x => x.Id == c.TaskId)?.Title ?? c.TaskTitle;
    public string CustomerColorOf(Completion c) => Data.Customers.FirstOrDefault(x => x.Id == c.CustomerId)?.Color ?? Customer.Palette[^1];

    /// <summary>CSV (puntkomma, voor Nederlandse Excel) van de gereedmeldingen in een maand.</summary>
    public string MonthCsv(int year, int month, Guid? customerId = null)
    {
        static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Datum;Klant;Project;Taak;Gepland voor;Gereed gemeld door;Geschat (uur);Gewerkt (uur);Opmerking");
        foreach (var c in CompletionsInMonth(year, month, customerId))
            sb.AppendLine(string.Join(";",
                c.CompletedAt.ToString("dd-MM-yyyy"), Q(CustomerNameOf(c)), Q(ProjectNameOf(c)), Q(TaskTitleOf(c)),
                c.DueDate.ToString("dd-MM-yyyy"), Q(UserName(c.CompletedBy)),
                TimeFormat.Hours(c.EstimatedMinutes), TimeFormat.Hours(c.WorkedMinutes), Q(c.Note.Replace("\r", " ").Replace("\n", " "))));
        return sb.ToString();
    }

    public static TaskStatus StatusOf(TaskItem t, DateTime today)
    {
        if (t.Closed) return TaskStatus.Closed;
        if (t.DueDate.Date < today.Date) return TaskStatus.Overdue;
        if (t.DueDate.Date == today.Date) return TaskStatus.Today;
        return TaskStatus.Upcoming;
    }

    public static string StatusText(TaskStatus s) => s switch
    {
        TaskStatus.Overdue => "Open · te laat",
        TaskStatus.Today => "Open · vandaag",
        TaskStatus.Upcoming => "Open",
        TaskStatus.Closed => "✔ Afgerond",
        _ => ""
    };
}
