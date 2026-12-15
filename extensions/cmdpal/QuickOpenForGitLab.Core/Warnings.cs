namespace QuickOpenForGitLab.Core;

/// <summary>Same rule as warning() in app.py: a revoked token, or one expiring within warnDays.</summary>
public static class Warnings
{
    public const string Prefix = "⚠ ";

    public static int? DaysLeft(string? expiresAt, DateOnly today) =>
        DateOnly.TryParse(expiresAt, System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? d.DayNumber - today.DayNumber
            : null;

    public static string? For(bool tokenRejected, string? expiresAt, DateOnly today, int warnDays = 14)
    {
        if (tokenRejected)
        {
            return Prefix + "quickopen-for-gitlab: token invalid or revoked, renew it";
        }

        var days = DaysLeft(expiresAt, today);
        return days is not null && days <= warnDays
            ? Prefix + $"quickopen-for-gitlab: token expires in {days} days, renew it"
            : null;
    }
}
