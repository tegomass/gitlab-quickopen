using System.Runtime.InteropServices;
using Windows.Security.Credentials;

namespace QuickOpenForGitLab;

/// <summary>
/// The direct-mode token, in Windows Credential Manager (PasswordVault): encrypted for the Windows
/// user, never written to a file. One token per GitLab URL.
/// </summary>
internal static class TokenStore
{
    private const string Resource = "quickopen-for-gitlab";

    public static string? Get(string gitLabUrl)
    {
        try
        {
            var credential = new PasswordVault().Retrieve(Resource, gitLabUrl);
            credential.RetrievePassword();
            return credential.Password;
        }
        catch (COMException)
        {
            return null; // not saved yet
        }
    }

    public static void Set(string gitLabUrl, string token)
    {
        Remove(gitLabUrl);
        new PasswordVault().Add(new PasswordCredential(Resource, gitLabUrl, token));
    }

    public static bool Remove(string gitLabUrl)
    {
        try
        {
            var vault = new PasswordVault();
            vault.Remove(vault.Retrieve(Resource, gitLabUrl));
            return true;
        }
        catch (COMException)
        {
            return false;
        }
    }
}
