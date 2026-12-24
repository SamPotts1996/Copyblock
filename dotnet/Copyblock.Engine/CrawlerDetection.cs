namespace Copyblock.Engine;

internal static class CrawlerDetection
{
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

    internal static (BrowserFamily Family, bool IsBrowser, bool IsCrawler) Classify(
        VisitRequest input, string[] additions)
    {
        var claim = BrowserAdmission.Evaluate(input.UserAgent, input.Brands);
        if (claim.Allowed) return (claim.Family, true, false);
        var crawler = DeclaresCrawler(input.UserAgent, additions);
        // Keep the existing mobile fallback. A browser claim alone never grants a visit.
        var browser = !crawler && input.UserAgent.StartsWith("Mozilla/5.0 ", StringComparison.Ordinal);
        return (claim.Family, browser, crawler);
    }
}
