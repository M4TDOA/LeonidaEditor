using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace LeonidaEditor.Core.Security;

/// <summary>
/// The per-run secret the engine requires on every request. A new one is made
/// at every start, kept only in memory, and never written to disk or logs.
/// </summary>
public static partial class SessionToken
{
    /// <summary>32 random bytes, base64url: 43 characters of A-Z a-z 0-9 - _.</summary>
    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var token = Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        CryptographicOperations.ZeroMemory(bytes);
        return token;
    }

    /// <summary>The format the engine accepts (engine/app.py checks the same pattern).</summary>
    public static bool IsValid(string? token) => token is not null && Pattern().IsMatch(token);

    [GeneratedRegex("^[A-Za-z0-9_-]{32,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
