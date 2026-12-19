using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Sift.Desktop.Views;

/// <summary>Decorative icon-font glyph. Creates no automation peer, so narration skips it.</summary>
public sealed class IconTextBlock : TextBlock
{
    protected override AutomationPeer OnCreateAutomationPeer() => null!;
}
