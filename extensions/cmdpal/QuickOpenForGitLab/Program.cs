using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer.CsWinRT;

namespace QuickOpenForGitLab;

public static class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            global::Shmuelie.WinRTServer.ComServer server = new();
            using ManualResetEvent extensionDisposedEvent = new(false);

            // One extension instance, returned every time Command Palette asks for it.
            using QuickOpenForGitLabExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<QuickOpenForGitLabExtension, IExtension>(() => extensionInstance);
            server.Start();

            // Wait until Command Palette disposes the extension.
            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
        }
        else
        {
            Console.WriteLine("Quick Open for GitLab is a Command Palette extension: install it, then use Command Palette.");
        }
    }
}
