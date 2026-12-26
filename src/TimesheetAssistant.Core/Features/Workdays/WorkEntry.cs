namespace TimesheetAssistant.Core.Features.Workdays;

public sealed record WorkEntry(Guid Id, DateOnly WorkDate, string JiraId, string Title,
    string Description, int DurationMinutes, long CreationOrder);

public sealed record WorkEntryInput(string? JiraId, string? Title, string? Description, string? Duration);

public sealed record WorkEntryValues(string JiraId, string Title, string Description, int DurationMinutes);

public enum WorkdayType
{
    Ordinary,
    OutOfOffice
}

public sealed record JiraWorkItem(Guid Id, string JiraId, string Title);

public sealed record JiraWorkItemInput(string? JiraId, string? Title);

public enum JiraWorkItemFailure
{
    Validation,
    Duplicate,
    NotFound,
    Selected,
    Storage
}

public sealed record JiraWorkItemResult(bool IsSuccess, JiraWorkItemFailure? FailureReason = null,
    IReadOnlyDictionary<string, string>? Errors = null)
{
    public static JiraWorkItemResult Success() => new(true);

    public static JiraWorkItemResult Failure(JiraWorkItemFailure reason,
        IReadOnlyDictionary<string, string>? errors = null) => new(false, reason, errors);
}

public enum WorkdayChangeFailure
{
    StateChanged,
    WorkItemChanged,
    NoWorkItemSelected,
    NotFound,
    InvalidDate,
    Storage
}

public sealed record WorkdayChangeResult(bool IsSuccess, WorkdayChangeFailure? FailureReason = null)
{
    public static WorkdayChangeResult Success() => new(true);

    public static WorkdayChangeResult Failure(WorkdayChangeFailure reason) => new(false, reason);
}
