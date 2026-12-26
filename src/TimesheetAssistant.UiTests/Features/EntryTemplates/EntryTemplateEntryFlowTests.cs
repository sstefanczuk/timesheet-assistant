using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using TimesheetAssistant.UiTests.Features.Workdays;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.EntryTemplates;

[Collection("Desktop")]
public sealed class EntryTemplateEntryFlowTests
{
    [Fact]
    public async Task Template_selection_replaces_fields_and_saved_entry_stays_independent_after_restart_and_template_changes()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var page = application.Page;
            await CreateTemplateAsync(page, "Daily review", "PROJ-7", "Review changes", "Check the pull request", "1h 30m");

            await page.GetByRole(AriaRole.Link, new() { Name = "Timesheet", Exact = true }).ClickAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            var dateValue = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            var date = dateValue.ToString("yyyy-MM-dd");
            await workday.OpenAddAsync();
            await workday.Field("Work date").FillAsync(date);
            await workday.Field("Work date").PressAsync("Tab");
            await workday.FillAsync("MANUAL-1", "Manual title", "Manual description", "2h");

            var templateBadge = page.GetByRole(AriaRole.Button, new() { Name = "Use template: Daily review", Exact = true });
            await templateBadge.FocusAsync();
            await templateBadge.PressAsync("Enter");
            await Expect(workday.Field("Work date")).ToHaveValueAsync(date);
            await Expect(workday.Field("Jira ID")).ToHaveValueAsync("PROJ-7");
            await Expect(workday.Field("Item title")).ToHaveValueAsync("Review changes");
            await Expect(workday.Field("Work description (optional)")).ToHaveValueAsync("Check the pull request");
            await Expect(workday.Field("Duration")).ToHaveValueAsync("1h 30m");

            await workday.Button("Cancel").ClickAsync();
            await Expect(page.Locator($"tbody[data-work-date='{date}'] tr[data-entry-id]")).ToHaveCountAsync(0);

            await workday.OpenAddAsync();
            await Expect(workday.Field("Work date")).ToHaveValueAsync(date);
            await workday.Field("Jira ID").FillAsync("MANUAL-2");
            await workday.Field("Item title").FillAsync("Another manual title");
            await workday.Field("Work description (optional)").FillAsync("Another manual description");
            await workday.Field("Duration").FillAsync("2h");
            await page.GetByRole(AriaRole.Button, new() { Name = "Use template: Daily review", Exact = true }).ClickAsync();
            await workday.Field("Work description (optional)").FillAsync("Edited after selection");
            await workday.SaveAsync();
            await workday.EntriesAsync(["PROJ-7", "Review changes", "Edited after selection", "1h 30m"]);
            await workday.Rows.First.GetByRole(AriaRole.Button, new() { Name = "Edit entry", Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Saved templates", Exact = true })).ToHaveCountAsync(0);
            await workday.Button("Cancel").ClickAsync();

            await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
            var templateRow = page.Locator("tr[data-template-id]");
            await templateRow.GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true }).ClickAsync();
            await page.GetByLabel("Jira ID", new() { Exact = true }).FillAsync("PROJ-8");
            await page.GetByLabel("Item title", new() { Exact = true }).FillAsync("Updated template title");
            await page.GetByRole(AriaRole.Button, new() { Name = "Save changes", Exact = true }).ClickAsync();
            await Expect(templateRow).ToContainTextAsync("Updated template title");

            await page.GetByRole(AriaRole.Link, new() { Name = "Timesheet", Exact = true }).ClickAsync();
            await Expect(page.Locator($"tbody[data-work-date='{date}'] tr[data-entry-id]")).ToContainTextAsync("PROJ-7");
            await Expect(page.Locator($"tbody[data-work-date='{date}'] tr[data-entry-id]")).ToContainTextAsync("Edited after selection");

            await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
            templateRow = page.Locator("tr[data-template-id]");
            await templateRow.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();

