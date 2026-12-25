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
/// the local frontend after a browser bootstrap and validated on each API
/// request. This is not an isolation boundary against same-user local processes.
/// </summary>
public class LocalAccessTokenService
{
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromHours(8);
    private readonly Dictionary<string, Session> _tokens = new(StringComparer.Ordinal);
    private readonly object _lock = new();
    private readonly TimeProvider _timeProvider;

    public LocalAccessTokenService(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string IssueToken()
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        lock (_lock)
        {
            RemoveExpired(now);
            _tokens[token] = new Session(now.Add(IdleLifetime), now.Add(MaximumLifetime));
        }
        return token;
    }

    public bool ValidateToken(string? token) => TryValidateToken(token, out _);

    public bool TryValidateToken(string? token, out DateTime expiresAt)
    {
        expiresAt = default;
        if (string.IsNullOrWhiteSpace(token)) return false;
        lock (_lock)
        {
            var tokenBytes = Encoding.UTF8.GetBytes(token);
            string? matchedToken = null;
            Session? matchedSession = null;
            foreach (var candidate in _tokens)
            {
                var candidateBytes = Encoding.UTF8.GetBytes(candidate.Key);
                if (CryptographicOperations.FixedTimeEquals(tokenBytes, candidateBytes))
                {
                    matchedToken = candidate.Key;
                    matchedSession = candidate.Value;
                }
            }
            if (matchedToken == null || matchedSession == null) return false;

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (now >= matchedSession.ExpiresAt || now >= matchedSession.MaximumExpiresAt)
            {
                _tokens.Remove(matchedToken);
                return false;
            }

            expiresAt = Min(now.Add(IdleLifetime), matchedSession.MaximumExpiresAt);
            _tokens[matchedToken] = matchedSession with { ExpiresAt = expiresAt };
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
            RemoveExpired(_timeProvider.GetUtcNow().UtcDateTime);
    }

    private void RemoveExpired(DateTime now)
    {
        var expired = _tokens
            .Where(entry => entry.Value.ExpiresAt <= now || entry.Value.MaximumExpiresAt <= now)
            .Select(entry => entry.Key)
            .ToArray();
        foreach (var key in expired) _tokens.Remove(key);
    }

    private static DateTime Min(DateTime left, DateTime right) => left <= right ? left : right;

    private sealed record Session(DateTime ExpiresAt, DateTime MaximumExpiresAt);
}

/// <summary>
/// Single-use, short-lived bootstrap proof delivered to a browser navigation.
/// Origin validation is still required but is not authentication.
/// </summary>
public sealed class BootstrapSecretService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    private readonly object _lock = new();
    private readonly TimeProvider _timeProvider;
    private string? _secret;
    private DateTime _expiresAt;

    public BootstrapSecretService(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Create()
    {
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        lock (_lock)
        {
            _secret = secret;
            _expiresAt = _timeProvider.GetUtcNow().UtcDateTime.Add(Lifetime);
        }
        return secret;
    }

    public bool TryGetDeliverySecret(out string secret, out DateTime expiresAt)
    {
        lock (_lock)
        {
            if (_secret == null || _timeProvider.GetUtcNow().UtcDateTime >= _expiresAt)
            {
                _secret = null;
                secret = string.Empty;
                expiresAt = default;
                return false;
            }

            secret = _secret;
            expiresAt = _expiresAt;
            return true;
        }
    }

    public bool Consume(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return false;
        var supplied = Encoding.UTF8.GetBytes(secret);
        lock (_lock)
        {
            if (_secret == null || _timeProvider.GetUtcNow().UtcDateTime >= _expiresAt)
            {
                _secret = null;
                return false;
            }

            var expected = Encoding.UTF8.GetBytes(_secret);
            var valid = CryptographicOperations.FixedTimeEquals(supplied, expected);
            if (valid) _secret = null;
            return valid;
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
