namespace LeonidaEditor.Core.Security;

/// <summary>
/// The only web addresses Leonida Editor opens in the user's browser: https, the default port,
/// no user info, and a host on this list (or one of its subdomains). Everything else is refused.
/// </summary>
public static class ExternalLinks
{
    private static readonly string[] Hosts =
    [
        "github.com",
        "garlicsaves.com",
        "savegarage.dev",
        "gnu.org",
        "xbox.com",
        "support.xbox.com",
        "learn.microsoft.com",
        "support.microsoft.com",
    ];

    public static bool IsAllowed(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo)
        && IsKnownHost(uri.IdnHost);

    public static bool IsKnownHost(string host)
    {
        host = host.TrimEnd('.').ToLowerInvariant();
        foreach (var allowed in Hosts)
        {
            if (host == allowed || host.EndsWith("." + allowed, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}
