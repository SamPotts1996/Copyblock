using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Copyblock.Captcha;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

[assembly: InternalsVisibleTo("Copyblock.Host")]

namespace Copyblock.AspNetCore;

public enum CopyblockMode { Observe, Enforce }

internal sealed record VisitRequest(string Method, string Kind, string Target, string UserAgent,
    string Brands, string Cookie, string Nonce, string Mark, string Site);

internal sealed record Decision(int Status, string? Html = null, string? Cookie = null,
    string? Location = null, int? RetryAfter = null, string? Policy = null)
{
    internal static void PreventCaching(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        response.Headers["CDN-Cache-Control"] = "no-store";
    }

    internal Task Send(HttpResponse response, bool head)
    {
        PreventCaching(response);
        response.StatusCode = Status;
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        if (Location != null) response.Headers.Location = Location;
        if (RetryAfter.HasValue) response.Headers.RetryAfter = RetryAfter.Value.ToString();
        if (Cookie != null)
            response.Cookies.Append(CheckPage.Cookie, Cookie, new CookieOptions
            {
                Path = "/", HttpOnly = true, SameSite = SameSiteMode.Lax,
                Secure = true, MaxAge = VisitorGate.Lifetime
            });
        if (Html == null) return Task.CompletedTask;
        response.ContentType = "text/html; charset=utf-8";
        response.Headers.ContentSecurityPolicy = Policy ?? CheckPage.Policy;
        return head ? Task.CompletedTask : response.WriteAsync(Html, response.HttpContext.RequestAborted);
    }
}

