using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;

namespace Sift.Ui.Tests;

/// <summary>
/// Launches one isolated Sift instance (own temp data folder) and gives
/// simple find / wait helpers over UI Automation.
/// </summary>
public sealed class AppSession : IDisposable
{
    public const string SeededSettings = """
        {
          "OnboardingCompleted": true,
          "ThemeMode": "Dark",
          "AccentPreset": "Green",
          "WindowWidth": 1160,
          "WindowHeight": 800,
          "WindowLeft": 80,
          "WindowTop": 40,
          "WindowMaximized": false,
          "FilterAutoUpdate": false,
          "VpnAutoUpdate": false
        }
        """;

    public static string CompactSettings =>
        SeededSettings.Replace("\"WindowWidth\": 1160", "\"WindowWidth\": 440")
                      .Replace("\"WindowLeft\": 80", "\"WindowLeft\": 100");

    public Application App { get; }
    public UIA3Automation Automation { get; }
    public Window Window { get; }
    public string DataDir { get; }

    private AppSession(Application app, UIA3Automation automation, Window window, string dataDir)
    {
        App = app;
        Automation = automation;
        Window = window;
        DataDir = dataDir;
    }

    public static string ExePath
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Sift.slnx")))
                dir = dir.Parent;
            if (dir is null) throw new InvalidOperationException("Cannot find repository root (Sift.slnx).");
            var config = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
            var exe = Path.Combine(dir.FullName, "src", "Sift.Desktop", "bin", config, "net10.0-windows", "Sift.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException($"Build the desktop app first. Missing: {exe}");
            return exe;
        }
    }

    private static string? EnginePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Sift.slnx")))
            dir = dir.Parent;
        if (dir is null) return null;
        var exe = Path.Combine(dir.FullName, "native", "sift-engine", "bin", "sift-engine.exe");
        return File.Exists(exe) ? exe : null;
    }

    /// <summary>Starts Sift with a fresh data folder and optional seeded settings / rules.</summary>
    public static AppSession Launch(string? settingsJson = null, string? rulesJson = null, string? vpnJson = null, string? filtersJson = null)
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "sift-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDir);
        if (settingsJson is not null) File.WriteAllText(Path.Combine(dataDir, "settings.json"), settingsJson);
        if (rulesJson is not null) File.WriteAllText(Path.Combine(dataDir, "rules.json"), rulesJson);
        if (vpnJson is not null) File.WriteAllText(Path.Combine(dataDir, "vpn-servers.json"), vpnJson);
        if (filtersJson is not null) File.WriteAllText(Path.Combine(dataDir, "filters.json"), filtersJson);

        var psi = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(ExePath)!,
        };
        psi.Environment["SIFT_DATA_DIR"] = dataDir;
        psi.Environment["SIFT_LOCAL_TUNNEL"] = "off";
        var engine = EnginePath();
        if (engine is not null) psi.Environment["SIFT_ENGINE_PATH"] = engine;

        var app = Application.Launch(psi);
        var automation = new UIA3Automation();
        try
        {
            var window = WaitForMainWindow(app, automation);
            return new AppSession(app, automation, window, dataDir);
        }
        catch
        {
            try { if (!app.HasExited) app.Kill(); } catch { /* best effort */ }
            automation.Dispose();
            throw;
        }
    }

    private static Window WaitForMainWindow(Application app, UIA3Automation automation)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(20))
        {
            try
            {
                var found = app.GetAllTopLevelWindows(automation)
                    .FirstOrDefault(w => w.Properties.Name.ValueOrDefault == "Sift");
                if (found is not null) return found;
            }
            catch
            {
                // UIA can fail briefly while the window is still created.
            }
            Thread.Sleep(150);
        }
        throw new Xunit.Sdk.XunitException("Sift main window did not appear within 20 s.");
    }

    public void WaitFor(Func<bool> probe, string what, int timeoutMs = 10000)
    {
        var sw = Stopwatch.StartNew();
        string? lastError = null;
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                if (probe()) return;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
            Thread.Sleep(100);
        }
        throw new Xunit.Sdk.XunitException($"Timed out after {timeoutMs} ms waiting for {what}. Last error: {lastError ?? "none"}");
    }

    public AutomationElement? Find(ControlType type, string name) =>
        Window.FindFirstDescendant(cf => cf.ByControlType(type).And(cf.ByName(name)));

    public bool HasText(string text) => Find(ControlType.Text, text) is not null;

    public bool HasButton(string name) => Find(ControlType.Button, name) is not null;

    public bool HasTextContaining(string part) =>
        Window.FindAllDescendants().Any(e => e.ControlType == ControlType.Text && (e.Properties.Name.ValueOrDefault ?? "").Contains(part, StringComparison.Ordinal));

    public void WaitTextContaining(string part, int timeoutMs = 10000) =>
        WaitFor(() => HasTextContaining(part), $"text containing '{part}'", timeoutMs);

    public void WaitText(string text, int timeoutMs = 10000) =>
        WaitFor(() => HasText(text), $"text '{text}'", timeoutMs);

    public void WaitTextGone(string text, int timeoutMs = 10000) =>
        WaitFor(() => !HasText(text), $"text '{text}' to disappear", timeoutMs);

    public void WaitButton(string name, int timeoutMs = 10000) =>
        WaitFor(() => HasButton(name), $"button '{name}'", timeoutMs);

    public void ClickButton(string name)
    {
        WaitFor(() => HasButton(name), $"button '{name}'");
        Find(ControlType.Button, name)!.Patterns.Invoke.Pattern.Invoke();
    }

    public void SelectListItem(string name)
    {
        WaitFor(() => Find(ControlType.ListItem, name) is not null, $"list item '{name}'");
        Find(ControlType.ListItem, name)!.Patterns.SelectionItem.Pattern.Select();
    }

    public void SelectRadio(string name)
    {
        WaitFor(() => Find(ControlType.RadioButton, name) is not null, $"radio button '{name}'");
        Find(ControlType.RadioButton, name)!.Patterns.SelectionItem.Pattern.Select();
    }

    public void SetText(string name, string value)
    {
        WaitFor(() => Find(ControlType.Edit, name) is not null, $"edit box '{name}'");
        Find(ControlType.Edit, name)!.AsTextBox().Text = value;
    }

    public bool IsListItemSelected(string name)
    {
        var item = Find(ControlType.ListItem, name);
        return item is not null && item.Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    public string ReadDataFile(string fileName) => File.ReadAllText(Path.Combine(DataDir, fileName));

    public void Dispose()
    {
        try
        {
            if (!App.HasExited)
            {
                Window.Patterns.Window.Pattern.Close();
                for (var i = 0; i < 30 && !App.HasExited; i++) Thread.Sleep(100);
            }
        }
        catch
        {
            // Window may already be gone.
        }
        try { if (!App.HasExited) App.Kill(); } catch { /* best effort */ }
        try { Automation.Dispose(); } catch { /* best effort */ }
        for (var i = 0; i < 5; i++)
        {
            try
            {
                if (Directory.Exists(DataDir)) Directory.Delete(DataDir, true);
                break;
            }
            catch
            {
                Thread.Sleep(150);
            }
        }
    }
}