            await application.DisposeAsync();
            application = await scenario.LaunchAsync();
            workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            await workday.EnsureDateVisibleAsync(dateValue);
            await Expect(application.Page.Locator($"tbody[data-work-date='{date}'] tr[data-entry-id]")).ToContainTextAsync("PROJ-7");
            await Expect(application.Page.Locator($"tbody[data-work-date='{date}'] tr[data-entry-id]")).ToContainTextAsync("Edited after selection");
        });
    }

    [Fact]
    public async Task Template_storage_read_failure_keeps_manual_entry_available()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();

            using (var connection = new SqliteConnection($"Data Source={scenario.DatabasePath};Pooling=False"))
            {
                connection.Open();
                using var removeTemplates = connection.CreateCommand();
                removeTemplates.CommandText = "DROP TABLE entry_templates;";
                removeTemplates.ExecuteNonQuery();
            }

            await workday.OpenAddAsync();
            await Expect(application.Page.GetByRole(AriaRole.Alert)
                .Filter(new() { HasText = "You can still add an entry manually." })).ToBeVisibleAsync();
            await workday.FillAsync("STORAGE-1", "Manual fallback", "Saved while templates are unavailable", "1h");
            await workday.SaveAsync();
            await workday.EntriesAsync(["STORAGE-1", "Manual fallback", "Saved while templates are unavailable", "1h"]);
        });
    }

    [Fact]
    public async Task Template_entry_on_out_of_office_day_keeps_the_existing_day_rule()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var page = application.Page;
            await CreateTemplateAsync(page, "Work item", "WORK-1", "Template title", "Template description", "1h");

            await page.GetByRole(AriaRole.Link, new() { Name = "Jira Work Items", Exact = true }).ClickAsync();
            await page.Locator("#jira-id").FillAsync("OOO-42");
            await page.Locator("#work-item-title").FillAsync("Out of Office");
            await page.GetByRole(AriaRole.Button, new() { Name = "Add Work Item", Exact = true }).ClickAsync();
            await page.Locator("#out-of-office-item").SelectOptionAsync(new[] { new SelectOptionValue { Label = "OOO-42 — Out of Office" } });

            await page.GetByRole(AriaRole.Link, new() { Name = "Timesheet", Exact = true }).ClickAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            var dateValue = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);
            var date = dateValue.ToString("yyyy-MM-dd");
            await workday.OpenAddAsync();
            await workday.Field("Work date").FillAsync(date);
            await workday.Field("Work date").PressAsync("Tab");
            await workday.FillAsync("OLD-1", "Existing entry", "Replaced by Out of Office", "1m");
            await workday.SaveAsync();

            var dateLabel = dateValue.ToString("D", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
            var day = page.Locator($"tbody[data-work-date='{date}']");
            await day.GetByRole(AriaRole.Button, new() { Name = $"Mark {dateLabel} as Out of Office" }).ClickAsync();
            await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Mark Out of Office" }).ClickAsync();
            await Expect(day).ToContainTextAsync("OOO-42");

            await workday.OpenAddAsync();
            await workday.Field("Work date").FillAsync(date);
            await workday.Field("Work date").PressAsync("Tab");
            await page.GetByRole(AriaRole.Button, new() { Name = "Use template: Work item", Exact = true }).ClickAsync();
            await workday.Button("Save").ClickAsync();
            await Expect(workday.Alerts.Filter(new() { HasText = "Could not save this entry" })).ToBeVisibleAsync();
            await Expect(workday.Field("Jira ID")).ToHaveValueAsync("WORK-1");
            await Expect(day).ToContainTextAsync("OOO-42");
            await Expect(day).Not.ToContainTextAsync("WORK-1");
        });
    }

    [Fact]
    public async Task Adding_template_to_confirmed_day_resets_both_transfer_confirmations()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var page = application.Page;
            await CreateTemplateAsync(page, "One minute", "WORK-1", "Additional work", "From template", "1m");
            await page.GetByRole(AriaRole.Link, new() { Name = "Timesheet", Exact = true }).ClickAsync();
            var workday = new WorkdayScreen(application);
            await workday.ReadyAsync();
            await workday.AddAsync("BASE-1", "Confirmed workday", "Existing entry", "7h 12m");
            await workday.OpenSummaryAsync();
            var summary = page.Locator("dialog.summary-dialog");
            await summary.GetByRole(AriaRole.Tab, new() { Name = "Jira", Exact = true }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Confirm Jira transfer", Exact = true }).ClickAsync();
            await summary.GetByRole(AriaRole.Tab, new() { Name = "MyWork", Exact = true }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Confirm MyWork transfer", Exact = true }).ClickAsync();
            await summary.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();
            await Expect(workday.DailyTotals.Locator("[title='Transferred to Jira']")).ToBeVisibleAsync();
            await Expect(workday.DailyTotals.Locator("[title='Transferred to MyWork']")).ToBeVisibleAsync();

            await workday.OpenAddAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Use template: One minute", Exact = true }).ClickAsync();
            await workday.SaveAsync();
            await Expect(workday.DailyTotals.Locator("[title='Not transferred to Jira']")).ToBeVisibleAsync();
            await Expect(workday.DailyTotals.Locator("[title='Not transferred to MyWork']")).ToBeVisibleAsync();
        });
    }

    private static async Task CreateTemplateAsync(IPage page, string name, string jiraId, string title,
        string description, string duration)
    {
        await page.GetByRole(AriaRole.Link, new() { Name = "Templates", Exact = true }).ClickAsync();
        await page.GetByLabel("Template name", new() { Exact = true }).FillAsync(name);
        await page.GetByLabel("Jira ID", new() { Exact = true }).FillAsync(jiraId);
        await page.GetByLabel("Item title", new() { Exact = true }).FillAsync(title);
        await page.GetByLabel("Work description (optional)", new() { Exact = true }).FillAsync(description);
        await page.GetByLabel("Duration", new() { Exact = true }).FillAsync(duration);
        await page.GetByRole(AriaRole.Button, new() { Name = "Create template", Exact = true }).ClickAsync();
        await Expect(page.Locator("tr[data-template-id]")).ToContainTextAsync(name);
    }
}
