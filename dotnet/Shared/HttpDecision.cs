using Copyblock.Captcha;
using Copyblock.Engine;
using Microsoft.AspNetCore.Http;

namespace Copyblock.AspNetCore;

// Both the middleware and the loopback Host apply the same HTTP headers and cookie lifetime.
internal static class HttpDecision
{
    internal static void PreventCaching(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        response.Headers["CDN-Cache-Control"] = "no-store";
    }

    internal static Task Send(this Decision decision, HttpResponse response, bool head)
    {
        PreventCaching(response);
        response.StatusCode = decision.Status;
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        if (decision.Location != null) response.Headers.Location = decision.Location;
        if (decision.RetryAfter.HasValue) response.Headers.RetryAfter = decision.RetryAfter.Value.ToString();
        if (decision.Cookie != null)
            response.Cookies.Append(CheckPage.Cookie, decision.Cookie, new CookieOptions
            {
                Path = "/", HttpOnly = true, SameSite = SameSiteMode.Lax,
                Secure = true, MaxAge = VisitorGate.Lifetime
            });
        if (decision.Html == null) return Task.CompletedTask;
        response.ContentType = "text/html; charset=utf-8";
        response.Headers.ContentSecurityPolicy = decision.Policy ?? CheckPage.Policy;
        return head ? Task.CompletedTask : response.WriteAsync(decision.Html, response.HttpContext.RequestAborted);
    }
}
