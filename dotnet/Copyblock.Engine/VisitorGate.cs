using Copyblock.AspNetCore;
using Copyblock.Captcha;
using Microsoft.Extensions.Logging;

namespace Copyblock.Engine;

public sealed record VisitRequest(string Method, string Kind, string Target, string UserAgent,
    string Brands, string Cookie, string Nonce, string Mark, string Site);

public sealed record Decision(int Status, string? Html = null, string? Cookie = null,
    string? Location = null, int? RetryAfter = null, string? Policy = null);

// Construct one gate per site and reuse it across requests. Adapters handle all HTTP I/O.
public sealed class VisitorGate : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(20);
    private readonly ReadingSessions _sessions;
    private readonly CollectiveUpdates _updates;
    private readonly CopyblockMode _mode;
    private readonly ILogger _logger;
    private readonly ResponseChoice _choices;

    public VisitorGate(VisitorOptions options, ILogger logger, Func<string, bool>? isProtectedPage = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        if (!Enum.IsDefined(options.Mode))
            throw new ArgumentException("Choose Observe or Enforce.", nameof(options));
        _mode = options.Mode;
        _logger = logger;
        _choices = new ResponseChoice(options, isProtectedPage);
        _updates = new CollectiveUpdates(logger);
        _sessions = new ReadingSessions();
    }

    private static bool Local(string? target)
    {
        if (target is not { Length: > 0 and <= 2048 } || target[0] != '/' || target.StartsWith("//", StringComparison.Ordinal)
            || target.Any(c => c is < '!' or > '~' or '\\' or '#')) return false;
        var path = target.Split('?', 2)[0];
        return !path.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            && !path.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }

    public Decision Decide(VisitRequest input)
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
        var (family, browser, crawler) = CrawlerDetection.Classify(input, release?.Tokens ?? []);
        var prediction = "would-refuse-without-pass";
        var replacement = crawler && input.Kind == "page" ? _choices.ForPage(input.Target, out prediction) : null;
        if (_mode == CopyblockMode.Observe)
        {
            if (check) return new(409, CheckPage.Stale);
            _logger.LogInformation("Observe v{Version} {Kind} {Family} {Action}", release?.Version ?? 1, input.Kind, family,
                replacement != null ? prediction :
                browser && input.Kind == "page" ? "would-check" : "would-refuse-without-pass");
            return new(204);
        }
        if (replacement != null) return replacement;
        if (!browser || (check && input.Site is not ("" or "same-origin"))) return new(403);

        return _sessions.Read(input, family, _choices.Puzzle);
    }

    public void Dispose()
    {
        _updates.Dispose();
        _sessions.Dispose();
    }
}
