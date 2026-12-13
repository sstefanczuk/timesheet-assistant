using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;
using TimesheetAssistant.UiTests;

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
if (args.Length != 2 || args[1] is not ("render" or "cdp"))
{
    Console.Error.WriteLine("Usage: MauiProbeDriver <executable> <render|cdp>");
    return 1;
}
var withCdp = args[1] == "cdp";
var profile = Path.Combine(Path.GetTempPath(), "maui-probe-" + Guid.NewGuid().ToString("N"));
var start = new ProcessStartInfo(Path.GetFullPath(args[0])) { UseShellExecute = false };
start.WorkingDirectory = Path.GetDirectoryName(start.FileName)!;
start.Environment.Remove("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS");
if (withCdp)
{
    start.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = $"--remote-debugging-address=127.0.0.1 --remote-debugging-port={port}";
}
start.Environment["WEBVIEW2_USER_DATA_FOLDER"] = profile;
var hostLog = Path.Combine(Path.GetTempPath(), "maui-probe-log-" + Guid.NewGuid().ToString("N") + ".txt");
start.Environment["MAUI_PROBE_LOG"] = hostLog;
using var job = new OwnedProcessJob();
Process? process = null;
var started = false;
var success = false;
void ObserveOwned()
{
    try { foreach (var observation in job.ObserveProcesses(cleanup: false)) { Console.WriteLine($"stage=owned-process {observation}"); } }
    catch (Exception ex) { Console.Error.WriteLine($"stage=owned-process-error {ex.GetType().Name}"); }
}
try
{
    process = job.StartApplication(start, TimeSpan.FromSeconds(15));
    started = true;
    Console.WriteLine($"stage=process-start mode={args[1]} pid={process.Id} port={(withCdp ? port.ToString() : "disabled")} profile={profile}");
    if (!withCdp)
    {
        var renderWait = Stopwatch.StartNew();
        while (renderWait.Elapsed < TimeSpan.FromSeconds(60))
        {
            ObserveOwned();
            if (process.HasExited) { throw new InvalidOperationException($"App exited: {process.ExitCode}"); }
            var rendered = false;
            try { rendered = File.Exists(hostLog) && File.ReadAllText(hostLog).Contains("stage=razor-after-render", StringComparison.Ordinal); }
            catch (IOException) { /* The host may be writing the log. */ }
            if (rendered)
            {
                Console.WriteLine("stage=render-confirmed");
                success = true;
                break;
            }
            await Task.Delay(250);
        }
        if (!success) { throw new TimeoutException("Razor after-render marker not observed."); }
    }
    else
    {
    using var playwright = await Playwright.CreateAsync();
    IBrowser? browser = null;
    var stopwatch = Stopwatch.StartNew();
    while (browser is null && stopwatch.Elapsed < TimeSpan.FromSeconds(60))
    {
        ObserveOwned();
        if (process.HasExited) { throw new InvalidOperationException($"App exited: {process.ExitCode}"); }
        try { browser = await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{port}", new() { Timeout = 2000 }); }
        catch (PlaywrightException) { await Task.Delay(500); }
    }
    if (browser is null) { throw new TimeoutException("CDP connection timed out."); }
    Console.WriteLine("stage=cdp-connected");
    var context = browser.Contexts.Single();
    IPage? page = null;
    while (page is null && stopwatch.Elapsed < TimeSpan.FromSeconds(60))
    {
        page = context.Pages.FirstOrDefault();
        if (page is null) { await Task.Delay(250); }
    }
    if (page is null) { throw new TimeoutException("WebView2 page not found."); }
    await page.Locator("#result").WaitForAsync(new() { Timeout = 15000 });
    var before = await page.Locator("#result").TextContentAsync();
    if (before != "maui-blazor-probe-ok") { throw new InvalidOperationException($"Unexpected initial text: {before}"); }
    Console.WriteLine($"stage=read actual={before}");
    await page.Locator("#probe-button").ClickAsync();
    await page.Locator("#result:text-is('clicked')").WaitForAsync(new() { Timeout = 10000 });
    Console.WriteLine("stage=click actual=clicked");
    success = true;
    }
}
catch (Exception ex) { Console.Error.WriteLine($"stage=error error={ex}"); }
finally
{
    if (started)
    {
        ObserveOwned();
    }
    if (started) { job.Terminate(); if (process is { HasExited: false }) { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15)); } }
    if (File.Exists(hostLog)) { Console.WriteLine(File.ReadAllText(hostLog)); File.Delete(hostLog); }
    Console.WriteLine("stage=process-cleanup completed=True");
    for (var attempt = 0; attempt < 20 && Directory.Exists(profile); attempt++)
    {
        try { Directory.Delete(profile, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(500); }
    }
    if (Directory.Exists(profile)) { Console.Error.WriteLine("stage=profile-cleanup success=False"); success = false; }
    else { Console.WriteLine("stage=profile-cleanup success=True"); }
    process?.Dispose();
}
Console.WriteLine($"stage=driver-success value={success}");
return success ? 0 : 1;
