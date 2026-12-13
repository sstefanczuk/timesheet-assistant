using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
var executable = Path.GetFullPath(args[0]);
using var process = new Process
{
    StartInfo = new ProcessStartInfo(executable, port.ToString())
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        CreateNoWindow = true,
    },
};
var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var started = false;
process.OutputDataReceived += (_, e) =>
{
    if (e.Data is not null)
    {
        Console.WriteLine(e.Data);
        if (e.Data == $"stage=ready cdp-port={port}")
        {
            ready.TrySetResult();
        }
    }
};
process.ErrorDataReceived += (_, e) =>
{
    if (e.Data is not null)
    {
        Console.Error.WriteLine(e.Data);
    }
};
try
{
    process.Start();
    started = true;
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    var exited = process.WaitForExitAsync();
    var first = await Task.WhenAny(ready.Task, exited).WaitAsync(TimeSpan.FromSeconds(35));
    if (first == exited)
    {
        throw new InvalidOperationException($"Host exited before readiness: {process.ExitCode}");
    }

    using var playwright = await Playwright.CreateAsync();
    Console.WriteLine($"stage=cdp-connect address=127.0.0.1:{port}");
    var browser = await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{port}", new() { Timeout = 10000 });
    var context = browser.Contexts.Single();
    var page = context.Pages.Single();
    var text = await page.Locator("#result").TextContentAsync(new() { Timeout = 10000 });
    if (text != "webview2-probe-ok")
    {
        throw new InvalidOperationException($"Unexpected DOM content: {text}");
    }

    Console.WriteLine($"stage=playwright-read actual={text}");
    await page.Locator("#probe-button").ClickAsync(new() { Timeout = 10000 });
    var changed = await page.Locator("#result").TextContentAsync(new() { Timeout = 10000 });
    if (changed != "clicked")
    {
        throw new InvalidOperationException($"Click did not change DOM: {changed}");
    }

    Console.WriteLine($"stage=playwright-click actual={changed}");
    await page.EvaluateAsync("window.chrome.webview.postMessage('playwright-clicked')");
    await exited.WaitAsync(TimeSpan.FromSeconds(15));
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"Host failed: {process.ExitCode}");
    }

    Console.WriteLine("stage=driver-success");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"stage=driver-error error={ex}");
    return 1;
}
finally
{
    if (started && !process.HasExited)
    {
        process.Kill(entireProcessTree: true);
        process.WaitForExit();
    }
}
