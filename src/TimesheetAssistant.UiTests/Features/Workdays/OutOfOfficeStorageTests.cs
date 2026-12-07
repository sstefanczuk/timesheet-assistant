using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class OutOfOfficeStorageTests
{
    [Fact]
    public async Task Catalog_selection_conversion_and_return_are_persisted_atomically()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var app = await scenario.LaunchAsync();
            await app.Page.GetByRole(AriaRole.Link, new() { Name = "Jira Work Items" }).ClickAsync();
            await app.Page.Locator("#jira-id").FillAsync("OOO-42");
            await app.Page.Locator("#work-item-title").FillAsync("Out of Office");
            await app.Page.GetByRole(AriaRole.Button, new() { Name = "Add Work Item" }).ClickAsync();
            await Expect(app.Page.GetByRole(AriaRole.Row).Filter(new() { HasText = "OOO-42" })).ToBeVisibleAsync();
            await app.Page.Locator("#out-of-office-item").SelectOptionAsync(new[] { new SelectOptionValue { Label = "OOO-42 — Out of Office" } });

            var workday = new WorkdayScreen(app);
            await workday.Page.GetByRole(AriaRole.Link, new() { Name = "Timesheet" }).ClickAsync();
            await workday.ReadyAsync();
            var dateValue = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            var date = dateValue.ToString("D", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
            var dateInput = dateValue.ToString("yyyy-MM-dd");
            await workday.FillAsync("OLD-1", "Existing work", "Keep only until confirmed", "7h 12m");
            await workday.Field("Work date").FillAsync(dateInput);
            await workday.Field("Work date").PressAsync("Tab");
            await workday.SaveAsync();
            await workday.OpenSummaryAsync();
            var summary = app.Page.Locator("dialog.summary-dialog");
            await summary.GetByRole(AriaRole.Tab, new() { Name = "Jira" }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer" }).ClickAsync();
            await summary.GetByRole(AriaRole.Tab, new() { Name = "MyWork" }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Confirm MyWork transfer" }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

            var day = app.Page.Locator($"tbody[data-work-date='{dateInput}']");
            await day.GetByRole(AriaRole.Button, new() { Name = $"Mark {date} as Out of Office" }).ClickAsync();
            var confirmation = app.Page.GetByRole(AriaRole.Alertdialog);
            await confirmation.GetByRole(AriaRole.Button, new() { Name = "Mark Out of Office" }).ClickAsync();
            await Expect(workday.Rows).ToHaveCountAsync(1);
            await Expect(workday.Rows.First).ToContainTextAsync("OOO-42");
            await Expect(workday.Rows.First).Not.ToContainTextAsync("OLD-1");
            var outOfOfficeButton = day.GetByRole(AriaRole.Button, new() { Name = $"Turn off Out of Office for {date}" });
            await Expect(outOfOfficeButton).ToHaveAttributeAsync("aria-pressed", "true");
            await Expect(outOfOfficeButton).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-active"));
            await Expect(outOfOfficeButton).ToContainTextAsync("Out of Office");
            await Expect(day.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await Expect(day.Locator("[title='MyWork not applicable']")).ToBeVisibleAsync();

            await day.GetByRole(AriaRole.Button, new() { Name = $"Turn off Out of Office for {date}" }).ClickAsync();
            await app.Page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Turn Off" }).ClickAsync();
            await Expect(workday.Rows).ToHaveCountAsync(0);

            await app.DisposeAsync();
            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var command = check.CreateCommand();
            command.CommandText = "SELECT (SELECT COUNT(*) FROM workdays), (SELECT COUNT(*) FROM work_entries WHERE work_date = $date), (SELECT jira + mywork FROM transfer_status WHERE work_date = $date), (SELECT user_version FROM pragma_user_version);";
            command.Parameters.AddWithValue("$date", dateInput);
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(0L, reader.GetInt64(0));
            Assert.Equal(0L, reader.GetInt64(1));
            Assert.True(reader.IsDBNull(2));
            Assert.Equal(4L, reader.GetInt64(3));
        });
    }

    [Fact]
    public async Task Version_three_migrates_to_current_schema_preserving_entries_and_confirmations()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var date = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var prepare = connection.CreateCommand();
                prepare.CommandText = """
                    CREATE TABLE work_entries (creation_order INTEGER PRIMARY KEY AUTOINCREMENT, entry_id TEXT NOT NULL UNIQUE,
                        work_date TEXT NOT NULL, jira_id TEXT NOT NULL, title TEXT NOT NULL, description TEXT NOT NULL,
                        duration_minutes INTEGER NOT NULL) STRICT;
                    CREATE INDEX work_entries_date_order ON work_entries(work_date, creation_order);
                    CREATE TABLE outstanding_tracking (id INTEGER PRIMARY KEY CHECK(id = 1), start_date TEXT NOT NULL) STRICT;
                    CREATE TABLE transfer_status (work_date TEXT PRIMARY KEY NOT NULL, jira INTEGER NOT NULL, mywork INTEGER NOT NULL) STRICT;
                    INSERT INTO work_entries(entry_id, work_date, jira_id, title, description, duration_minutes)
                        VALUES ('00000000-0000-0000-0000-000000000003', $date, 'V3-1', 'Preserved', 'Description', 432);
                    INSERT INTO outstanding_tracking VALUES (1, $date);
                    INSERT INTO transfer_status VALUES ($date, 1, 0);
                    PRAGMA user_version = 3;
                    """;
                prepare.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
                prepare.ExecuteNonQuery();
            }

            var app = await scenario.LaunchAsync();
            await new WorkdayScreen(app).ReadyAsync();
            await app.DisposeAsync();
            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var verify = check.CreateCommand();
            verify.CommandText = "SELECT (SELECT user_version FROM pragma_user_version), (SELECT jira FROM transfer_status WHERE work_date = $date), (SELECT mywork FROM transfer_status WHERE work_date = $date), (SELECT jira_id FROM work_entries WHERE work_date = $date), (SELECT COUNT(*) FROM workdays);";
            verify.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
            using var reader = verify.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(4L, reader.GetInt64(0));
            Assert.Equal(1L, reader.GetInt64(1));
            Assert.Equal(0L, reader.GetInt64(2));
            Assert.Equal("V3-1", reader.GetString(3));
            Assert.Equal(0L, reader.GetInt64(4));
        });
    }
}
