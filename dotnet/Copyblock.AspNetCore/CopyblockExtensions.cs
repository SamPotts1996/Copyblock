using Copyblock.Captcha;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Copyblock.AspNetCore;

public sealed class CopyblockOptions
{
    private readonly HashSet<PathString> _pages = [];
    private readonly HashSet<PathString> _assets = [];
    public CopyblockMode Mode { get; set; } = CopyblockMode.Observe;
    public DetectionResponse OnDetection { get; set; } = ResponseChoice.Read("COPYBLOCK_RESPONSE", DetectionResponse.Forbidden);
    public PuzzleKind Puzzle { get; set; } = ResponseChoice.Read("COPYBLOCK_PUZZLE", PuzzleKind.Symbols);
    public DecoyTemplate Decoy { get; set; } = ResponseChoice.Read("COPYBLOCK_DECOY", DecoyTemplate.Notice);
    public string? BrandPath { get; set; } = Environment.GetEnvironmentVariable("COPYBLOCK_BRAND_PATH");
    public string? BrandFile { get; set; } = Environment.GetEnvironmentVariable("COPYBLOCK_BRAND_FILE");

    public void Page(string path) => _pages.Add(Validate(path));
    public void Assets(string prefix) => _assets.Add(prefix == "/" ?
        throw new ArgumentException("Choose a specific asset folder.") : Validate(prefix));

    private static PathString Validate(string value)
    {
        if (string.IsNullOrEmpty(value) || value[0] != '/' || value.Contains("//", StringComparison.Ordinal)
            || value.IndexOfAny(['?', '#', '\\', '%', '*']) >= 0 || value.Split('/').Any(p => p is "." or "..")
            || value.StartsWith("/_copyblock", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use a literal site path outside /_copyblock.");
        return value == "/" ? new("/") : new(value.TrimEnd('/'));
    }

    internal Func<PathString, string?> MatchRoutes()
    {
        var pages = _pages.ToHashSet();
        var assets = _assets.ToArray();
        if (!Enum.IsDefined(Mode) || pages.Count == 0 || pages.Any(p => assets.Any(a => p.StartsWithSegments(a))))
            throw new InvalidOperationException("Choose a mode and at least one page outside protected assets.");
        return path =>
        {
            var clean = path.Value?.TrimEnd('/');
            var normalized = new PathString(string.IsNullOrEmpty(clean) ? "/" : clean);
            if (normalized == CheckPage.Action) return "check";
            if (pages.Contains(normalized)) return "page";
            return assets.Any(a => normalized.StartsWithSegments(a)) ? "asset" : null;
        };
    }
}

public static class CopyblockExtensions
{
    public static IApplicationBuilder UseCopyblock(this IApplicationBuilder app, Action<CopyblockOptions> configure)
    {
        var settings = new CopyblockOptions();
        configure(settings);
        var match = settings.MatchRoutes();
        var mode = settings.Mode;
        var logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("Copyblock");
        var gate = new VisitorGate(mode, logger, new ResponseChoice(settings, match));
        app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(gate.Dispose);
        return app.Use(next => async context =>
        {
            var request = context.Request;
            var kind = match(request.Path);
            if (kind == null)
            {
                await next(context);
                return;
            }
            var response = context.Response;
            response.OnStarting(() =>
            {
                Decision.PreventCaching(response);
                return Task.CompletedTask;
            });
            if (request.PathBase.HasValue || (mode == CopyblockMode.Enforce && !request.IsHttps))
            {
                response.StatusCode = 503;
                return;
            }
            var check = kind == "check";
            if (check ? !HttpMethods.IsPost(request.Method) : !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)))
            {
                response.Headers.Allow = check ? "POST" : "GET, HEAD";
                response.StatusCode = 405;
                return;
            }
            var nonce = "";
            var mark = "";
            if (check)
            {
                if (request.Headers.TryGetValue("Origin", out var origin) &&
                    !string.Equals(origin.ToString(), $"https://{request.Host.ToUriComponent()}", StringComparison.OrdinalIgnoreCase))
                {
                    response.StatusCode = 403;
                    return;
                }
                if (request.QueryString.HasValue || request.ContentLength is not (> 0 and <= 512)
                    || !string.Equals(request.ContentType?.Split(';', 2)[0].Trim(), "application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
                {
                    response.StatusCode = 400;
                    return;
                }
                try
                {
                    var form = await request.ReadFormAsync(new FormOptions { KeyLengthLimit = 8, ValueLengthLimit = 32, ValueCountLimit = 2 }, context.RequestAborted);
                    if (form.Count != 2 || form["nonce"].Count != 1 || form["mark"].Count != 1)
                    {
                        response.StatusCode = 400;
                        return;
                    }
                    nonce = form["nonce"].ToString();
                    mark = form["mark"].ToString();
                }
                catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
                {
                    response.StatusCode = 400;
                    return;
                }
            }
            var input = new VisitRequest(request.Method, kind, request.Path.ToUriComponent() + request.QueryString.ToUriComponent(),
                request.Headers.UserAgent.ToString(), request.Headers["Sec-CH-UA"].ToString(),
                request.Cookies[CheckPage.Cookie] ?? "", nonce, mark, request.Headers["Sec-Fetch-Site"].ToString());
            var decision = gate.Decide(input);
            if (decision.Status == StatusCodes.Status204NoContent) await next(context);
            else await decision.Send(response, HttpMethods.IsHead(request.Method));
        });
    }
}
