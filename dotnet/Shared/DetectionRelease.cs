using System.Security.Cryptography;
using System.Text.Json;

namespace Copyblock.Releases;

// Both the offline signer and each installed site enforce this same data-only format.
internal sealed record DetectionRelease(int Version, DateTimeOffset ExpiresUtc, string[] Tokens)
{
    internal const int MaxBytes = 16 * 1024;
    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 3, AllowDuplicateProperties = false };

    internal static DetectionRelease Verify(byte[] envelope, string publicKeyPem, bool allowExpired = false)
    {
        if (envelope.Length is 0 or > MaxBytes) throw new InvalidDataException();
        using var wrapper = JsonDocument.Parse(envelope, Options);
        var root = wrapper.RootElement;
        if (root.EnumerateObject().Count() != 2) throw new InvalidDataException();
        var bytes = root.GetProperty("payload").GetBytesFromBase64();
        var signature = root.GetProperty("signature").GetBytesFromBase64();
        using var key = ECDsa.Create();
        var pem = publicKeyPem.Trim();
        var fields = PemEncoding.Find(pem);
        if (pem[fields.Label] != "PUBLIC KEY" || fields.Location.GetOffsetAndLength(pem.Length) != (0, pem.Length))
            throw new InvalidDataException();
        key.ImportFromPem(pem);
        if (key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value ||
            !key.VerifyData(bytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new CryptographicException();

        using var payload = JsonDocument.Parse(bytes, Options);
        var data = payload.RootElement;
        var version = data.GetProperty("version").GetInt32();
        var expiry = data.GetProperty("expiresUtc");
        var names = data.GetProperty("tokens");
        var now = DateTimeOffset.UtcNow;
        if (data.EnumerateObject().Count() != 3 || version <= 1 || names.GetArrayLength() > 64 ||
            expiry.GetString()?.EndsWith('Z') != true || !expiry.TryGetDateTimeOffset(out var until) ||
            (!allowExpired && until <= now) || until > now.AddDays(30)) throw new InvalidDataException();
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in names.EnumerateArray())
        {
            var name = item.GetString();
            if (name is not { Length: >= 2 and <= 48 } || !char.IsAsciiLetter(name[0]) ||
                name.Any(ch => ch != '-' && !char.IsAsciiLetterOrDigit(ch)) ||
                !(name.EndsWith("Bot", StringComparison.OrdinalIgnoreCase) ||
                  name.EndsWith("Crawler", StringComparison.OrdinalIgnoreCase)) ||
                !tokens.Add(name)) throw new InvalidDataException();
        }
        return new DetectionRelease(version, until, tokens.ToArray());
    }
}
