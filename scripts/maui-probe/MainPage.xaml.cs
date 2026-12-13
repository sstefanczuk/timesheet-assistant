using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Web.WebView2.Core;

namespace MauiProbe;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
        Log("stage=main-page-created");
        blazorWebView.BlazorWebViewInitializing += ConfigureWebView;
        blazorWebView.BlazorWebViewInitialized += (_, _) => Log("stage=webview-initialized");
    }

    private static void Log(string message)
    {
        var path = Environment.GetEnvironmentVariable("MAUI_PROBE_LOG");
        if (!string.IsNullOrEmpty(path)) { File.AppendAllText(path, message + Environment.NewLine); }
    }

    private void ConfigureWebView(object? sender, BlazorWebViewInitializingEventArgs e)
    {
        var port = Environment.GetEnvironmentVariable("MAUI_PROBE_PORT");
        var profile = Environment.GetEnvironmentVariable("MAUI_PROBE_PROFILE");
        Log($"stage=webview-initializing port={port} profile={profile}");
        if (string.IsNullOrEmpty(port))
        {
            return;
        }

        if (!int.TryParse(port, out var value) || value < 1 || value > 65535 || string.IsNullOrEmpty(profile))
        {
            throw new InvalidOperationException("Probe port and profile are required.");
        }

        e.UserDataFolder = profile;
        e.EnvironmentOptions = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = $"--remote-debugging-address=127.0.0.1 --remote-debugging-port={value}"
        };
    }
}
