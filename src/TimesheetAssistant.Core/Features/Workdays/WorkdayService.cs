namespace TimesheetAssistant.Core.Features.Workdays;

public enum WorkdayFailure
{
    Validation,
    NotFound,
    Storage,
    OutOfOffice
}

public sealed record WorkdayResult
{
    private WorkdayResult(bool isSuccess, WorkdayFailure? failureReason = null,
        IReadOnlyDictionary<string, string>? errors = null)
    {
        IsSuccess = isSuccess;
        FailureReason = failureReason;
        Errors = errors;
    }

    public bool IsSuccess { get; }

    public WorkdayFailure? FailureReason { get; }

    public IReadOnlyDictionary<string, string>? Errors { get; }

    public static WorkdayResult Success()
    {
        return new WorkdayResult(true);
    }

    public static WorkdayResult Failure(WorkdayFailure reason, IReadOnlyDictionary<string, string>? errors = null)
    {
        return new WorkdayResult(false, reason, errors);
    }
}

public sealed record WorkdaySnapshot(DateOnly Date, IReadOnlyList<WorkEntry> Entries,
    WorkdayType Type = WorkdayType.Ordinary)
{
    public WorkdayTotals Totals => WorkdayTotals.Calculate(Entries);
}

public sealed record WorkdayDateSuggestionResult(bool IsSuccess, DateOnly? SuggestedDate,
    WorkdayFailure? FailureReason = null)
{
    public static WorkdayDateSuggestionResult Success(DateOnly date) => new(true, date);

    public static WorkdayDateSuggestionResult Failure(WorkdayFailure reason) => new(false, null, reason);
}

