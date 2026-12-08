using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace JobTracker.Api.Auth;

/// <summary>
/// HttpOnly cookie carrying the refresh token (hybrid token strategy).
///
/// Why a cookie AND a body token (documented decision, docs/SECURITY.md):
/// - Frontend (Cloudflare Pages) and backend (MonsterASP.NET) run on different domains, so the
///   refresh cookie is a THIRD-PARTY cookie (SameSite=None; Secure). Safari/iOS block third-party
///   cookies by default and Chromium is phasing them out; relying on the cookie alone would break
///   sessions on those browsers, which is explicitly not acceptable.
/// - Therefore the server keeps BOTH paths working: when the cookie arrives, the refresh token is
///   never echoed back to JavaScript (HttpOnly = invisible to XSS); when the cookie is absent
///   (third-party cookies blocked), the client falls back to its stored token (rotated and
///   revocable server-side) and the response carries the new refresh token in the body.
/// - CSRF: the cookie is scoped to /api/v1/auth (where the only cookie-enabled actions are
///   refresh and logout), both require the custom header X-Requested-With (impossible to forge
///   cross-site without passing CORS) and an Origin check against the CORS allow-list.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "jtrt";
    public const string AntiForgeryHeader = "X-Requested-With";

    public static CookieOptions Create(IWebHostEnvironment env, IConfiguration config)
    {
        var days = config.GetValue("Jwt:RefreshTokenDays", 7);
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !env.IsDevelopment(), // SameSite=None requires Secure; hosting provides HTTPS
            SameSite = env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None,
            Path = "/api/v1/auth",
            IsEssential = true,
            MaxAge = TimeSpan.FromDays(days)
        };
    }
}
