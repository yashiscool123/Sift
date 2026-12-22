using Sift.Core.Dns;
using Sift.Desktop.ViewModels.Overlays;
using CommunityToolkit.Mvvm.Input;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>Home commands for real tests, browser, navigation and protection shortcuts.</summary>
public sealed partial class HomeViewModel
{
    public const string AdBlockTestUrl = "https://adblock.turtlecute.org/";

    [RelayCommand]
    private void OpenStatistics() => Host.Navigate(new StatisticsViewModel(Host, State));

    [RelayCommand]
    private void OpenLogs() => Host.Navigate(new LogsViewModel(Host, State));

    [RelayCommand]
    private void OpenBrowser() => Host.Navigate(new BrowserViewModel(Host, State));

    [RelayCommand]
    private void OpenTestPage()
    {
        Host.Navigate(new BrowserViewModel(Host, State, AdBlockTestUrl));
        Host.ShowSnackbar("Opened the ad blocking test page in the Sift browser.");
    }

    [RelayCommand]
    private void OpenDns() => Host.OpenSettingsPage(new DnsServerViewModel(Host, State));

    [RelayCommand]
    private void OpenSystemProtection() => Host.OpenSettingsPage(new SystemProtectionViewModel(Host, State));

    [RelayCommand]
    private void OpenVpn() => Host.OpenSettingsPage(new VpnViewModel(Host, State));

    [RelayCommand]
    private void OpenFirewall() => Host.SelectTab(TabKind.Firewall);

    [RelayCommand]
    private void OpenFilter() => Host.SelectTab(TabKind.Filter);

    [RelayCommand]
    private void OpenDomainRules() => Host.SelectTab(TabKind.DomainRules);

    [RelayCommand]
    private async Task CheckDnsLeakAsync()
    {
        if (IsDnsLeakRunning) return;
        IsDnsLeakRunning = true;
        var initial = "Starting DNS leak test session…";
        Progress.Start("DNS leak test", initial);
        State.App.Activities.Begin("dns-leak", "DNS leak test", initial);
        Host.ShowSnackbar("Running DNS leak test…");
        try
        {
            var result = await DnsLeakService.RunAsync(Settings, stage => RunOnUi(() =>
            {
                var detail = stage switch
                {
                    "probing" => "Sending probe queries and watching for resolvers…",
                    "analyzing" => "Analyzing detected DNS resolvers…",
                    _ => initial,
                };
                Progress.Update(detail, indeterminate: true);
                State.App.Activities.ReportIndeterminate("dns-leak", detail);
            }));
            if (result.Response is null)
            {
                var error = result.Error ?? "The DNS leak test could not complete.";
                Progress.Fail(error, "DNS leak test failed");
                State.App.Activities.Fail("dns-leak", error);
                Host.ShowOverlay(new InfoSheetViewModel("DNS leak test", error));
                return;
            }
            var r = result.Response;
            var lines = new List<string>
            {
                "Verdict: " + r.Verdict,
                r.IsLeak ? "Leak detected: yes" : "Leak detected: no",
                r.HasEcsLeak ? "EDNS Client Subnet leak: yes" : "EDNS Client Subnet leak: no",
                $"Detected resolvers: {r.DetectedResolverCount}",
            };
            if (!string.IsNullOrWhiteSpace(r.Message)) lines.Add(r.Message);
            if (r.Client is not null && !string.IsNullOrWhiteSpace(r.Client.Ip))
                lines.Add($"Your IP: {r.Client.Ip} {r.Client.Country} {r.Client.AsOrg}".Trim());
            foreach (var resolver in r.Resolvers.Take(12))
            {
                var detail = string.Join(" ", new[] { resolver.Org, resolver.Country, resolver.City }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
                lines.Add($"· {resolver.Ip}" + (detail.Length > 0 ? " — " + detail : "") +
                    (string.IsNullOrWhiteSpace(resolver.ClientSubnet) ? "" : $" (ECS {resolver.ClientSubnet})"));
            }
            if (r.Resolvers.Count == 0)
                lines.Add("The probe service did not observe any resolver. Check your connection or resolver protocol.");
            Progress.Stop();
            State.App.Activities.Complete("dns-leak", "DNS leak test complete.");
            Host.ShowOverlay(new InfoSheetViewModel("DNS leak test result", string.Join(Environment.NewLine, lines)));
        }
        catch (Exception ex)
        {
            Progress.Fail(ex.Message, "DNS leak test failed");
            State.App.Activities.Fail("dns-leak", ex.Message);
            Host.ShowOverlay(new InfoSheetViewModel("DNS leak test", "DNS leak test failed: " + ex.Message));
        }
        finally
        {
            IsDnsLeakRunning = false;
        }
    }
}
