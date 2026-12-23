using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Copyblock.Releases;

try
{
    switch (args)
    {
        case ["create-keys", var secretPath, var publicPath]:
            CreateKeys(secretPath, publicPath);
            break;
        case ["sign", var secret, var reviewed, var output]:
            Sign(secret, reviewed, output);
            break;
        case ["--serve", var publicKey, var envelope]:
            if (Environment.GetEnvironmentVariable("COPYBLOCK_PUBLISHER_ENABLED") != "true")
            {
                Console.Error.WriteLine("Publisher disabled. Set COPYBLOCK_PUBLISHER_ENABLED=true to serve a reviewed release.");
                return 2;
            }
            await Serve(publicKey, envelope);
            break;
        default:
            Console.Error.WriteLine("""
                create-keys <private.pem> <public.pem>
                sign <private.pem> <release.json> <envelope.json>
                --serve <public.pem> <envelope.json>
                """);
            return 2;
    }
    return 0;
}
catch (Exception error)
{
    // Avoid echoing key material, release contents or host paths.
    Console.Error.WriteLine($"Publisher stopped ({error.GetType().Name}). Check permissions, keys, release format, expiry and port.");
    return 1;
}

static string PrivatePath(string path)
{
    var full = Path.GetFullPath(path);
    if (full.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase)
        || full.Split(Path.DirectorySeparatorChar).Contains("wwwroot", StringComparer.OrdinalIgnoreCase))
        throw new InvalidOperationException("Keep the signing key outside application and web folders.");
    return full;
}

static void WriteNew(string path, byte[] bytes)
{
    var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
    if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    using var file = new FileStream(path, options);
    file.Write(bytes);
    file.Flush(flushToDisk: true);
}

static byte[] ReadBounded(string path)
{
    using var file = File.OpenRead(path);
    var size = file.Length;
    if (size is <= 0 or > 16384) throw new InvalidDataException();
    var bytes = new byte[(int)size];
    file.ReadExactly(bytes);
    if (file.ReadByte() != -1) throw new InvalidDataException();
    return bytes;
}

static string ReadPem(string path, string label)
{
    var bytes = ReadBounded(path);
    try
    {
        var text = Encoding.ASCII.GetString(bytes).Trim();
        var fields = PemEncoding.Find(text);
        if (text[fields.Label] != label || fields.Location.GetOffsetAndLength(text.Length) != (0, text.Length))
            throw new InvalidDataException();
        return text;
    }
    finally { CryptographicOperations.ZeroMemory(bytes); }
}

static void CreateKeys(string privatePath, string publicPath)
{
    privatePath = PrivatePath(privatePath);
    publicPath = Path.GetFullPath(publicPath);
    if (string.Equals(privatePath, publicPath, StringComparison.OrdinalIgnoreCase)
        || File.Exists(privatePath) || File.Exists(publicPath)
        || !Directory.Exists(Path.GetDirectoryName(publicPath))) throw new IOException();
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var secret = Encoding.ASCII.GetBytes(key.ExportPkcs8PrivateKeyPem());
    try { WriteNew(privatePath, secret); }
    finally { CryptographicOperations.ZeroMemory(secret); }
    WriteNew(publicPath, Encoding.ASCII.GetBytes(key.ExportSubjectPublicKeyInfoPem()));
    Console.WriteLine("Key pair created. Keep the private key on the offline signing machine.");
}

static void Sign(string privatePath, string reviewedPath, string outputPath)
{
    using var key = ECDsa.Create();
    key.ImportFromPem(ReadPem(PrivatePath(privatePath), "PRIVATE KEY"));
    if (key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
        throw new CryptographicException();
    var bytes = ReadBounded(reviewedPath);
    var signed = key.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    var envelope = JsonSerializer.SerializeToUtf8Bytes(new
    {
        payload = Convert.ToBase64String(bytes),
        signature = Convert.ToBase64String(signed)
    });
    var release = DetectionRelease.Verify(envelope, key.ExportSubjectPublicKeyInfoPem());
    WriteNew(outputPath, envelope);
    Console.WriteLine($"Signed detection version {release.Version}. No service was started.");
}

static async Task Serve(string publicPath, string releasePath)
{
    // Keep exactly the verified bytes in memory. Only an operator restart switches versions.
    var envelope = ReadBounded(releasePath);
    var release = DetectionRelease.Verify(envelope, ReadPem(publicPath, "PUBLIC KEY"));
    var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
    builder.Host.UseConsoleLifetime();
    builder.Services.AddRoutingCore();
    builder.WebHost.UseKestrelCore().ConfigureKestrel(server =>
    {
        server.AddServerHeader = false;
        server.Listen(IPAddress.Loopback, 7320);
        server.Limits.MaxRequestBodySize = 0;
        server.Limits.MaxConcurrentConnections = 128;
    });
    var app = builder.Build();
    app.Run(async context =>
    {
        var request = context.Request;
        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        if (request.Method != "GET" || request.Path.Value != "/v1/detections" || request.QueryString.HasValue)
        {
            response.StatusCode = 404;
            return;
        }
        if (DateTimeOffset.UtcNow >= release.ExpiresUtc)
        {
            response.StatusCode = 503;
            return;
        }
        response.ContentType = "application/json";
        response.ContentLength = envelope.Length;
        await response.Body.WriteAsync(envelope, context.RequestAborted);
    });
    Console.WriteLine($"Serving detection version {release.Version} on loopback port 7320 until {release.ExpiresUtc:O}.");
    await app.RunAsync();
}
