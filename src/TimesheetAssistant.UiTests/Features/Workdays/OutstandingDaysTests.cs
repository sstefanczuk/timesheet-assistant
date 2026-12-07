using System.Globalization;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class OutstandingDaysTests
{
    [Fact]
    public async Task Earlier_entry_extends_tracking_and_intervening_empty_days_survive_restart()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var editor = new WorkdayScreen(application);
            await editor.ReadyAsync();
            var today = DateOnly.FromDateTime(DateTime.Now);
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var earlier = monday.AddDays(-21);
            var between = earlier.AddDays(1);
            await editor.DateAsync(earlier.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            await editor.AddAsync("S03-OLD", "Earlier", "", "1h");
            await editor.EnsureDateVisibleAsync(between);
            var empty = application.Page.Locator($"tbody[data-work-date='{between:yyyy-MM-dd}']");
            await Expect(empty.GetByText("No entries", new() { Exact = true })).ToBeVisibleAsync();
            await application.DisposeAsync();
            var restarted = await scenario.LaunchAsync();
            var restartedEditor = new WorkdayScreen(restarted);
            await restartedEditor.ReadyAsync();
            empty = restarted.Page.Locator($"tbody[data-work-date='{between:yyyy-MM-dd}']");
            await Expect(empty).ToHaveCountAsync(0);
            await restartedEditor.EnsureDateVisibleAsync(between);
            empty = restarted.Page.Locator($"tbody[data-work-date='{between:yyyy-MM-dd}']");
            await Expect(empty.GetByText("No entries", new() { Exact = true })).ToBeVisibleAsync();
        });
    }

    [Fact]
    public async Task Initial_load_shows_recent_week_and_load_more_reveals_older_outstanding_days()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var application = await scenario.LaunchAsync();
            var editor = new WorkdayScreen(application);
            await editor.ReadyAsync();
            var today = DateOnly.FromDateTime(DateTime.Now);
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var olderEntryDate = monday.AddDays(-14);
            var olderEmptyDate = olderEntryDate.AddDays(1);
            await editor.DateAsync(olderEntryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            await editor.AddAsync("S03-PAGE", "Older page", "", "1h");
            await application.DisposeAsync();

            var restarted = await scenario.LaunchAsync();
            var recentEditor = new WorkdayScreen(restarted);
            await recentEditor.ReadyAsync();
            var oldDay = restarted.Page.Locator($"tbody[data-work-date='{olderEmptyDate:yyyy-MM-dd}']");
            await Expect(oldDay).ToHaveCountAsync(0);
            await restarted.Page.GetByRole(AriaRole.Button, new() { Name = "Load more...", Exact = true }).ClickAsync();
            await Expect(restarted.Page.GetByRole(AriaRole.Region, new() { Name = "Entries", Exact = true }))
                .ToHaveAttributeAsync("aria-busy", "false", new() { Timeout = application.UiTimeoutMilliseconds });
            await Expect(oldDay.GetByText("No entries", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(restarted.Page.Locator($"tbody[data-work-date='{olderEntryDate:yyyy-MM-dd}']")
                .GetByText("S03-PAGE", new() { Exact = true })).ToBeVisibleAsync();
        });
    }

    [Fact]
    public async Task Empty_day_can_be_filled_and_outstanding_days_survive_restart()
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

            var day = application.Page.Locator($"tbody[data-work-date='{date:yyyy-MM-dd}']");
            await Expect(day.GetByText("No entries", new() { Exact = true })).ToBeVisibleAsync();
            var label = date.ToString("D", CultureInfo.GetCultureInfo("en-US"));
            await day.GetByRole(AriaRole.Button, new() { Name = $"Add entry for {label}" }).ClickAsync();
            await Expect(editor.Field("Work date")).ToHaveValueAsync(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            await editor.AddAsync("S03-1", "Example", "", "7h 12m");
            await Expect(day.GetByText("S03-1", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(day.Locator(".status-success")).ToBeVisibleAsync();
            await application.DisposeAsync();

            var restarted = await scenario.LaunchAsync();
            await new WorkdayScreen(restarted).ReadyAsync();
            var savedDay = restarted.Page.Locator($"tbody[data-work-date='{date:yyyy-MM-dd}']");
            await Expect(savedDay.GetByText("S03-1", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(savedDay.Locator(".status-success")).ToBeVisibleAsync();
            await savedDay.GetByRole(AriaRole.Button, new() { Name = "Edit entry" }).ClickAsync();
            var edit = new WorkdayScreen(restarted);
            await edit.Field("Duration").FillAsync("0m");
            await edit.Button("Save").ClickAsync();
            await Expect(edit.Editor).ToBeVisibleAsync();
            await edit.Button("Cancel").ClickAsync();
            await savedDay.GetByRole(AriaRole.Button, new() { Name = "Edit entry" }).ClickAsync();
            await edit.Field("Duration").FillAsync("2h");
            await edit.SaveAsync("Entry updated.");
            await savedDay.GetByRole(AriaRole.Button, new() { Name = "Delete entry" }).ClickAsync();
            await restarted.Page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await Expect(savedDay.GetByText("No entries", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(savedDay).ToBeVisibleAsync();
        });
    }
}
