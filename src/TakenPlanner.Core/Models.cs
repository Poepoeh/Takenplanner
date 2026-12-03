namespace TakenPlanner.Core;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool MustChangePassword { get; set; } = true;
    public bool Active { get; set; } = true;

    public override string ToString() => DisplayName;
}

public class Customer
{
    /// <summary>Vaste id voor de klant waaronder projecten uit versie 1 (zonder klant) komen te staan.</summary>
    public static readonly Guid DefaultId = new("8c7f1e2a-0000-4000-8000-000000000001");
    public const string DefaultName = "Algemeen";

    public static readonly string[] Palette =
    {
        "#0B6E99", "#D9730D", "#0F7B6C", "#AD1A72", "#6940A5",
        "#C4554D", "#2E7D32", "#B8860B", "#1565C0", "#5A6B7B"
    };

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Kleur als #RRGGBB; de projecten van de klant krijgen dezelfde kleur.</summary>
    public string Color { get; set; } = Palette[0];
    public bool Archived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public override string ToString() => Name;
}

public class Project
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool Archived { get; set; }

    public override string ToString() => Name;
}

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Null = taak is voor iedereen.</summary>
    public Guid? AssignedUserId { get; set; }
    /// <summary>Datum waarop de eerstvolgende uitvoering gepland staat.</summary>
    public DateTime DueDate { get; set; } = DateTime.Today;
    public Recurrence Recurrence { get; set; } = new();
    /// <summary>Geschatte tijd per uitvoering, in minuten (null = niet ingevuld).</summary>
    public int? EstimatedMinutes { get; set; }
    /// <summary>True als een eenmalige taak (of een reeks die voorbij de einddatum is) klaar is.</summary>
    public bool Closed { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Completion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime CompletedAt { get; set; }
    public Guid CompletedBy { get; set; }
    public string Note { get; set; } = "";
    /// <summary>Gewerkte tijd voor deze uitvoering, in minuten. Telt mee op de dag van gereedmelding.</summary>
    public int? WorkedMinutes { get; set; }
    /// <summary>Geschatte tijd zoals die gold op het moment van gereedmelden.</summary>
    public int? EstimatedMinutes { get; set; }

    // Momentopname bij gereedmelden, zodat de urenhistorie blijft kloppen als een taak, project
    // of klant later hernoemd of verwijderd wordt.
    public string TaskTitle { get; set; } = "";
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; } = "";
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
}

public class AppData
{
    public const int CurrentVersion = 2;
    public int Version { get; set; } = CurrentVersion;
    public List<User> Users { get; set; } = new();
    public List<Customer> Customers { get; set; } = new();
    public List<Project> Projects { get; set; } = new();
    public List<TaskItem> Tasks { get; set; } = new();
    public List<Completion> Completions { get; set; } = new();
}
