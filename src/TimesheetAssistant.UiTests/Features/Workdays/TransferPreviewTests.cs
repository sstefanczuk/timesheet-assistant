using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class TransferPreviewTests
{
    [Fact]
    public async Task Transfer_read_failure_preserves_previous_history_until_retry()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            await workday.AddAsync("KEEP-1", "Existing", "", "1h");
            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var change = connection.CreateCommand();
                change.CommandText = """
                    INSERT INTO work_entries(entry_id, work_date, jira_id, title, description, duration_minutes)
                    VALUES ($id, $date, 'NEW-1', 'Later', '', 60);
                    DROP TABLE transfer_status;
                    """;
                change.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
                change.Parameters.AddWithValue("$date", DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd"));
                change.ExecuteNonQuery();
            }

            await application.Page.GetByRole(AriaRole.Button, new() { Name = "Refresh", Exact = true }).ClickAsync();
            await Expect(application.Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Outstanding days could not be refreshed");
            await Expect(workday.Rows).ToHaveCountAsync(1);
            await Expect(workday.Rows.First).ToContainTextAsync("KEEP-1");

            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var restore = connection.CreateCommand();
                restore.CommandText = "CREATE TABLE transfer_status (work_date TEXT PRIMARY KEY NOT NULL, jira INTEGER NOT NULL CHECK(jira IN (0, 1)), mywork INTEGER NOT NULL CHECK(mywork IN (0, 1))) STRICT;";
                restore.ExecuteNonQuery();
            }

            await application.Page.GetByRole(AriaRole.Button, new() { Name = "Retry history" }).ClickAsync();
            await Expect(workday.Rows).ToHaveCountAsync(2);
            await Expect(workday.Rows.Last).ToContainTextAsync("NEW-1");
        });
    }

    [Fact]
    public async Task Missing_entry_deletion_does_not_clear_saved_confirmations()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            await workday.AddAsync("SET-3", "Stale", "", "7h 12m");
            await workday.OpenSummaryAsync();
            var dialog = application.Page.Locator("dialog.summary-dialog");
            await ConfirmBothAsync(dialog);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var delete = connection.CreateCommand();
                delete.CommandText = "DELETE FROM work_entries WHERE jira_id = 'SET-3';";
                delete.ExecuteNonQuery();
            }

            await workday.Rows.First.GetByRole(AriaRole.Button, new() { Name = "Delete entry" }).ClickAsync();
            await application.Page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await Expect(application.Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Could not delete");
            await application.DisposeAsync();
            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var verify = check.CreateCommand();
            verify.CommandText = "SELECT jira + mywork FROM transfer_status;";
            Assert.Equal(2L, (long)verify.ExecuteScalar()!);
        });
    }

    [Fact]
    public async Task Edit_and_delete_reset_confirmations_and_failed_confirmation_can_be_retried()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            await workday.AddAsync("SET-2", "Before", "", "7h 12m");
            await workday.OpenSummaryAsync();
            var dialog = application.Page.Locator("dialog.summary-dialog");
            using (var locked = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                locked.Open();
                using var transaction = locked.BeginTransaction();
                using var command = locked.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "UPDATE outstanding_tracking SET start_date = start_date;";
                command.ExecuteNonQuery();
                await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer" }).ClickAsync();
                await Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Could not update transfer status",
                    new() { Timeout = application.UiTimeoutMilliseconds });
                await Expect(dialog.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
                transaction.Rollback();
            }

            await ConfirmBothAsync(dialog);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await workday.Rows.First.GetByRole(AriaRole.Button, new() { Name = "Edit entry" }).ClickAsync();
            await workday.Field("Item title").FillAsync("After");
            await workday.SaveAsync("Entry updated.");
            await Expect(workday.DailyTotals.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await Expect(workday.DailyTotals.Locator("[title='Not transferred to MyWork']")).ToBeVisibleAsync();
            await workday.OpenSummaryAsync();
            await ConfirmBothAsync(dialog);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await workday.DeleteAsync(0, confirm: true);
            await application.DisposeAsync();

            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var verify = check.CreateCommand();
            verify.CommandText = "SELECT COUNT(*) FROM transfer_status;";
            Assert.Equal(0L, (long)verify.ExecuteScalar()!);
        });
    }

    private static async Task ConfirmBothAsync(ILocator dialog)
    {
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "Jira" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "MyWork" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm MyWork transfer" }).ClickAsync();
    }

    [Fact]
    public async Task Settled_earlier_day_stays_in_history_and_undo_restores_outstanding_action()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var editor = new WorkdayScreen(application);
            await editor.ReadyAsync();
            var date = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                date = date.AddDays(-1);
            }

            await editor.DateAsync(date.ToString("yyyy-MM-dd"));
            await editor.AddAsync("SET-1", "Earlier", "", "7h 12m");
            var day = application.Page.Locator($"tbody[data-work-date='{date:yyyy-MM-dd}']");
            await Expect(day.Locator(".add-entry-button")).ToBeVisibleAsync();
            await editor.OpenSummaryAsync();
            var dialog = application.Page.Locator("dialog.summary-dialog");
            await dialog.GetByRole(AriaRole.Tab, new() { Name = "MyWork" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm MyWork transfer" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Tab, new() { Name = "Jira" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Expect(day.GetByText("SET-1", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(day.Locator(".add-entry-button")).ToHaveCountAsync(0);
            await application.DisposeAsync();
            application = await scenario.LaunchAsync();
            editor = new WorkdayScreen(application);
            await editor.ReadyAsync();
            await editor.EnsureDateVisibleAsync(date);
            day = application.Page.Locator($"tbody[data-work-date='{date:yyyy-MM-dd}']");
            await Expect(day.GetByText("SET-1", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(day.Locator(".add-entry-button")).ToHaveCountAsync(0);
            await day.Locator("button.summary-button").ClickAsync();
            dialog = application.Page.Locator("dialog.summary-dialog");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Undo Jira confirmation" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Expect(day.Locator(".add-entry-button")).ToBeVisibleAsync();
        });
    }

    [Fact]
    public async Task Badges_follow_each_system_for_the_selected_day()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var launch = await scenario.LaunchAsync();
            var workday = new WorkdayScreen(launch);
            await workday.ReadyAsync();
            await workday.AddAsync("TEST-1", "Preview", "", "7h 12m");
            var jira = workday.DailyTotals.Locator("[title='Not transferred to Jira']");
            var myWork = workday.DailyTotals.Locator("[title='Not transferred to MyWork']");
            await Expect(jira).ToBeVisibleAsync();
            await Expect(myWork).ToBeVisibleAsync();
            await workday.OpenSummaryAsync();
            var dialog = launch.Page.Locator("dialog.summary-dialog");
            await Expect(dialog.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer" }).ClickAsync();
            await Expect(dialog.Locator("[title='Transferred to Jira']")).ToBeVisibleAsync();
            await dialog.GetByRole(AriaRole.Tab, new() { Name = "MyWork" }).ClickAsync();
            await Expect(dialog.Locator("[title='Not transferred to MyWork']")).ToBeVisibleAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Confirm MyWork transfer" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Expect(workday.DailyTotals.Locator("[title='Transferred to Jira']")).ToBeVisibleAsync();
            await Expect(workday.DailyTotals.Locator("[title='Transferred to MyWork']")).ToBeVisibleAsync();
            await workday.OpenSummaryAsync();
            await Expect(dialog.Locator("[title='Transferred to Jira']")).ToBeVisibleAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Undo Jira confirmation" }).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            await Expect(jira).ToBeVisibleAsync();
            await Expect(workday.DailyTotals.Locator("[title='Transferred to MyWork']")).ToBeVisibleAsync();
            await launch.DisposeAsync();

            var restarted = await scenario.LaunchAsync();
            var reopened = new WorkdayScreen(restarted);
            await reopened.ReadyAsync();
            await Expect(reopened.DailyTotals.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await Expect(reopened.DailyTotals.Locator("[title='Transferred to MyWork']")).ToBeVisibleAsync();
            await reopened.AddAsync("TEST-2", "Additional work", "", "1m");
            await Expect(reopened.DailyTotals.Locator("[title='Not transferred to MyWork']")).ToBeVisibleAsync();
        });
    }
}

