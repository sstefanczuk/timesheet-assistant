using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static class Program
{
    private const string ExpectedText = "webview2-probe-ok";

    [STAThread]
    private static int Main(string[] args)
    {
        var cdpPort = args.Length == 1 && int.TryParse(args[0], out var port) && port > 0 && port <= 65535 ? port : 0;
        Console.WriteLine("stage=process-start");
        ApplicationConfiguration.Initialize();
        using var form = new Form { Text = "WebView2 probe", Width = 640, Height = 480 };
        using var webView = new WebView2 { Dock = DockStyle.Fill };
        using var timeout = new System.Windows.Forms.Timer { Interval = 30000 };
        var result = 1;
        string? profile = null;

        void Fail(string stage, string message)
        {
            Console.Error.WriteLine($"stage={stage} error={message}");
            form.Close();
        }

        timeout.Tick += (_, _) => Fail("timeout", "Probe exceeded 30 seconds");
        webView.CoreWebView2InitializationCompleted += (_, e) =>
            Console.WriteLine($"stage=initialization success={e.IsSuccess} error={e.InitializationException}");
        form.Controls.Add(webView);
        form.Shown += async (_, _) =>
        {
            timeout.Start();
            try
            {
                profile = Path.Combine(Path.GetTempPath(), "webview2-probe-" + Guid.NewGuid().ToString("N"));
                Console.WriteLine($"stage=profile path={profile}");
                var options = new CoreWebView2EnvironmentOptions();
                if (cdpPort != 0)
                {
                    options.AdditionalBrowserArguments = $"--remote-debugging-address=127.0.0.1 --remote-debugging-port={cdpPort}";
                }

                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile, options: options);
                Console.WriteLine($"stage=runtime version={environment.BrowserVersionString}");
                await webView.EnsureCoreWebView2Async(environment);
                webView.CoreWebView2.WebMessageReceived += async (_, e) =>
                {
                    if (e.TryGetWebMessageAsString() == "playwright-clicked")
                    {
                        Console.WriteLine("stage=host-message actual=playwright-clicked");
                        result = 0;
                        await Task.Delay(500);
                        form.Close();
                    }
                };
                webView.CoreWebView2.NavigationCompleted += async (_, e) =>
                {
                    Console.WriteLine($"stage=navigation success={e.IsSuccess} error={e.WebErrorStatus}");
                    // NavigateToString can cancel the control's initial blank navigation.
                    if (!e.IsSuccess && e.WebErrorStatus == CoreWebView2WebErrorStatus.ConnectionAborted)
                    {
                        return;
                    }

                    if (!e.IsSuccess)
                    {
                        Fail("navigation", e.WebErrorStatus.ToString());
                        return;
                    }

                    try
                    {
                        var json = await webView.CoreWebView2.ExecuteScriptAsync("document.getElementById('result').textContent");
                        var actual = JsonSerializer.Deserialize<string>(json);
                        Console.WriteLine($"stage=dom actual={actual}");
                        if (actual != ExpectedText)
                        {
                            Fail("dom", "Unexpected content");
                            return;
                        }

                        if (cdpPort == 0)
                        {
                            result = 0;
                            Console.WriteLine("stage=success");
                            form.Close();
                        }
                        else
                        {
                            Console.WriteLine($"stage=ready cdp-port={cdpPort}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Fail("dom", ex.ToString());
                    }
                };
                webView.NavigateToString($"<!doctype html><html><body><p id='result'>{ExpectedText}</p><button id='probe-button' onclick=\"document.getElementById('result').textContent='clicked'\">Click</button></body></html>");
            }
            catch (Exception ex)
            {
                Fail("initialization", ex.ToString());
            }
        };
        Application.Run(form);
        webView.Dispose();
        if (profile is not null && Directory.Exists(profile))
        {
            Exception? cleanupError = null;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    Directory.Delete(profile, recursive: true);
                    cleanupError = null;
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    cleanupError = ex;
                    Thread.Sleep(500);
                }
            }

            if (cleanupError is not null && Directory.Exists(profile))
            {
                Console.Error.WriteLine($"stage=profile-cleanup error={cleanupError}");
                result = 1;
            }
            else
            {
                Console.WriteLine("stage=profile-cleanup success=True");
            }
        }

        Console.WriteLine($"stage=exit code={result}");
        return result;
    }
}
