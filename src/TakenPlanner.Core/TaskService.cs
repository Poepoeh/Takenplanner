namespace TakenPlanner.Core;

public enum TaskStatus { Overdue, Today, Upcoming, Closed }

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

    // ---------- Projecten ----------

    public Project SaveProject(Project p, Guid currentUser)
    {
        if (string.IsNullOrWhiteSpace(p.Name)) throw new InvalidOperationException("Geef het project een naam.");
        Update(d =>
        {
            var existing = d.Projects.FirstOrDefault(x => x.Id == p.Id);
            if (existing == null)
            {
                p.CreatedBy = currentUser;
                p.CreatedAt = DateTime.Now;
                d.Projects.Add(p);
            }
            else
            {
                existing.Name = p.Name.Trim();
                existing.Description = p.Description;
                existing.Archived = p.Archived;
            }
        });
        return p;
    }

    public void DeleteProject(Guid projectId)
    {
        Update(d =>
        {
            var taskIds = d.Tasks.Where(t => t.ProjectId == projectId).Select(t => t.Id).ToHashSet();
            d.Completions.RemoveAll(c => taskIds.Contains(c.TaskId));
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
                existing.Closed = t.Closed;
            }
        });
        return t;
    }

    public void DeleteTask(Guid taskId)
    {
        Update(d =>
        {
            d.Completions.RemoveAll(c => c.TaskId == taskId);
            d.Tasks.RemoveAll(t => t.Id == taskId);
        });
    }

    /// <summary>
    /// Meldt de huidige uitvoering gereed. Bij een terugkerende taak schuift de taak door naar de
    /// volgende datum; een eenmalige taak wordt afgesloten. Geeft de nieuwe datum terug (of null).
    /// </summary>
    public DateTime? CompleteTask(Guid taskId, Guid userId, string note, DateTime? completedAt = null)
    {
        DateTime when = completedAt ?? DateTime.Now;
        DateTime? next = null;
        Update(d =>
        {
            var t = d.Tasks.FirstOrDefault(x => x.Id == taskId)
                ?? throw new InvalidOperationException("De taak bestaat niet meer.");
            if (t.Closed) throw new InvalidOperationException("Deze taak is al afgerond.");
            d.Completions.Add(new Completion
            {
                TaskId = t.Id,
                DueDate = t.DueDate,
                CompletedAt = when,
                CompletedBy = userId,
                Note = note.Trim()
            });
            DateTime basis = t.Recurrence.Mode == RecurrenceMode.AfterCompletion ? when.Date : t.DueDate;
            next = t.Recurrence.Next(basis);
            if (next.HasValue) t.DueDate = next.Value;
            else t.Closed = true;
        });
        return next;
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
