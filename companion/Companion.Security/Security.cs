using System.Security.Cryptography;
using System.Text;

namespace Companion.Security;

/// <summary>
/// Ensures the Companion API binds only to the local machine and never exposes
/// hardware-control endpoints to remote networks.
/// </summary>
public static class LocalHostPolicy
{
    /// <summary>
    /// Returns the only allowed bind addresses: IPv4 localhost and IPv6 localhost.
    /// </summary>
    public static string[] AllowedBindAddresses => new[] { "127.0.0.1", "::1" };

    /// <summary>
    /// Validates that a given bind address is a local loopback address.
    /// </summary>
    public static bool IsLocalBindAddress(string address) =>
        address == "127.0.0.1" || address == "::1" || address == "localhost";

    /// <summary>
    /// The default local API port.
    /// </summary>
    public const int DefaultPort = 47123;
}

/// <summary>
/// Validates request origins for the local API. Only same-origin local requests
/// from the GPUSetting frontend are permitted.
/// </summary>
public class OriginValidator
{
    private static readonly HashSet<string> AllowedOrigins = new(StringComparer.OrdinalIgnoreCase)
    {
        "http://127.0.0.1:47123",
        "http://localhost:47123",
        "http://127.0.0.1:5173",   // Vite dev server
        "http://localhost:5173",
        "https://127.0.0.1:5173",
        "https://localhost:5173"
    };

    public bool IsOriginAllowed(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin)) return false;
        return AllowedOrigins.Contains(origin.Trim());
    }
}

/// <summary>
/// Short-lived access tokens for the local Companion API. Tokens are issued to
/// the local frontend after a local handshake and validated on each control
/// request. This prevents unauthorized local processes from issuing GPU commands.
/// </summary>
public class LocalAccessTokenService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(10);
    private readonly Dictionary<string, DateTime> _tokens = new(StringComparer.Ordinal);
    private readonly object _lock = new();

    public string IssueToken() 
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        lock (_lock) { _tokens[token] = DateTime.UtcNow.Add(TokenLifetime); }
        return token;
    }

    public bool ValidateToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        lock (_lock)
        {
            DateTime? matchedExpiry = null;
            var tokenBytes = Encoding.UTF8.GetBytes(token);
            foreach (var candidate in _tokens)
            {
                var candidateBytes = Encoding.UTF8.GetBytes(candidate.Key);
                if (CryptographicOperations.FixedTimeEquals(tokenBytes, candidateBytes))
                    matchedExpiry = candidate.Value;
            }
            if (!matchedExpiry.HasValue) return false;
            var expiry = matchedExpiry.Value;
            if (DateTime.UtcNow > expiry)
            {
                _tokens.Remove(token);
                return false;
            }
            return true;
        }
    }

    public void RevokeToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        lock (_lock) { _tokens.Remove(token); }
    }

    public void CleanupExpired()
    {
        lock (_lock)
        {
            var expired = _tokens.Where(kv => kv.Value < DateTime.UtcNow).Select(kv => kv.Key).ToList();
            foreach (var k in expired) _tokens.Remove(k);
        }
    }
}

/// <summary>
/// Validates incoming request data to prevent malformed or dangerous payloads.
/// </summary>
public static class RequestValidator
{
    public static bool IsValidGpuId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 128;

    public static bool IsValidProfileName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 128;

    public static bool IsValidSettingValue(double? value, double? min, double? max)
    {
        if (!value.HasValue) return true;
        if (min.HasValue && value < min) return false;
        if (max.HasValue && value > max) return false;
        return true;
    }
}
