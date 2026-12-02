using TakenPlanner.Core;

namespace TakenPlanner.Web;

public record LoginRequest(string UserName, string Password);
public record PasswordRequest(string? OldPassword, string NewPassword);
public record ProjectRequest(string Name, string? Description, bool Archived);
public record TaskRequest(Guid ProjectId, string Title, string? Description, Guid? AssignedUserId, DateTime DueDate, Recurrence Recurrence);
public record CompleteRequest(string? Note, DateTime? CompletedAt);
public record PreviewRequest(DateTime Start, Recurrence Recurrence, int Count = 5);
public record UserRequest(string UserName, string DisplayName, bool IsAdmin);

public record MeDto(Guid Id, string UserName, string DisplayName, bool IsAdmin, bool MustChangePassword);
public record UserDto(Guid Id, string DisplayName);
public record AdminUserDto(Guid Id, string UserName, string DisplayName, bool IsAdmin, bool MustChangePassword);
public record ProjectDto(Guid Id, string Name, string Description, bool Archived, DateTime CreatedAt, string CreatedBy);
public record TaskDto(Guid Id, Guid ProjectId, string Title, string Description, Guid? AssignedUserId, DateTime DueDate,
    Recurrence Recurrence, bool Closed, string Status, string RecurrenceText, DateTime? LastCompletedAt, string? LastCompletedBy);
public record CompletionDto(Guid Id, Guid TaskId, DateTime DueDate, DateTime CompletedAt, string CompletedBy, string Note);
public record DataDto(DateTime Today, MeDto Me, List<UserDto> Users, List<ProjectDto> Projects, List<TaskDto> Tasks);
