using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using TimesheetAssistant.UiTests.Features.Workdays;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.EntryTemplates;

[Collection("Desktop")]
public sealed class EntryTemplateManagementTests
{
    [Fact]
    public async Task Templates_can_be_created_edited_deleted_and_restored_after_restart()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var page = application.Page;
            await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Saved templates", Exact = true })).ToBeVisibleAsync();

            await page.GetByLabel("Template name", new() { Exact = true }).FillAsync("Daily review");
            await page.GetByLabel("Jira ID", new() { Exact = true }).FillAsync("PROJ-7");
            await page.GetByLabel("Item title", new() { Exact = true }).FillAsync("Review changes");
            await page.GetByLabel("Work description (optional)", new() { Exact = true }).FillAsync("Check the pull request");
            await page.GetByLabel("Duration", new() { Exact = true }).FillAsync("1h 30m");
            await page.GetByRole(AriaRole.Button, new() { Name = "Create template", Exact = true }).ClickAsync();
            var row = page.Locator("tr[data-template-id]");
            await Expect(row).ToContainTextAsync("Daily review");
            await Expect(row).ToContainTextAsync("PROJ-7");
            await Expect(row).ToContainTextAsync("1h 30m");

            await page.GetByLabel("Template name", new() { Exact = true }).FillAsync("daily REVIEW");
            await page.GetByLabel("Jira ID", new() { Exact = true }).FillAsync("PROJ-8");
            await page.GetByLabel("Item title", new() { Exact = true }).FillAsync("Duplicate");
            await page.GetByLabel("Duration", new() { Exact = true }).FillAsync("30m");
            await page.GetByRole(AriaRole.Button, new() { Name = "Create template", Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "already exists" })).ToBeVisibleAsync();
            await Expect(page.Locator("tr[data-template-id]")).ToHaveCountAsync(1);

            await application.DisposeAsync();

            application = await scenario.LaunchAsync();
            page = application.Page;
            await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
            row = page.Locator("tr[data-template-id]");
            await Expect(row).ToContainTextAsync("Daily review");
            await row.GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true }).ClickAsync();
            await page.GetByLabel("Item title", new() { Exact = true }).FillAsync("Review changes and tests");
            await page.GetByRole(AriaRole.Button, new() { Name = "Save changes", Exact = true }).ClickAsync();
            await Expect(row).ToContainTextAsync("Review changes and tests");

            await row.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            var confirmation = page.GetByRole(AriaRole.Alertdialog);
            await Expect(confirmation).ToContainTextAsync("Daily review");
            await confirmation.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await Expect(page.Locator("tr[data-template-id]")).ToHaveCountAsync(0);
        });
    }

    [Fact]
    public async Task Version_four_migrates_template_storage_without_losing_existing_entries()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var workdays = new WorkdayScreen(application);
            await workdays.ReadyAsync();
            await workdays.AddAsync("KEEP-1", "Preserved entry", "Before migration", "1h");
            await application.DisposeAsync();

            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "DROP TABLE entry_templates; PRAGMA user_version = 4;";
                command.ExecuteNonQuery();
            }

            application = await scenario.LaunchAsync();
            await new WorkdayScreen(application).ReadyAsync();
            await Expect(application.Page.GetByText("Preserved entry", new() { Exact = true })).ToBeVisibleAsync();
            await application.DisposeAsync();

            using var verify = new SqliteConnection($"Data Source={scenario.DatabasePath};Mode=ReadOnly;Pooling=False");
            verify.Open();
            using var check = verify.CreateCommand();
            check.CommandText = "SELECT user_version FROM pragma_user_version;";
            Assert.Equal(5L, (long)check.ExecuteScalar()!);
            check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'entry_templates';";
            Assert.Equal(1L, (long)check.ExecuteScalar()!);
        });
    }

    [Fact]
    public async Task Delete_can_be_retried_after_a_storage_error_without_leaving_a_stale_alert()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var page = application.Page;
            await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
            await page.GetByLabel("Template name", new() { Exact = true }).FillAsync("Retry delete");
            await page.GetByLabel("Jira ID", new() { Exact = true }).FillAsync("PROJ-9");
            await page.GetByLabel("Item title", new() { Exact = true }).FillAsync("Retry deletion");
            await page.GetByLabel("Duration", new() { Exact = true }).FillAsync("30m");
            await page.GetByRole(AriaRole.Button, new() { Name = "Create template", Exact = true }).ClickAsync();
            var row = page.Locator("tr[data-template-id]");
            await Expect(row).ToContainTextAsync("Retry delete");

            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var transaction = connection.BeginTransaction();
                using var block = connection.CreateCommand();
                block.Transaction = transaction;
                block.CommandText = "UPDATE entry_templates SET name = name WHERE name = 'Retry delete';";
                block.ExecuteNonQuery();

                await row.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
                await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button,
                    new() { Name = "Delete", Exact = true }).ClickAsync();
                await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "could not be deleted" }))
                    .ToBeVisibleAsync(new() { Timeout = 15000 });
                transaction.Rollback();
            }

            row = page.Locator("tr[data-template-id]");
            await row.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button,
                new() { Name = "Delete", Exact = true }).ClickAsync();
            await Expect(page.Locator("tr[data-template-id]")).ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "could not be deleted" }))
                .ToHaveCountAsync(0);
        });
    }
}
