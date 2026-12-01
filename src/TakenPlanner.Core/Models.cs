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

public class Project
{
    public Guid Id { get; set; } = Guid.NewGuid();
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
}

public class AppData
{
    public int Version { get; set; } = 1;
    public List<User> Users { get; set; } = new();
    public List<Project> Projects { get; set; } = new();
    public List<TaskItem> Tasks { get; set; } = new();
    public List<Completion> Completions { get; set; } = new();
}
