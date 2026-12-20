using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Sift.Core.Storage;
using Sift.Desktop.Infrastructure;

namespace Sift.Desktop.Services;

/// <summary>
/// Opt-in anonymous crash reports. A crash log is saved under %LOCALAPPDATA%\Sift\crashes
/// and posted as a GitHub issue when a token is configured.
/// </summary>
public static class CrashReporter
{
    private const string Repo = "yashiscool123/Sift";
    private const string IssuesApi = "https://api.github.com/repos/" + Repo + "/issues";
    private static readonly HttpClient Client = CreateClient();
    private static AppState? _state;
    private static int _installed;

    public static void Install(AppState state)
    {
        _state = state;
        if (Interlocked.Exchange(ref _installed, 1) == 1) return;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) Report(ex, "UnhandledException");
        };
        System.Windows.Application.Current.DispatcherUnhandledException += (_, args) =>
        {
            Report(args.Exception, "DispatcherUnhandledException");
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Report(args.Exception, "UnobservedTaskException");
            args.SetObserved();
        };
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Sift-Windows", "0.2"));
        return client;
    }

    private static void Report(Exception exception, string source)
    {
        try
        {
            var state = _state;
            if (state is null || !state.Settings.AnonymousCrashReporting) return;
            var report = BuildReport(exception, source);
            var dir = Path.Combine(AppPaths.DataDirectory, "crashes");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}.log");
            File.WriteAllText(file, report, Encoding.UTF8);

            var token = ResolveToken();
            if (token.Length == 0)
            {
                TryUploadPending(dir, token);
                return;
            }
            TryUploadPending(dir, token);
        }
        catch (Exception)
        {
            // Crash reporting must never crash the app again.
        }
    }

    private static string ResolveToken()
    {
        var fromEnv = (Environment.GetEnvironmentVariable("SIFT_GITHUB_ISSUE_TOKEN") ?? "").Trim();
        if (fromEnv.Length > 0) return fromEnv;
        try
        {
            var tokenFile = Path.Combine(AppPaths.DataDirectory, "github_issue_token.txt");
            if (File.Exists(tokenFile)) return File.ReadAllText(tokenFile).Trim();
        }
        catch (Exception)
        {
            // Ignore unreadable token files.
        }
        return "";
    }

    private static void TryUploadPending(string dir, string token)
    {
        foreach (var file in Directory.GetFiles(dir, "crash-*.log").OrderBy(f => f))
        {
            var report = File.ReadAllText(file);
            if (token.Length > 0 && Upload(token, "Sift crash report", report))
                File.Delete(file);
        }
    }

    private static bool Upload(string token, string title, string report)
    {
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                title,
                body = "### Anonymous Crash Report\n\n```text\n" + report + "\n```",
            });
            using var request = new HttpRequestMessage(HttpMethod.Post, IssuesApi)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = Client.Send(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string BuildReport(Exception exception, string source)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Time: " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        sb.AppendLine("App: Sift " + AppVersion.Display + " (Windows)");
        sb.AppendLine("OS: " + Environment.OSVersion.VersionString);
        sb.AppendLine("Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        sb.AppendLine("Source: " + source);
        sb.AppendLine();
        sb.AppendLine("Exception:");
        sb.AppendLine(exception.ToString());
        try
        {
            var dataDir = AppPaths.DataDirectory;
            var logFile = Directory.GetFiles(dataDir, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (logFile is not null)
            {
                sb.AppendLine();
                sb.AppendLine("Recent log:");
                var lines = File.ReadLines(logFile).TakeLast(150);
                sb.AppendLine(string.Join(Environment.NewLine, lines));
            }
        }
        catch (Exception)
        {
            // Logs are optional.
        }
        return sb.ToString();
    }
}
