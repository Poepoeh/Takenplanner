using TakenPlanner.Core;

namespace TakenPlanner.Web;

public record LoginRequest(string UserName, string Password);
public record PasswordRequest(string? OldPassword, string NewPassword);
public record CustomerRequest(string Name, string? Description, string Color, bool Archived);
public record ProjectRequest(Guid CustomerId, string Name, string? Description, bool Archived);
public record WorkedRequest(string? Worked);
public record TaskRequest(Guid ProjectId, string Title, string? Description, Guid? AssignedUserId, DateTime DueDate, Recurrence Recurrence, string? Estimated);
public record CompleteRequest(string? Note, DateTime? CompletedAt, string? Worked);
public record PreviewRequest(DateTime Start, Recurrence Recurrence, int Count = 5);
public record UserRequest(string UserName, string DisplayName, bool IsAdmin);

public record MeDto(Guid Id, string UserName, string DisplayName, bool IsAdmin, bool MustChangePassword);
public record UserDto(Guid Id, string DisplayName);
public record AdminUserDto(Guid Id, string UserName, string DisplayName, bool IsAdmin, bool MustChangePassword);
public record CustomerDto(Guid Id, string Name, string Description, string Color, bool Archived);
public record ProjectDto(Guid Id, Guid CustomerId, string Name, string Description, bool Archived, DateTime CreatedAt, string CreatedBy);
public record TaskDto(Guid Id, Guid ProjectId, string Title, string Description, Guid? AssignedUserId, DateTime DueDate,
    Recurrence Recurrence, bool Closed, string Status, string RecurrenceText, DateTime? LastCompletedAt, string? LastCompletedBy,
    int? EstimatedMinutes, int WorkedTotalMinutes);
public record CompletionDto(Guid Id, Guid TaskId, DateTime DueDate, DateTime CompletedAt, string CompletedBy, string Note,
    int? WorkedMinutes, int? EstimatedMinutes);
public record ReportRowDto(Guid Id, DateTime CompletedAt, DateTime DueDate, Guid CustomerId, string Customer, string Color,
    Guid ProjectId, string Project, string Task, string CompletedBy, int? EstimatedMinutes, int? WorkedMinutes, string Note);
public record DataDto(DateTime Today, MeDto Me, List<UserDto> Users, List<CustomerDto> Customers, List<ProjectDto> Projects, List<TaskDto> Tasks);
