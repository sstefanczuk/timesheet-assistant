using Shouldly;
using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.UnitTests.Features.Workdays;

public sealed class OutstandingDaysTests
{
    [Fact]
    public void InitialStart_UsesMondayOfPreviousWeek()
    {
        // Arrange
        var monday = new DateOnly(2026, 12, 7);

        // Act
        var result = OutstandingDays.InitialStart(monday);

        // Assert
        result.ShouldBe(new DateOnly(2026, 11, 30));
    }

    [Fact]
    public void Find_ExcludesWeekendAndToday_ButKeepsOlderDays()
    {
        // Arrange
        var today = new DateOnly(2026, 12, 7);
        var state = new OutstandingDaysState(new DateOnly(2026, 11, 27));

        // Act
        var dates = OutstandingDays.Find(state, today);

        // Assert
        dates.ShouldBe(new[] { new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 30),
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4) });
    }

    [Fact]
    public void Find_KeepsEarlierOutstandingDaysWhenWeekAdvances()
    {
        // Arrange
        var state = new OutstandingDaysState(new DateOnly(2026, 11, 30));

        // Act
        var dates = OutstandingDays.Find(state, new DateOnly(2026, 12, 14));

        // Assert
        dates.First().ShouldBe(new DateOnly(2026, 11, 30));
        dates.Last().ShouldBe(new DateOnly(2026, 12, 11));
        dates.Count.ShouldBe(10);
    }
}
