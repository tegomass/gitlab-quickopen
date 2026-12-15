using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;

namespace GitLabQuickOpen;

[Guid("9D2A49D8-AE23-41ED-9649-2D8CE524AF68")]
public sealed partial class GitLabQuickOpenExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;
    private readonly GitLabQuickOpenCommandsProvider _provider = new();

    public GitLabQuickOpenExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType) => providerType switch
    {
        ProviderType.Commands => _provider,
        _ => null,
    };

    public void Dispose()
    {
        _provider.Dispose();
        _extensionDisposedEvent.Set();
    }
}
