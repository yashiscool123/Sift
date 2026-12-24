using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Sift.Core.Dns;
using Sift.Core.SystemIntegration;

namespace Sift.Desktop.ViewModels.Pages;

/// <summary>DNS provider row with its inline ping result and sort key.</summary>
public sealed class DnsProviderRow : ObservableObject
{
    private static readonly Brush FastBrush = CreateBrush(5, 150, 105);
    private static readonly Brush MediumBrush = CreateBrush(217, 119, 6);
    private static readonly Brush SlowBrush = CreateBrush(220, 38, 38);
    private static readonly Brush NeutralBrush = CreateBrush(107, 114, 128);
    private static readonly Brush BadgeTextBrush = CreateBrush(255, 255, 255);

    private string _pingText = "";
    private Brush _pingBackground = NeutralBrush;
    private int? _latencyMs;
    private string _resolvedAddress;

    public DnsProviderRow(DnsProvider provider, string? resolvedAddress = null)
    {
        Provider = provider;
        _resolvedAddress = resolvedAddress ?? (provider.Id == "system" ? SystemDnsResolver.Resolve().Primary : provider.Address);
    }

    public DnsProvider Provider { get; }
    public string Name => Provider.Name;
    public string Address => Provider.Id == "system" ? _resolvedAddress : Provider.Address;
    public void UpdateSystemAddress(string address)
    {
        if (Provider.Id != "system" || string.Equals(_resolvedAddress, address, StringComparison.OrdinalIgnoreCase)) return;
        _resolvedAddress = address;
        OnPropertyChanged(nameof(Address));
    }
    public string Category => Provider.Category;
    public string Protocol => Provider.Protocol;
    public string Description => Provider.Description;
    public bool CanPing => Provider.Id is not ("system" or "custom") && Provider.Address.Length > 0;
    public string PingText => _pingText;
    public Brush PingBackground => _pingBackground;
    public Brush PingForeground => BadgeTextBrush;
    public bool HasPing => _pingText.Length > 0;
    public long SortKey => _latencyMs is { } ms ? ms : HasPing ? 1_000_000L : 2_000_000L;

    public void MarkTesting()
    {
        _latencyMs = null;
        SetPing("Testing…", NeutralBrush);
    }

    public void ApplyResult(int? latencyMs)
    {
        _latencyMs = latencyMs;
        if (latencyMs is not { } ms)
        {
            SetPing("No reply", SlowBrush);
            return;
        }
        var background = ms <= 60 ? FastBrush : ms <= 150 ? MediumBrush : SlowBrush;
        SetPing($"{ms} ms", background);
    }

    private void SetPing(string text, Brush background)
    {
        _pingText = text;
        _pingBackground = background;
        OnPropertyChanged(nameof(PingText));
        OnPropertyChanged(nameof(PingBackground));
        OnPropertyChanged(nameof(HasPing));
        OnPropertyChanged(nameof(SortKey));
    }

    private static Brush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
