using System.Security.Cryptography;

namespace Copyblock.Captcha;

public enum Answer { Stale, Retry, Closed, Passed }

// Keep one instance in a short-lived server session. A pass is never an account credential.
public sealed class SymbolChallenge
{
    private readonly Lock _sync = new();
    private readonly PuzzleKind _kind;
    private Puzzle _puzzle;
    private string _nonce = RandomNumberGenerator.GetHexString(32);
    private int _misses;
    private bool _used;

    public SymbolChallenge() : this(PuzzleKind.Symbols) { }

    public SymbolChallenge(PuzzleKind kind)
    {
        _kind = kind;
        _puzzle = Puzzle.Create(kind);
    }

    public Answer Submit(string nonce, string mark)
    {
        lock (_sync)
        {
            if (_used || nonce != _nonce || mark is not ("0" or "1" or "2")) return Answer.Stale;
            if (_misses >= 2) return Answer.Closed;
            _nonce = RandomNumberGenerator.GetHexString(32);
            if (mark[0] - '0' == _puzzle.AnswerIndex)
            {
                _used = true;
                return Answer.Passed;
            }
            if (++_misses == 2) return Answer.Closed;
            _puzzle = Puzzle.Create(_kind, _puzzle.AnswerIndex);
            return Answer.Retry;
        }
    }

    public string Render()
    {
        lock (_sync)
        {
            if (_used) throw new InvalidOperationException("The challenge has already been completed.");
            return _misses >= 2 ? CheckPage.Closed : CheckPage.Render(_puzzle, _nonce, _misses == 1);
        }
    }
}
