namespace TimesheetAssistant.Core.Features.EntryTemplates;

public interface IEntryTemplateStore
{
    Task<IReadOnlyList<EntryTemplate>> ReadTemplatesAsync(CancellationToken cancellationToken = default);

    Task<EntryTemplate> AddTemplateAsync(EntryTemplateValues values, CancellationToken cancellationToken = default);

    Task<EntryTemplate?> UpdateTemplateAsync(Guid id, EntryTemplateValues values,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteTemplateAsync(Guid id, CancellationToken cancellationToken = default);
}
