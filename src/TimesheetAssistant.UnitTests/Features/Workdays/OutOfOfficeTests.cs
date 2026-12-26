using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.UnitTests.Features.Workdays;

public sealed class OutOfOfficeTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    [Fact]
    public void History_page_preserves_the_out_of_office_day_type()
    {
        // Arrange
        var day = new WorkdaySnapshot(Today.AddDays(-1), [], WorkdayType.OutOfOffice);

        // Act
        var page = new WorkEntryHistoryPage([day], hasOlder: false);

        // Assert
        page.Days.ShouldHaveSingleItem().Type.ShouldBe(WorkdayType.OutOfOffice);
    }

    [Fact]
    public async Task Marking_day_replaces_entries_with_selected_item_and_returning_leaves_day_empty()
    {
        // Arrange
        var store = new FakeWorkEntryStore();
        var catalog = await store.AddJiraWorkItemAsync("OOO-1", "Out of Office");
        await store.SelectOutOfOfficeWorkItemAsync(catalog!.Id);
        var old = await store.AddAsync(Today, new WorkEntryValues("A-1", "Old task", "Old description", 432));
        var service = new WorkdayService(store, () => Today);
        await service.LoadAsync(Today);
        var expected = service.Snapshot!;

        // Act
        var marked = await service.MarkOutOfOfficeAsync(Today, expected, catalog.Id);
        var outOfOffice = await store.ReadDayAsync(Today);
        var returned = await service.ReturnToOrdinaryAsync(Today, outOfOffice);
        var ordinary = await store.ReadDayAsync(Today);

        // Assert
        marked.IsSuccess.ShouldBeTrue();
        outOfOffice.Type.ShouldBe(WorkdayType.OutOfOffice);
        outOfOffice.Entries.ShouldHaveSingleItem().Id.ShouldNotBe(old.Id);
        outOfOffice.Entries[0].JiraId.ShouldBe("OOO-1");
        outOfOffice.Entries[0].DurationMinutes.ShouldBe(432);
        returned.IsSuccess.ShouldBeTrue();
        ordinary.Type.ShouldBe(WorkdayType.Ordinary);
        ordinary.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Out_of_office_day_rejects_regular_entry_changes_and_summary_has_no_mywork_rows()
    {
        // Arrange
        var store = new FakeWorkEntryStore();
        var item = await store.AddJiraWorkItemAsync("OOO-1", "Out of Office");
        await store.SelectOutOfOfficeWorkItemAsync(item!.Id);
        var service = new WorkdayService(store, () => Today);
        var expected = await store.ReadDayAsync(Today);
        await service.MarkOutOfOfficeAsync(Today, expected, item.Id);
        var snapshot = await store.ReadDayAsync(Today);

        // Act
        var add = await service.AddAsync(Today, new WorkEntryInput("A-1", "Task", "Description", "1h"));
        var summary = WorkdaySummary.Create(snapshot);

        // Assert
        add.FailureReason.ShouldBe(WorkdayFailure.OutOfOffice);
        summary.Type.ShouldBe(WorkdayType.OutOfOffice);
        summary.JiraRows.ShouldHaveSingleItem().JiraId.ShouldBe("OOO-1");
        summary.JiraTotalMinutes.ShouldBe(432);
        summary.MyWorkRows.ShouldBeEmpty();
        summary.MyWorkTotalMinutes.ShouldBe(0);
    }

    [Fact]
    public async Task Marking_rejects_stale_snapshot_without_replacing_new_entries()
    {
        // Arrange
        var store = new FakeWorkEntryStore();
        var item = await store.AddJiraWorkItemAsync("OOO-1", "Out of Office");
        await store.SelectOutOfOfficeWorkItemAsync(item!.Id);
        var first = await store.AddAsync(Today, new WorkEntryValues("A-1", "First", "", 60));
        var expected = await store.ReadDayAsync(Today);
        var second = await store.AddAsync(Today, new WorkEntryValues("A-2", "Second", "", 60));

        // Act
        var result = await store.MarkOutOfOfficeAsync(Today, expected, item.Id);
        var current = await store.ReadDayAsync(Today);

        // Assert
        result.FailureReason.ShouldBe(WorkdayChangeFailure.StateChanged);
        current.Type.ShouldBe(WorkdayType.Ordinary);
        current.Entries.ShouldBe([first, second]);
    }
}
