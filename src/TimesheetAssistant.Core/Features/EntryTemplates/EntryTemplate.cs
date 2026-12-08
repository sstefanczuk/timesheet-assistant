namespace TimesheetAssistant.Core.Features.EntryTemplates;

public sealed record EntryTemplate(Guid Id, string Name, string JiraId, string Title,
    string Description, int DurationMinutes)
{
    public string NameKey => EntryTemplateName.Normalize(Name);
}

public sealed record EntryTemplateInput(string? Name, string? JiraId, string? Title,
    string? Description, string? Duration);

public sealed record EntryTemplateValues(string Name, string JiraId, string Title,
    string Description, int DurationMinutes)
{
    public string NameKey => EntryTemplateName.Normalize(Name);
}

public static class EntryTemplateName
{
    public static string Normalize(string name) => name.Trim().ToUpperInvariant();
}

public enum EntryTemplateFailure
{
    Validation,
    DuplicateName,
    NotFound,
    Storage
}

public sealed record EntryTemplateResult(bool IsSuccess, EntryTemplateFailure? FailureReason = null,
    EntryTemplate? Template = null, IReadOnlyDictionary<string, string>? Errors = null)
{
    public static EntryTemplateResult Success(EntryTemplate? template = null) => new(true, Template: template);

    public static EntryTemplateResult Failure(EntryTemplateFailure reason,
        IReadOnlyDictionary<string, string>? errors = null) => new(false, reason, Errors: errors);
}

public sealed class EntryTemplateDuplicateNameException : Exception
{
    public EntryTemplateDuplicateNameException() : base("A template with this name already exists.")
    {
    }
}
