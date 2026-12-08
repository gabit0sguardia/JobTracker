using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace JobTracker.Application.Common;

/// <summary>
/// Pure (unit-testable) helpers for URL normalization and duplicate detection.
/// Tracking parameters that do not identify the publication are stripped.
/// </summary>
public static partial class UrlNormalizer
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static readonly string[] TrackingParams =
    [
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content", "utm_id",
        "gclid", "fbclid", "msclkid", "dclid", "twclid", "igshid", "mc_cid", "mc_eid",
        "ref", "ref_src", "referrer", "source", "track", "trk", "originalSubdomain",
        "src", "cmpid", "promo", "spm"
    ];

    /// <summary>Strips tracking params, lowercases scheme/host, removes fragment and trailing slash.</summary>
    public static string Normalize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return url.Trim().ToLowerInvariant();

        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var kept = query.AllKeys
            .Where(k => !string.IsNullOrEmpty(k) && !TrackingParams.Contains(k, StringComparer.OrdinalIgnoreCase))
            .SelectMany(k => query.GetValues(k)!.Select(v => $"{Uri.EscapeDataString(k)}={Uri.EscapeDataString(v)}"))
            .ToList();

        var path = uri.AbsolutePath is "/" ? string.Empty : uri.AbsolutePath.TrimEnd('/');
        var sb = new StringBuilder();
        sb.Append(uri.Scheme).Append("://").Append(uri.Host.ToLowerInvariant());
        if (!uri.IsDefaultPort) sb.Append(':').Append(uri.Port);
        sb.Append(path);
        if (kept.Count > 0) sb.Append('?').Append(string.Join("&", kept));
        return sb.ToString();
    }

    /// <summary>Lowercased single-spaced text used for title/company comparisons.</summary>
    public static string NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return Whitespace().Replace(text.Trim().ToLowerInvariant(), " ");
    }
}

/// <summary>Pure duplicate-detection rules shared by ingestion, import and the check-duplicate endpoint.</summary>
public static class DuplicateDetector
{
    public record Candidate(string NormalizedUrl, string? NormalizedApplicationUrl, string? ExternalId, string Portal,
        string NormalizedTitle, string NormalizedCompany, string? Location);

    public enum MatchKind { None, Confirmed, Possible }

    /// <summary>
    /// Confirmed: same external id within the same portal, or same normalized original/application URL.
    /// Possible (never auto-merged): same normalized title + company + location with a different URL.
    /// </summary>
    public static MatchKind Match(Candidate existing, Candidate incoming)
    {
        if (!string.IsNullOrEmpty(incoming.ExternalId) &&
            string.Equals(existing.ExternalId, incoming.ExternalId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(existing.Portal, incoming.Portal, StringComparison.OrdinalIgnoreCase))
            return MatchKind.Confirmed;

        if (!string.IsNullOrEmpty(incoming.NormalizedUrl) &&
            (string.Equals(existing.NormalizedUrl, incoming.NormalizedUrl, StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrEmpty(existing.NormalizedApplicationUrl) &&
              string.Equals(existing.NormalizedApplicationUrl, incoming.NormalizedUrl, StringComparison.OrdinalIgnoreCase))))
            return MatchKind.Confirmed;

        if (!string.IsNullOrEmpty(incoming.NormalizedApplicationUrl) &&
            (string.Equals(existing.NormalizedApplicationUrl, incoming.NormalizedApplicationUrl, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(existing.NormalizedUrl, incoming.NormalizedApplicationUrl, StringComparison.OrdinalIgnoreCase)))
            return MatchKind.Confirmed;

        if (!string.IsNullOrEmpty(existing.NormalizedTitle) &&
            existing.NormalizedTitle == incoming.NormalizedTitle &&
            existing.NormalizedCompany == incoming.NormalizedCompany &&
            string.Equals(existing.Location?.Trim(), incoming.Location?.Trim(), StringComparison.OrdinalIgnoreCase))
            return MatchKind.Possible;

        return MatchKind.None;
    }
}

/// <summary>Cryptographically secure API key generation and hashing contract (BCrypt in Infrastructure).</summary>
public interface IApiKeyService
{
    /// <summary>Generates a new key. Returns (rawKey, prefix, hash). The raw key is returned exactly once.</summary>
    (string RawKey, string KeyPrefix, string KeyHash) Generate();
    bool Verify(string rawKey, string storedHash);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) GenerateAccessToken(Guid userId, string email, IEnumerable<string> roles);
    string HashToken(string token);
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    Guid? AgentId { get; }
    bool IsAgent { get; }
    IReadOnlyList<string> Permissions { get; }
}
