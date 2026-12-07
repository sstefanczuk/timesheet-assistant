using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class WorkEntryHistoryUpgradeTests
{
    [Fact]
    public async Task Version_two_migrates_without_losing_entries_or_tracking_boundary()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var date = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            var dateText = date.ToString("yyyy-MM-dd");
            var faultExecutable = Environment.GetEnvironmentVariable("TIMESHEET_ASSISTANT_MIGRATION_FAULT_APP");
            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE work_entries (creation_order INTEGER PRIMARY KEY AUTOINCREMENT, entry_id TEXT NOT NULL UNIQUE,
                        work_date TEXT NOT NULL, jira_id TEXT NOT NULL, title TEXT NOT NULL, description TEXT NOT NULL,
                        duration_minutes INTEGER NOT NULL) STRICT;
                    CREATE INDEX work_entries_date_order ON work_entries(work_date, creation_order);
                    CREATE TABLE outstanding_tracking (id INTEGER PRIMARY KEY CHECK(id = 1), start_date TEXT NOT NULL) STRICT;
                    INSERT INTO work_entries(entry_id, work_date, jira_id, title, description, duration_minutes)
                        VALUES ('00000000-0000-0000-0000-000000000001', $date, 'MIG-1', 'Migrated', 'Preserved', 432);
                    INSERT INTO outstanding_tracking VALUES (1, $date);
                    PRAGMA user_version = 2;
                    """;
                command.Parameters.AddWithValue("$date", dateText);
                command.ExecuteNonQuery();
                if (faultExecutable is null)
                {
                    command.CommandText = "CREATE TABLE transfer_status (blocker TEXT);";
                    command.ExecuteNonQuery();
                }
            }

            var failed = await scenario.LaunchAsync(executable: faultExecutable);
            await Expect(failed.Page.GetByRole(AriaRole.Heading, new() { Name = "Local storage unavailable" })).ToBeVisibleAsync();
            await failed.DisposeAsync();
            using (var retry = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                retry.Open();
                using var inspect = retry.CreateCommand();
                inspect.CommandText = "SELECT user_version FROM pragma_user_version;";
                Assert.Equal(2L, (long)inspect.ExecuteScalar()!);
                inspect.CommandText = "SELECT description FROM work_entries WHERE jira_id = 'MIG-1';";
                Assert.Equal("Preserved", (string)inspect.ExecuteScalar()!);
                if (faultExecutable is null)
                {
                    inspect.CommandText = "DROP TABLE transfer_status;";
                    inspect.ExecuteNonQuery();
                }
                else
                {
                    inspect.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'transfer_status';";
                    Assert.Equal(0L, (long)inspect.ExecuteScalar()!);
                }
            }

            var app = await scenario.LaunchAsync();
            await new WorkdayScreen(app).ReadyAsync();
            var day = app.Page.Locator($"tbody[data-work-date='{dateText}']");
            await Expect(day.GetByText("MIG-1", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(day.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await app.DisposeAsync();

            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var verify = check.CreateCommand();
            verify.CommandText = "SELECT (SELECT user_version FROM pragma_user_version), (SELECT start_date FROM outstanding_tracking), (SELECT description FROM work_entries WHERE jira_id = 'MIG-1');";
            using var reader = verify.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(4L, reader.GetInt64(0));
            Assert.Equal(dateText, reader.GetString(1));
            Assert.Equal("Preserved", reader.GetString(2));
        });
    }

    [Fact]
    public async Task Old_database_is_preserved_and_an_empty_database_is_created_after_manual_reset()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE work_entries (entry_id TEXT, work_date TEXT); INSERT INTO work_entries VALUES ('old-entry', '2026-01-01'); PRAGMA user_version = 1;";
                command.ExecuteNonQuery();
            }

            var before = SHA256.HashData(await File.ReadAllBytesAsync(scenario.DatabasePath));
            var oldDatabase = await scenario.LaunchAsync();
            await Expect(oldDatabase.Page.GetByRole(AriaRole.Heading, new() { Name = "Local storage unavailable" })).ToBeVisibleAsync();
            await Expect(oldDatabase.Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("previous version");
            await oldDatabase.DisposeAsync();
            Assert.Equal(before, SHA256.HashData(await File.ReadAllBytesAsync(scenario.DatabasePath)));

            var archivedPath = Path.Combine(scenario.DataDirectory, "previous.db");
            File.Move(scenario.DatabasePath, archivedPath);
            var fresh = await scenario.LaunchAsync();
            await new WorkdayScreen(fresh).ReadyAsync();
            await fresh.DisposeAsync();
            using var check = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            check.Open();
            using var version = check.CreateCommand();
            version.CommandText = "PRAGMA user_version;";
            Assert.Equal(4L, (long)version.ExecuteScalar()!);
            Assert.Equal(before, SHA256.HashData(await File.ReadAllBytesAsync(archivedPath)));
        });
    }
}
