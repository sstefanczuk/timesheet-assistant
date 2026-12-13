using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
var profile = Path.Combine(Path.GetTempPath(), "maui-probe-" + Guid.NewGuid().ToString("N"));
var start = new ProcessStartInfo(Path.GetFullPath(args[0])) { UseShellExecute = false };
start.Environment["MAUI_PROBE_PORT"] = port.ToString();
start.Environment["MAUI_PROBE_PROFILE"] = profile;
var hostLog = Path.Combine(Path.GetTempPath(), "maui-probe-log-" + Guid.NewGuid().ToString("N") + ".txt");
start.Environment["MAUI_PROBE_LOG"] = hostLog;
using var process = new Process { StartInfo = start };
var started = false;
var success = false;
try
{
    process.Start();
    started = true;
    Console.WriteLine($"stage=process-start pid={process.Id} port={port} profile={profile}");
    using var playwright = await Playwright.CreateAsync();
    IBrowser? browser = null;
    var stopwatch = Stopwatch.StartNew();
    while (browser is null && stopwatch.Elapsed < TimeSpan.FromSeconds(60))
    {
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
catch (Exception ex) { Console.Error.WriteLine($"stage=error error={ex}"); }
finally
{
    if (started && !process.HasExited) { process.Kill(entireProcessTree: true); process.WaitForExit(); }
    if (File.Exists(hostLog)) { Console.WriteLine(File.ReadAllText(hostLog)); File.Delete(hostLog); }
    Console.WriteLine("stage=process-cleanup completed=True");
    for (var attempt = 0; attempt < 20 && Directory.Exists(profile); attempt++)
    {
        try { Directory.Delete(profile, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(500); }
    }
    if (Directory.Exists(profile)) { Console.Error.WriteLine("stage=profile-cleanup success=False"); success = false; }
    else { Console.WriteLine("stage=profile-cleanup success=True"); }
}
Console.WriteLine($"stage=driver-success value={success}");
return success ? 0 : 1;
