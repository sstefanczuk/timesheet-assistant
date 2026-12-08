using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.Core.Features.EntryTemplates;

public sealed class EntryTemplateService(IEntryTemplateStore store)
{
    public Task<IReadOnlyList<EntryTemplate>> ReadAsync(CancellationToken cancellationToken = default) =>
        store.ReadTemplatesAsync(cancellationToken);

    public async Task<EntryTemplateResult> SaveAsync(Guid? id, EntryTemplateInput input,
        CancellationToken cancellationToken = default)
    {
        var name = input.Name?.Trim() ?? string.Empty;
        var jiraId = input.JiraId?.Trim() ?? string.Empty;
        var title = input.Title?.Trim() ?? string.Empty;
        var description = input.Description?.Trim() ?? string.Empty;
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (name.Length == 0)
        {
            errors[nameof(input.Name)] = "Enter a template name.";
        }

        if (jiraId.Length == 0)
        {
            errors[nameof(input.JiraId)] = "Enter a Jira ID.";
        }

        if (title.Length == 0)
        {
            errors[nameof(input.Title)] = "Enter an item title.";
        }

        if (!DurationParser.TryParse(input.Duration, out var durationMinutes))
        {
            errors[nameof(input.Duration)] = "Enter 1–1440 minutes using hours and minutes, for example 6h 12m.";
        }

        if (errors.Count > 0)
        {
            return EntryTemplateResult.Failure(EntryTemplateFailure.Validation, errors.AsReadOnly());
        }

        var values = new EntryTemplateValues(name, jiraId, title, description, durationMinutes);

        try
        {
            var templates = await store.ReadTemplatesAsync(cancellationToken);
            if (id is { } templateId)
            {
                var existing = templates.FirstOrDefault(template => template.Id == templateId);

                if (existing is null)
                {
                    return EntryTemplateResult.Failure(EntryTemplateFailure.NotFound);
                }

                if (templates.Any(template => template.Id != templateId
                    && string.Equals(template.NameKey, values.NameKey, StringComparison.Ordinal)))
                {
                    return EntryTemplateResult.Failure(EntryTemplateFailure.DuplicateName,
                        NameError("A template with this name already exists."));
                }

                var updated = await store.UpdateTemplateAsync(templateId, values, cancellationToken);

                return updated is null
                    ? EntryTemplateResult.Failure(EntryTemplateFailure.NotFound)
                    : EntryTemplateResult.Success(updated);
            }

            if (templates.Any(template =>
                string.Equals(template.NameKey, values.NameKey, StringComparison.Ordinal)))
            {
                return EntryTemplateResult.Failure(EntryTemplateFailure.DuplicateName,
                    NameError("A template with this name already exists."));
            }

            return EntryTemplateResult.Success(await store.AddTemplateAsync(values, cancellationToken));
        }
        catch (EntryTemplateDuplicateNameException)
        {
            return EntryTemplateResult.Failure(EntryTemplateFailure.DuplicateName,
                NameError("A template with this name already exists."));
        }
        catch (WorkEntryStoreException)
        {
            return EntryTemplateResult.Failure(EntryTemplateFailure.Storage);
        }
    }

    public async Task<EntryTemplateResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            return await store.DeleteTemplateAsync(id, cancellationToken)
                ? EntryTemplateResult.Success()
                : EntryTemplateResult.Failure(EntryTemplateFailure.NotFound);
        }
        catch (WorkEntryStoreException)
        {
            return EntryTemplateResult.Failure(EntryTemplateFailure.Storage);
        }
    }

    private static IReadOnlyDictionary<string, string> NameError(string message) =>
        new Dictionary<string, string>(StringComparer.Ordinal) { [nameof(EntryTemplateInput.Name)] = message };
}
