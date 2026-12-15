using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;

namespace QuickOpenForGitLab;

[Guid("64350ADB-8597-4501-B1D0-8585E6A1E1DA")]
public sealed partial class QuickOpenForGitLabExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;
    private readonly QuickOpenForGitLabCommandsProvider _provider = new();

    public QuickOpenForGitLabExtension(ManualResetEvent extensionDisposedEvent)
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
