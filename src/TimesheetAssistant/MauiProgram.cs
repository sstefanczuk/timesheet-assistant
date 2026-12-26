using Microsoft.Extensions.Logging;

using TimesheetAssistant.Core.Features.Workdays;
using TimesheetAssistant.Core.Features.EntryTemplates;
using TimesheetAssistant.Features.Workdays;
using TimesheetAssistant.Features.Settings;
using TimesheetAssistant.Components.Layout;

namespace TimesheetAssistant;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
			});

		builder.Services.AddMauiBlazorWebView();
		builder.Services.AddSingleton<ThemePreference>();
		builder.Services.AddSingleton<EntryDraft>();
		builder.Services.AddSingleton<GlobalStatus>();
		builder.Services.AddSingleton<StorageInitialization>();
		builder.Services.AddSingleton<IWorkEntryStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddSingleton<IWorkdayStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddSingleton<IJiraWorkItemStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddSingleton<IOutstandingDaysStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddSingleton<ITransferStatusStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddSingleton<IEntryTemplateStore>(services =>
			services.GetRequiredService<StorageInitialization>().Store
			?? throw new InvalidOperationException("Local storage is unavailable."));
		builder.Services.AddScoped(services => new WorkdayService(
			services.GetRequiredService<IWorkdayStore>(), () => DateOnly.FromDateTime(DateTime.Now)));
		builder.Services.AddScoped(services => new WorkEntryHistoryService(
			services.GetRequiredService<IWorkdayStore>(), () => DateOnly.FromDateTime(DateTime.Now)));
		builder.Services.AddScoped(services => new JiraWorkItemService(
			services.GetRequiredService<IJiraWorkItemStore>()));
		builder.Services.AddScoped(services => new EntryTemplateService(
			services.GetRequiredService<IEntryTemplateStore>()));

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
