using System.Security.Cryptography;
using Copyblock.Captcha;
using Microsoft.Extensions.Caching.Memory;

namespace Copyblock.Engine;

// One bounded set of reading passes per installation, never shared across unrelated sites.
internal sealed class ReadingSessions : IDisposable
{
    private readonly MemoryCache _sessions = new(new MemoryCacheOptions { SizeLimit = 4096 });

    private sealed class Visit(BrowserFamily family, string destination, PuzzleKind puzzle)
    {
        internal BrowserFamily Family { get; } = family;
        internal string Destination { get; set; } = destination;
        internal SymbolChallenge Challenge { get; } = new(puzzle);
        internal bool Granted;
        internal bool Closed;
    }

    internal Decision Read(VisitRequest input, BrowserFamily family, PuzzleKind puzzle)
    {
        var check = input.Kind == "check";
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
        visit = new Visit(family, input.Target, puzzle);
        _sessions.Set(id, visit, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = VisitorGate.Lifetime });
        if (!_sessions.TryGetValue(id, out _)) return new(429, RetryAfter: 60);
        return new(200, visit.Challenge.Render(), Cookie: id);
    }

    public void Dispose() => _sessions.Dispose();
}