public sealed class WorkdayService(IWorkdayStore store, Func<DateOnly> localToday)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public WorkdaySnapshot? Snapshot { get; private set; }

    public async Task<WorkdayDateSuggestionResult> SuggestNextIncompleteWeekdayAsync(DateOnly sourceDate,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            var today = localToday();

            if (sourceDate >= today)
            {
                return WorkdayDateSuggestionResult.Success(today);
            }

            var firstCandidate = sourceDate.AddDays(1);
            WorkEntryHistoryPage days;
            IReadOnlyList<WorkEntry>? todayEntries = null;

            if (firstCandidate < today)
            {
                if (today < DateOnly.MaxValue)
                {
                    days = await store.ReadHistoryRangeAsync(firstCandidate, today.AddDays(1), cancellationToken);
                }
                else
                {
                    days = await store.ReadHistoryRangeAsync(firstCandidate, today, cancellationToken);
                    todayEntries = await store.ReadAsync(today, cancellationToken);
                }
            }
            else
            {
                days = new WorkEntryHistoryPage([], false);
                todayEntries = await store.ReadAsync(today, cancellationToken);
            }

            var totalsByDate = days.Days.ToDictionary(day => day.Date, day => day.Totals.TotalMinutes);

            if (todayEntries is not null)
            {
                totalsByDate[today] = WorkdayTotals.Calculate(todayEntries).TotalMinutes;
            }

            var candidate = firstCandidate;

            while (candidate <= today)
            {
                if (candidate.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                    && (!totalsByDate.TryGetValue(candidate, out var totalMinutes)
                        || totalMinutes < WorkdayTotals.TargetMinutes))
                {
                    return WorkdayDateSuggestionResult.Success(candidate);
                }

                if (candidate == today)
                {
                    break;
                }

                candidate = candidate.AddDays(1);
            }

            return WorkdayDateSuggestionResult.Success(today);
        }
        catch (WorkEntryStoreException)
        {
            return WorkdayDateSuggestionResult.Failure(WorkdayFailure.Storage);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<WorkdayResult> LoadAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        LoadAsync(date, null, cancellationToken);

    public Task<WorkdayResult> LoadEntryAsync(DateOnly date, Guid id, CancellationToken cancellationToken = default) =>
        LoadAsync(date, id, cancellationToken);

    private Task<WorkdayResult> LoadAsync(DateOnly date, Guid? requiredEntryId, CancellationToken cancellationToken) =>
        ExecuteAsync(async () =>
        {
            if (date > localToday())
            {
                return InvalidDate();
            }

            var day = await store.ReadDayAsync(date, cancellationToken);

            if (requiredEntryId.HasValue && !day.Entries.Any(entry => entry.Id == requiredEntryId.Value))
            {
                return WorkdayResult.Failure(WorkdayFailure.NotFound);
            }

            Snapshot = day;

            return WorkdayResult.Success();
        }, cancellationToken);

    public Task<WorkdayResult> AddAsync(DateOnly date, WorkEntryInput input, CancellationToken cancellationToken = default) =>
        SaveAsync(null, date, input, cancellationToken);

    public Task<WorkdayResult> UpdateAsync(Guid id, DateOnly date, WorkEntryInput input, CancellationToken cancellationToken = default) =>
        SaveAsync(id, date, input, cancellationToken);

    private Task<WorkdayResult> SaveAsync(Guid? id, DateOnly date, WorkEntryInput input, CancellationToken cancellationToken) =>
        ExecuteAsync(async () =>
        {
            var validation = WorkEntryValidator.Validate(date, localToday(), input);

            if (!validation.IsValid)
            {
                return WorkdayResult.Failure(WorkdayFailure.Validation, validation.Errors);
            }

            if ((await store.ReadDayAsync(date, cancellationToken)).Type == WorkdayType.OutOfOffice)
            {
                return WorkdayResult.Failure(WorkdayFailure.OutOfOffice);
            }

            var entry = id.HasValue
                ? await store.UpdateAsync(id.Value, date, validation.Values!, cancellationToken)
                : await store.AddAsync(date, validation.Values!, cancellationToken);

            if (entry is null)
            {
                return WorkdayResult.Failure(WorkdayFailure.NotFound);
            }

            if (Snapshot?.Date == date)
            {
                var entries = Snapshot.Entries
                    .Where(e => e.Id != entry.Id)
                    .Append(entry)
                    .OrderBy(e => e.CreationOrder)
                    .ToArray();

                Snapshot = new WorkdaySnapshot(date, Array.AsReadOnly(entries));
            }

            return WorkdayResult.Success();
        }, cancellationToken);

    public Task<WorkdayResult> DeleteAsync(Guid id, DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            if (date > localToday())
            {
                return InvalidDate();
            }

            if ((await store.ReadDayAsync(date, cancellationToken)).Type == WorkdayType.OutOfOffice)
            {
                return WorkdayResult.Failure(WorkdayFailure.OutOfOffice);
            }

            if (!await store.DeleteAsync(id, date, cancellationToken))
            {
                return WorkdayResult.Failure(WorkdayFailure.NotFound);
            }

            if (Snapshot?.Date == date)
            {
                var entries = Snapshot.Entries.Where(e => e.Id != id).ToArray();
                Snapshot = new WorkdaySnapshot(date, Array.AsReadOnly(entries));
            }

            return WorkdayResult.Success();
        }, cancellationToken);

    public Task<WorkdayChangeResult> MarkOutOfOfficeAsync(DateOnly date, WorkdaySnapshot expected,
        Guid selectedWorkItemId, CancellationToken cancellationToken = default) => ExecuteDayChangeAsync(async () =>
    {
        if (date > localToday())
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.InvalidDate);
        }

        return await store.MarkOutOfOfficeAsync(date, expected, selectedWorkItemId, cancellationToken);
    }, cancellationToken);

    public Task<WorkdayChangeResult> ReturnToOrdinaryAsync(DateOnly date, WorkdaySnapshot expected,
        CancellationToken cancellationToken = default) => ExecuteDayChangeAsync(async () =>
    {
        if (date > localToday())
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.InvalidDate);
        }

        return await store.ReturnToOrdinaryAsync(date, expected, cancellationToken);
    }, cancellationToken);

    private async Task<WorkdayResult> ExecuteAsync(Func<Task<WorkdayResult>> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            return await operation();
        }
        catch (WorkEntryStoreException exception)
        {
            return WorkdayResult.Failure(exception.FailureReason ?? WorkdayFailure.Storage);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<WorkdayChangeResult> ExecuteDayChangeAsync(Func<Task<WorkdayChangeResult>> operation,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            var result = await operation();

            if (result.IsSuccess && Snapshot?.Date is { } date)
            {
                Snapshot = await store.ReadDayAsync(date, cancellationToken);
            }

            return result;
        }
        catch (WorkEntryStoreException)
        {
            return WorkdayChangeResult.Failure(WorkdayChangeFailure.Storage);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static WorkdayResult InvalidDate()
    {
        var errors = new Dictionary<string, string>
        {
            ["WorkDate"] = "Work date cannot be in the future."
        };

        return WorkdayResult.Failure(WorkdayFailure.Validation, errors.AsReadOnly());
    }
}
