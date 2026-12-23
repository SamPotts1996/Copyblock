using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Copyblock.AspNetCore;

internal enum BrowserFamily { Unknown, Chrome, Edge, Firefox, Safari }

// A request claim only. There is no persistent client ID or human verdict.
internal sealed record BrowserAdmissionDecision(BrowserFamily Family, bool Allowed, string Reason);

internal static class BrowserAdmission
{
    const string Version = @"[0-9]+(?:\.[0-9]+)*";
    static Regex Rule(string pattern) =>
        new(pattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    // Match a complete product sequence. An embedded client can also carry
    // Chrome and Safari compatibility tokens in the middle of its declaration.
    static readonly Regex Envelope = Rule(
        @"\AMozilla/5\.0 \((?<platform>[\x20-\x27\x2a-\x7e]+)\) (?<products>[\x20-\x7e]+)\z");
    static readonly Regex Embedded = Rule(
        @"(?i)(?:^|[ ;])(?:wv|webview|electron|headlesschrome|compatible|[^ ;/]*(?:bot|crawler|spider))(?:$|[ ;/])");
    static readonly Regex Blink = Rule(
        @"\AAppleWebKit/537\.36 \(KHTML, like Gecko\) Chrome/" + Version +
        @" (?:Mobile )?Safari/537\.36(?: (?<edge>EdgA?)/" + Version + @")?\z");
    static readonly Regex WebKit = Rule(
        @"\AAppleWebKit/" + Version + @" \(KHTML, like Gecko\) (?<brand>Version|CriOS|FxiOS|EdgiOS)/" +
        Version + @" (?:Mobile/[A-Za-z0-9]+ )?Safari/" + Version + @"\z");
    static readonly Regex Gecko = Rule(@"\AGecko/" + Version + " Firefox/" + Version + @"\z");
    static readonly Regex Hint = Rule(
        @"\A""(?<brand>[^""\\]+)"" *; *v=""[0-9]+(?:\.[0-9]+)*""\z");
    // Chromium varies punctuation in its synthetic brand entry.
    static readonly Regex Padding = Rule(@"\ANot[^A-Za-z0-9]A[^A-Za-z0-9]Brand[);]?\z");

    public static BrowserAdmissionDecision Evaluate(IHeaderDictionary headers)
    {
        var values = headers.UserAgent;
        if (values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
            return new(BrowserFamily.Unknown, false, "missing-browser");
        if (values.Count != 1 || values[0]!.Length > 1024)
            return new(BrowserFamily.Unknown, false, "invalid-browser");

        var match = Envelope.Match(values[0]!);
        if (!match.Success) return new(BrowserFamily.Unknown, false, "unknown-browser");
        var platform = match.Groups["platform"].Value;
        var products = match.Groups["products"].Value;
        if (Embedded.IsMatch(platform) || products.Contains("Electron/", StringComparison.Ordinal) ||
            products.Contains("HeadlessChrome/", StringComparison.Ordinal))
            return new(BrowserFamily.Unknown, false, "unsupported-client");

        var family = Family(products);
        if (family == BrowserFamily.Unknown) return new(family, false, "unknown-browser");
        if (headers.TryGetValue("Sec-CH-UA", out var list) && !MatchesBrands(list.ToString(), family))
            return new(family, false, "inconsistent-brands");
        return new(family, true, "recognised");
    }

    static BrowserFamily Family(string products)
    {
        var blink = Blink.Match(products);
        if (blink.Success) return blink.Groups["edge"].Success ? BrowserFamily.Edge : BrowserFamily.Chrome;
        if (Gecko.IsMatch(products)) return BrowserFamily.Firefox;
        return WebKit.Match(products).Groups["brand"].Value switch
        {
            "Version" => BrowserFamily.Safari,
            "CriOS" => BrowserFamily.Chrome,
            "FxiOS" => BrowserFamily.Firefox,
            "EdgiOS" => BrowserFamily.Edge,
            _ => BrowserFamily.Unknown
        };
    }

    // Hints are optional. When sent, require an explicit matching product.
    // A shared engine or a padding brand alone cannot identify a browser.
    static bool MatchesBrands(string list, BrowserFamily family)
    {
        if (list.Length is 0 or > 1024) return false;
        bool found = false;
        foreach (var field in list.Split(','))
        {
            var hint = Hint.Match(field.Trim());
            if (!hint.Success) return false;
            var brand = hint.Groups["brand"].Value;
            if (Padding.IsMatch(brand)) continue;
            if (brand == "Chromium" && family is BrowserFamily.Edge or BrowserFamily.Chrome) continue;
            var claimed = brand switch
            {
                "Google Chrome" => BrowserFamily.Chrome,
                "Microsoft Edge" => BrowserFamily.Edge,
                "Firefox" => BrowserFamily.Firefox,
                "Safari" => BrowserFamily.Safari,
                _ => BrowserFamily.Unknown
            };
            if (found || claimed != family) return false;
            found = true;
        }
        return found;
    }

}
