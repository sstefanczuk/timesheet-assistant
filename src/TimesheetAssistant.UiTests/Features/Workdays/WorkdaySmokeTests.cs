namespace TimesheetAssistant.UiTests.Features.Workdays;

[Collection("Desktop")]
public sealed class WorkdaySmokeTests
{
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Saved_entry_is_visible_after_restart()
    {
        var scenario = new DesktopScenario();
        await scenario.RunAsync(async () =>
        {
            var first = await scenario.LaunchAsync();
            var screen = new WorkdayScreen(first);
            await screen.ReadyAsync();
            await screen.DateAsync("2026-01-12");
            await screen.AddAsync("SMOKE-1", "Critical work", "Saved entry", "1h");
            await screen.EntriesAsync(["SMOKE-1", "Critical work", "Saved entry", "1h"]);
            await first.DisposeAsync();

            var second = await scenario.LaunchAsync();
            screen = new WorkdayScreen(second);
            await screen.ReadyAsync();
            await screen.DateAsync("2026-01-12");
            await screen.EntriesAsync(["SMOKE-1", "Critical work", "Saved entry", "1h"]);
        });
    }
}
