namespace Sift.Ui.Tests;

/// <summary>UI smoke tests share the desktop, so they run one at a time.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiCollection
{
    public const string Name = "ui";
}