internal sealed class VisitorGate(CopyblockMode mode, ILogger logger, ResponseChoice choices) : IDisposable
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(20);
    private readonly MemoryCache _sessions = new(new MemoryCacheOptions { SizeLimit = 4096 });
    private readonly CollectiveUpdates _updates = new(logger);

    private sealed class Visit(BrowserFamily family, string destination, PuzzleKind puzzle)
    {
        internal BrowserFamily Family { get; } = family;
        internal string Destination { get; set; } = destination;
        internal SymbolChallenge Challenge { get; } = new(puzzle);
        internal bool Granted;
        internal bool Closed;
    }

    private static readonly HashSet<string> Crawlers = new(StringComparer.OrdinalIgnoreCase)
    {
        "GPTBot", "OAI-SearchBot", "ChatGPT-User", "ClaudeBot", "Claude-User", "Claude-SearchBot",
        "PerplexityBot", "Perplexity-User", "CCBot", "Bytespider", "Amazonbot", "HeadlessChrome",
        "FirecrawlAgent", "StoleSi", "WebsiteColorPalette", "Uncage", "Urlbox", "LiveryBot",
        "Google-CloudVertexBot", "DeepSeek", "DeepSeekBot", "DeepSeekCrawler"
    };

    // Match product declarations and the conventional "(compatible; Product/version; ...)"
    // form. Ignore platform comments, including phone model names and device build strings.
    private static bool DeclaresCrawler(string name, string[] additions)
    {
        bool Matches(string product) => Crawlers.Contains(product) || additions.Contains(product, StringComparer.OrdinalIgnoreCase);
        using var message = new HttpRequestMessage();
        if (!message.Headers.UserAgent.TryParseAdd(name)) return false;
        foreach (var part in message.Headers.UserAgent)
        {
            if (part.Product is { } product && Matches(product.Name)) return true;
            if (part.Comment is not { } comment ||
                !comment.StartsWith("(compatible;", StringComparison.OrdinalIgnoreCase)) continue;
            var candidate = comment["(compatible;".Length..^1].Split(';', 2)[0].Trim();
            if (System.Net.Http.Headers.ProductHeaderValue.TryParse(candidate, out var declared)
                && Matches(declared.Name)) return true;
        }
        return false;
    }

    private static bool Browser(VisitRequest input, string[] additions, out BrowserFamily family, out bool crawler)
    {
        var headers = new HeaderDictionary { ["User-Agent"] = input.UserAgent };
        if (input.Brands.Length != 0) headers["Sec-CH-UA"] = input.Brands;
        var claim = BrowserAdmission.Evaluate(headers);
        family = claim.Family;
        crawler = !claim.Allowed && DeclaresCrawler(input.UserAgent, additions);
        if (claim.Allowed) return true;
        // Preserve the portfolio's mobile fallback. A missing hint never grants a visit.
        return !crawler && input.UserAgent.StartsWith("Mozilla/5.0 ", StringComparison.Ordinal);
    }

    private static bool Local(string? target)
    {
        if (target is not { Length: > 0 and <= 2048 } || target[0] != '/' || target.StartsWith("//", StringComparison.Ordinal)
            || target.Any(c => c is < '!' or > '~' or '\\' or '#')) return false;
        var path = target.Split('?', 2)[0];
        return !path.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            && !path.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }

    internal Decision Decide(VisitRequest input)
    {
        var check = input.Kind == "check";
        if (input.UserAgent is not { Length: <= 1024 } || input.Brands is not { Length: <= 1024 }
            || input.Cookie is not { Length: <= 32 } || input.Site is not { Length: <= 32 }
            || !Local(input.Target) || (check
                ? input.Method != "POST" || input.Target != CheckPage.Action || input.Nonce is not { Length: 32 }
                    || input.Mark is not ("0" or "1" or "2")
                : input.Kind is not ("page" or "asset") || input.Method is not ("GET" or "HEAD")))
            return new(400);

        var release = _updates.Current;
        var browser = Browser(input, release?.Tokens ?? [], out var family, out var crawler);
        var prediction = "would-refuse-without-pass";
        var replacement = crawler && input.Kind == "page" ? choices.ForPage(input.Target, out prediction) : null;
        if (mode == CopyblockMode.Observe)
        {
            if (check) return new(409, CheckPage.Stale);
            logger.LogInformation("Observe v{Version} {Kind} {Family} {Action}", release?.Version ?? 1, input.Kind, family,
                replacement != null ? prediction :
                browser && input.Kind == "page" ? "would-check" : "would-refuse-without-pass");
            return new(204);
        }
        if (replacement != null) return replacement;
        if (!browser || (check && input.Site is not ("" or "same-origin"))) return new(403);

        var visit = input.Cookie.Length == 32 ? _sessions.Get<Visit>(input.Cookie) : null;
        if (visit?.Family != family) visit = null;
        if (check)
        {
            if (visit == null) return new(409, CheckPage.Stale);
            lock (visit)
            {
                switch (visit.Challenge.Submit(input.Nonce, input.Mark))
                {
                    case Answer.Passed:
                        visit.Granted = true;
                        return new(303, Location: visit.Destination);
                    case Answer.Retry:
                        return new(303, Location: visit.Destination);
                    case Answer.Closed:
                        visit.Closed = true;
                        return new(429, CheckPage.Closed);
                    default:
                        return new(409, CheckPage.Stale);
                }
            }
        }

        if (visit != null)
        {
            lock (visit)
            {
                if (visit.Granted) return new(204);
                if (input.Kind == "asset") return new(403);
                if (visit.Closed) return new(429, CheckPage.Closed);
                if (input.Method == "HEAD") return new(200);
                visit.Destination = input.Target;
                return new(200, visit.Challenge.Render());
            }
        }
        if (input.Kind == "asset") return new(403);
        if (input.Method == "HEAD") return new(200);
        var id = RandomNumberGenerator.GetHexString(32);
        visit = new Visit(family, input.Target, choices.Puzzle);
        _sessions.Set(id, visit, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = Lifetime });
        if (!_sessions.TryGetValue(id, out _)) return new(429, RetryAfter: 60);
        return new(200, visit.Challenge.Render(), Cookie: id);
    }

    public void Dispose()
    {
        _updates.Dispose();
        _sessions.Dispose();
    }
}
