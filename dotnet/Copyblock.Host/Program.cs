using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Copyblock.AspNetCore;
using Copyblock.Engine;

var key = Environment.GetEnvironmentVariable("COPYBLOCK_KEY");
if (key is not { Length: 64 } || !key.All(char.IsAsciiHexDigit))
    throw new InvalidOperationException("Set COPYBLOCK_KEY to a random 64-character hexadecimal secret.");
var bearer = Encoding.ASCII.GetBytes($"Bearer {key}");
var mode = args switch
{
    [] or ["--mode", "Observe"] => CopyblockMode.Observe,
    ["--mode", "Enforce"] => CopyblockMode.Enforce,
    _ => throw new ArgumentException("Usage: dotnet Copyblock.Host.dll --mode Observe|Enforce")
};

// No listening addresses, reverse-proxy headers or Kestrel endpoints from external configuration.
var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
builder.Host.UseConsoleLifetime();
builder.Services.AddRoutingCore();
builder.WebHost.UseKestrelCore().ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Listen(IPAddress.Loopback, 7319);
    server.Limits.MaxRequestBodySize = 32 * 1024;
    server.Limits.MaxConcurrentConnections = 256;
});
builder.Logging.AddSimpleConsole().AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
var app = builder.Build();
using var gate = new VisitorGate(new VisitorOptions { Mode = mode }, app.Logger);
app.Logger.LogInformation("Copyblock {Mode} on loopback port 7319", mode);
app.Run(async context =>
{
    var request = context.Request;
    var response = context.Response;
    HttpDecision.PreventCaching(response);
    if (!HttpMethods.IsPost(request.Method) || request.Path != "/v1/check" || request.QueryString.HasValue)
    {
        response.StatusCode = 404;
        return;
    }
    if (!CryptographicOperations.FixedTimeEquals(bearer, Encoding.UTF8.GetBytes(request.Headers.Authorization.ToString())))
    {
        response.StatusCode = 401;
        return;
    }
    if (!request.HasJsonContentType())
    {
        response.StatusCode = 415;
        return;
    }
    VisitRequest? visit;
    try
    {
        visit = await JsonSerializer.DeserializeAsync<VisitRequest>(request.Body, JsonSerializerOptions.Web, context.RequestAborted);
    }
    catch (JsonException)
    {
        response.StatusCode = 400;
        return;
    }
    if (visit == null)
    {
        response.StatusCode = 400;
        return;
    }
    await gate.Decide(visit).Send(response, visit.Method == "HEAD");
});
app.Run();
