using Copyblock.Releases;
using Microsoft.Extensions.Logging;

namespace Copyblock.AspNetCore;

// Observe and Enforce share the same version. A release cannot select routes or turn on enforcement.
internal sealed class CollectiveUpdates : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly ILogger _log;
    private volatile DetectionRelease? _latest;

    public CollectiveUpdates(ILogger log)
    {
        _log = log;
        if (Environment.GetEnvironmentVariable("COPYBLOCK_COLLECTIVE") != "true") return;
        var keyFile = Environment.GetEnvironmentVariable("COPYBLOCK_COLLECTIVE_PUBLIC_KEY");
        var cache = Environment.GetEnvironmentVariable("COPYBLOCK_COLLECTIVE_CACHE");
        if (string.IsNullOrEmpty(keyFile) || string.IsNullOrEmpty(cache) ||
            !Path.IsPathFullyQualified(keyFile) || !Path.IsPathFullyQualified(cache) ||
            string.Equals(Path.GetFullPath(keyFile), Path.GetFullPath(cache), StringComparison.OrdinalIgnoreCase) ||
            !Directory.Exists(Path.GetDirectoryName(cache)))
        {
            log.LogWarning("Collective inactive. Configure separate absolute public key and cache paths. Using built-in version 1.");
            return;
        }
        try
        {
            var key = System.Text.Encoding.ASCII.GetString(ReadBounded(keyFile));
            using var verifier = System.Security.Cryptography.ECDsa.Create();
            if (!key.Trim().StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
                throw new InvalidDataException();
            verifier.ImportFromPem(key);
            // Retain the highest verified version across restarts, even after its rules expire.
            if (File.Exists(cache)) _latest = DetectionRelease.Verify(ReadBounded(cache), key, allowExpired: true);
            var token = _stop.Token;
            _ = Task.Run(() => RefreshAsync(key, cache, token), token);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.LogWarning("Collective inactive. Check the pinned public key and signed cache. Using built-in version 1.");
        }
    }

    private static byte[] ReadBounded(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length is <= 0 or > DetectionRelease.MaxBytes) throw new InvalidDataException();
        var data = new byte[(int)file.Length];
        file.ReadExactly(data);
        return data;
    }

    internal DetectionRelease? Current
    {
        get
        {
            var snapshot = _latest;
            return snapshot != null && snapshot.ExpiresUtc > DateTimeOffset.UtcNow ? snapshot : null;
        }
    }

    private async Task RefreshAsync(string publicKey, string cache, CancellationToken cancellation)
    {
        var url = Environment.GetEnvironmentVariable("COPYBLOCK_COLLECTIVE_LOCAL") == "true"
            ? "http://127.0.0.1:7320/v1/detections"
            : "https://collective.copyblock.co.uk/v1/detections";
        using var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false, ActivityHeadersPropagator = null
        }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = DetectionRelease.MaxBytes };
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(60 + Random.Shared.Next(11)));
        try
        {
            do
            {
                try
                {
                    using var reply = await client.GetAsync(url, cancellation);
                    if (reply.StatusCode != System.Net.HttpStatusCode.OK) throw new InvalidDataException();
                    var bytes = await reply.Content.ReadAsByteArrayAsync(cancellation);
                    var release = DetectionRelease.Verify(bytes, publicKey);
                    var prior = _latest?.Version ?? 1;
                    if (release.Version < prior) throw new InvalidDataException();
                    if (release.Version == prior) continue;

                    var temporary = cache + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            await file.WriteAsync(bytes, cancellation);
                        File.Move(temporary, cache, overwrite: true);
                    }
                    finally { File.Delete(temporary); }
                    _latest = release;
                    _log.LogInformation("Collective installed detection version {Version} until {Expiry}.", release.Version, release.ExpiresUtc);
                }
                catch (Exception ex) when (!cancellation.IsCancellationRequested && ex is not OutOfMemoryException)
                {
                    _log.LogWarning("No verified update. Active detection version {Version}.", Current?.Version ?? 1);
                }
            } while (await timer.WaitForNextTickAsync(cancellation));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }
}
