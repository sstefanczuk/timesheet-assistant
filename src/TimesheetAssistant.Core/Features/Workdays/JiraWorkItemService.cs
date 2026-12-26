namespace TimesheetAssistant.Core.Features.Workdays;

public sealed class JiraWorkItemService(IJiraWorkItemStore store)
{
    public Task<IReadOnlyList<JiraWorkItem>> ReadAsync(CancellationToken cancellationToken = default) =>
        store.ReadJiraWorkItemsAsync(cancellationToken);

    public async Task<JiraWorkItem?> ReadSelectedAsync(CancellationToken cancellationToken = default)
    {
        var selectedId = await store.ReadSelectedWorkItemIdAsync(cancellationToken);

        return selectedId is { } id
            ? (await store.ReadJiraWorkItemsAsync(cancellationToken)).FirstOrDefault(item => item.Id == id)
            : null;
    }

    public async Task<JiraWorkItemResult> SaveAsync(Guid? id, JiraWorkItemInput input,
        CancellationToken cancellationToken = default)
    {
        var jiraId = input.JiraId?.Trim() ?? string.Empty;
        var title = input.Title?.Trim() ?? string.Empty;
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (jiraId.Length == 0)
        {
            errors[nameof(input.JiraId)] = "Enter a Jira ID.";
        }

        if (title.Length == 0)
        {
            errors[nameof(input.Title)] = "Enter a title.";
        }

        if (errors.Count > 0)
        {
            return JiraWorkItemResult.Failure(JiraWorkItemFailure.Validation, errors.AsReadOnly());
        }

        var items = await store.ReadJiraWorkItemsAsync(cancellationToken);

        if (id.HasValue && !items.Any(item => item.Id == id.Value))
        {
            return JiraWorkItemResult.Failure(JiraWorkItemFailure.NotFound);
        }

        if (items.Any(item => item.Id != id && item.JiraId.Equals(jiraId, StringComparison.OrdinalIgnoreCase)))
        {
            return JiraWorkItemResult.Failure(JiraWorkItemFailure.Duplicate,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [nameof(input.JiraId)] = "A Work Item with this Jira ID already exists."
                }.AsReadOnly());
        }

        if (id is { } existingId)
        {
            await store.UpdateJiraWorkItemAsync(existingId, jiraId, title, cancellationToken);
        }
        else
        {
            await store.AddJiraWorkItemAsync(jiraId, title, cancellationToken);
        }

        return JiraWorkItemResult.Success();
    }

    public async Task<JiraWorkItemResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await store.ReadSelectedWorkItemIdAsync(cancellationToken) == id)
        {
            return JiraWorkItemResult.Failure(JiraWorkItemFailure.Selected);
        }

        return await store.DeleteJiraWorkItemAsync(id, cancellationToken)
            ? JiraWorkItemResult.Success()
            : JiraWorkItemResult.Failure(JiraWorkItemFailure.NotFound);
    }

    public Task<bool> SelectAsync(Guid? id, CancellationToken cancellationToken = default) =>
        store.SelectOutOfOfficeWorkItemAsync(id, cancellationToken);
}
