using System.Text;
using Copyblock.Captcha;

namespace Copyblock.AspNetCore;

public enum DetectionResponse { Forbidden, Decoy }

// One immutable response policy per app. Only an owner-selected static file can become a brand page.
internal sealed class ResponseChoice
{
    private readonly Decision? _decoy;
    private readonly Decision? _brand;
    private readonly string? _brandPath;
    internal PuzzleKind Puzzle { get; }

    internal static T Read<T>(string key, T fallback) where T : struct, Enum
    {
        var value = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrEmpty(value)) return fallback;
        if (Enum.GetNames<T>().Contains(value, StringComparer.Ordinal)) return Enum.Parse<T>(value);
        throw new ArgumentException($"Choose one of {string.Join(", ", Enum.GetNames<T>())} for {key}.");
    }

    internal ResponseChoice(CopyblockOptions options, Func<Microsoft.AspNetCore.Http.PathString, string?>? match = null)
    {
        if (!Enum.IsDefined(options.Puzzle) || !Enum.IsDefined(options.Decoy) || !Enum.IsDefined(options.OnDetection))
            throw new ArgumentException("Unknown Copyblock puzzle, decoy or crawler response.");
        Puzzle = options.Puzzle;
        if (options.OnDetection == DetectionResponse.Decoy)
            _decoy = new(200, DecoyTemplates.Render(options.Decoy), Policy: DecoyTemplates.Policy);

        var path = options.BrandPath;
        var file = options.BrandFile;
        if (string.IsNullOrEmpty(path) && string.IsNullOrEmpty(file)) return;
        if (_decoy == null || string.IsNullOrEmpty(path) || string.IsNullOrEmpty(file))
            throw new ArgumentException("Branding needs Decoy mode, COPYBLOCK_BRAND_PATH and COPYBLOCK_BRAND_FILE.");
        if (path.Length > 2048 || path[0] != '/' || path.Contains("//") ||
            path.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '-' or '_')) ||
            path.Split('/').Any(part => part is "." or "..") ||
            path.StartsWith("/_copyblock", StringComparison.OrdinalIgnoreCase) ||
            (match != null && match(path) != "page"))
            throw new ArgumentException("Choose one protected page path for branding, such as / or /about.");
        _brandPath = path.TrimEnd('/');
        if (!Path.IsPathFullyQualified(file) || !file.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use an absolute path to a public, standalone .html branding file.");
        using var stream = File.OpenRead(file);
        if (stream.Length is < 1 or > 98304)
            throw new InvalidDataException("The public brand page must fit in 96 KiB.");
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        var html = new UTF8Encoding(false, true).GetString(data);
        if (string.IsNullOrWhiteSpace(html) || html.Contains('\0'))
            throw new InvalidDataException("Provide a non-empty UTF-8 branding page.");
        _brand = new(200, html, Policy: "sandbox; default-src 'none'; base-uri 'none'; frame-ancestors 'none'; " +
            "form-action 'none'; img-src data:; style-src 'unsafe-inline'");
    }

    // No per-crawler history. Going straight to a different protected page always gets the decoy.
    internal Decision? ForPage(string target, out string outcome)
    {
        var branding = _brand != null && target.Split('?', 2)[0].TrimEnd('/').Equals(_brandPath, StringComparison.Ordinal);
        outcome = branding ? "would-show-brand" : "would-decoy";
        return branding ? _brand : _decoy;
    }
}
