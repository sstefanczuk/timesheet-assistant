using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.UnitTests.Features.Workdays;

internal sealed class FakeWorkEntryStore : IWorkdayStore
{
    private readonly List<WorkEntry> _entries = [];
    private readonly HashSet<DateOnly> _outOfOfficeDates = [];
    private readonly List<JiraWorkItem> _workItems = [];

    private long _nextOrder;
    private Guid? _selectedWorkItemId;

    public bool Fail { get; set; }

    public List<WorkEntry>? LastRead { get; private set; }

    public int Calls { get; private set; }

    public Func<CancellationToken, Task>? BeforeHistoryReadAsync { get; set; }

    public List<(DateOnly BeforeExclusive, int DayLimit)> HistoryRequests { get; } = [];

    public async Task<WorkEntryHistoryPage> ReadHistoryAsync(DateOnly beforeExclusive, int dayLimit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dayLimit);
        HistoryRequests.Add((beforeExclusive, dayLimit));
        await BeforeHistoryAsync(cancellationToken);
        var days = HistoryDays().Where(day => day.Date < beforeExclusive).ToArray();

        return new WorkEntryHistoryPage(days.Take(dayLimit), days.Length > dayLimit);
    }

    public async Task<WorkEntryHistoryPage> ReadHistoryRangeAsync(DateOnly fromInclusive, DateOnly beforeExclusive,
        CancellationToken cancellationToken = default)
    {
        if (fromInclusive >= beforeExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(fromInclusive));
        }

        await BeforeHistoryAsync(cancellationToken);
        var days = HistoryDays().ToArray();

        return new WorkEntryHistoryPage(days.Where(day => day.Date >= fromInclusive && day.Date < beforeExclusive),
            days.Any(day => day.Date < fromInclusive));
    }

    private IEnumerable<WorkdaySnapshot> HistoryDays() => _entries.Select(entry => entry.WorkDate).Concat(_outOfOfficeDates)
        .Distinct().OrderByDescending(date => date).Select(date => ReadDay(date));

    private async Task BeforeHistoryAsync(CancellationToken cancellationToken)
    {
        BeforeOperation();

        if (BeforeHistoryReadAsync is not null)
        {
            await BeforeHistoryReadAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    public Task<IReadOnlyList<WorkEntry>> ReadAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        LastRead = _entries.Where(e => e.WorkDate == date).OrderBy(e => e.CreationOrder).ToList();

        return Task.FromResult<IReadOnlyList<WorkEntry>>(LastRead);
    }

    public Task<WorkdaySnapshot> ReadDayAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var entries = _entries.Where(entry => entry.WorkDate == date).OrderBy(entry => entry.CreationOrder).ToArray();
        LastRead = entries.ToList();
        return Task.FromResult(new WorkdaySnapshot(date, Array.AsReadOnly(entries),
            _outOfOfficeDates.Contains(date) ? WorkdayType.OutOfOffice : WorkdayType.Ordinary));
    }

    public Task<WorkdayChangeResult> MarkOutOfOfficeAsync(DateOnly date, WorkdaySnapshot expected,
        Guid selectedWorkItemId, CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var current = ReadDay(date);

        if (!SameSnapshot(current, expected))
        {
            return Task.FromResult(WorkdayChangeResult.Failure(WorkdayChangeFailure.StateChanged));
        }

        if (_selectedWorkItemId != selectedWorkItemId)
        {
            return Task.FromResult(WorkdayChangeResult.Failure(WorkdayChangeFailure.WorkItemChanged));
        }

        var item = _workItems.SingleOrDefault(workItem => workItem.Id == selectedWorkItemId);

        if (item is null)
        {
            return Task.FromResult(WorkdayChangeResult.Failure(WorkdayChangeFailure.WorkItemChanged));
        }

        _entries.RemoveAll(entry => entry.WorkDate == date);
        _entries.Add(new WorkEntry(Guid.NewGuid(), date, item.JiraId, item.Title, string.Empty,
            WorkdayTotals.TargetMinutes, ++_nextOrder));
        _outOfOfficeDates.Add(date);

        return Task.FromResult(WorkdayChangeResult.Success());
    }

    public Task<WorkdayChangeResult> ReturnToOrdinaryAsync(DateOnly date, WorkdaySnapshot expected,
        CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var current = ReadDay(date);

        if (!SameSnapshot(current, expected) || current.Type != WorkdayType.OutOfOffice)
        {
            return Task.FromResult(WorkdayChangeResult.Failure(WorkdayChangeFailure.StateChanged));
        }

        _entries.RemoveAll(entry => entry.WorkDate == date);
        _outOfOfficeDates.Remove(date);

        return Task.FromResult(WorkdayChangeResult.Success());
    }

    private WorkdaySnapshot ReadDay(DateOnly date) => new(date,
        _entries.Where(entry => entry.WorkDate == date).OrderBy(entry => entry.CreationOrder).ToArray(),
        _outOfOfficeDates.Contains(date) ? WorkdayType.OutOfOffice : WorkdayType.Ordinary);

    private static bool SameSnapshot(WorkdaySnapshot actual, WorkdaySnapshot expected) =>
        actual.Date == expected.Date && actual.Type == expected.Type && actual.Entries.SequenceEqual(expected.Entries);

    public Task<WorkEntry> AddAsync(DateOnly date, WorkEntryValues values, CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        if (_outOfOfficeDates.Contains(date))
        {
            throw new WorkEntryStoreException("Cannot add entries to an Out of Office day.", failureReason: WorkdayFailure.OutOfOffice);
        }

        var entry = new WorkEntry(Guid.NewGuid(), date, values.JiraId, values.Title, values.Description, values.DurationMinutes, ++_nextOrder);
        _entries.Add(entry);

        return Task.FromResult(entry);
    }

    public Task<WorkEntry?> UpdateAsync(Guid id, DateOnly date, WorkEntryValues values, CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        if (_outOfOfficeDates.Contains(date))
        {
            throw new WorkEntryStoreException("Cannot update entries on an Out of Office day.", failureReason: WorkdayFailure.OutOfOffice);
        }

        var index = _entries.FindIndex(e => e.Id == id && e.WorkDate == date);

        if (index < 0)
        {
            return Task.FromResult<WorkEntry?>(null);
        }

        var entry = _entries[index] with
        {
            JiraId = values.JiraId,
            Title = values.Title,
            Description = values.Description,
            DurationMinutes = values.DurationMinutes
        };

        _entries[index] = entry;

        return Task.FromResult<WorkEntry?>(entry);
    }

    public Task<bool> DeleteAsync(Guid id, DateOnly date, CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        if (_outOfOfficeDates.Contains(date))
        {
            throw new WorkEntryStoreException("Cannot delete entries on an Out of Office day.", failureReason: WorkdayFailure.OutOfOffice);
        }

        return Task.FromResult(_entries.RemoveAll(e => e.Id == id && e.WorkDate == date) == 1);
    }

    public Task<IReadOnlyList<JiraWorkItem>> ReadJiraWorkItemsAsync(CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        return Task.FromResult<IReadOnlyList<JiraWorkItem>>(_workItems.OrderBy(item => item.JiraId).ToArray());
    }

    public Task<Guid?> ReadSelectedWorkItemIdAsync(CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        return Task.FromResult(_selectedWorkItemId);
    }

    public Task<JiraWorkItem?> AddJiraWorkItemAsync(string jiraId, string title, CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var item = new JiraWorkItem(Guid.NewGuid(), jiraId, title);
        _workItems.Add(item);

        return Task.FromResult<JiraWorkItem?>(item);
    }

    public Task<JiraWorkItem?> UpdateJiraWorkItemAsync(Guid id, string jiraId, string title, CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var index = _workItems.FindIndex(item => item.Id == id);

        if (index < 0)
        {
            return Task.FromResult<JiraWorkItem?>(null);
        }

        var item = _workItems[index] with { JiraId = jiraId, Title = title };
        _workItems[index] = item;

        return Task.FromResult<JiraWorkItem?>(item);
    }

    public Task<bool> DeleteJiraWorkItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        BeforeOperation();
        var deleted = id != _selectedWorkItemId && _workItems.RemoveAll(item => item.Id == id) == 1;

        return Task.FromResult(deleted);
    }

    public Task<bool> SelectOutOfOfficeWorkItemAsync(Guid? id, CancellationToken cancellationToken = default)
    {
        BeforeOperation();

        if (id.HasValue && !_workItems.Any(item => item.Id == id.Value))
        {
            return Task.FromResult(false);
        }

        _selectedWorkItemId = id;

        return Task.FromResult(true);
    }

    private void BeforeOperation()
    {
        Calls++;

        if (Fail)
        {
            throw new WorkEntryStoreException("Simulated storage failure.");
        }
    }
}
