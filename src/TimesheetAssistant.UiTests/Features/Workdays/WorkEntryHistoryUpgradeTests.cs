using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class WorkEntryHistoryUpgradeTests
{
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
            Assert.Equal(2L, (long)version.ExecuteScalar()!);
            Assert.Equal(before, SHA256.HashData(await File.ReadAllBytesAsync(archivedPath)));
        });
    }
}
