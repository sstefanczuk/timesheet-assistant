namespace TimesheetAssistant.Core.Features.Workdays;

public sealed record OutstandingDaysState(DateOnly StartDate);

public interface IOutstandingDaysStore
{
    Task<OutstandingDaysState> ReadStateAsync(DateOnly initialStart, CancellationToken cancellationToken = default);

}

public static class OutstandingDays
{
    public static DateOnly InitialStart(DateOnly today)
    {
        var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;

        return today.AddDays(-daysSinceMonday - 7);
    }

    public static IReadOnlyList<DateOnly> Find(OutstandingDaysState state, DateOnly today)
    {
        var dates = new List<DateOnly>();

        for (var date = state.StartDate; date < today; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                dates.Add(date);
            }
        }

        return dates.AsReadOnly();
    }
}
