using System.Security.Cryptography;
using System.Text;

namespace Copyblock.Captcha;

public static class CheckPage
{
    public const string Action = "/_copyblock/check";
    public const string Cookie = "__Host-cb-reading";
    public static readonly string Policy = "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; " +
        "form-action 'self'; style-src 'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css))) + "'";

    private static readonly string[] Names = ["Horseshoe", "Heart", "Star"];
    private static readonly string[] Marks =
    [
        """<path fill="none" stroke="currentColor" stroke-width="7" stroke-linecap="round" d="M12 9C-5 53 53 53 36 9M9 8l6 2m18 0 6-2"/>""",
        """<path d="M24 42C17 36 4 25 4 16 4 5 18 1 24 11 30 1 44 5 44 16 44 25 31 36 24 42Z"/>""",
        """<path d="m24 2 6.5 14 15.5 2-11.4 11 2.9 15L24 36.5 10.5 44l3-15L2 18l15.5-2Z"/>"""
    ];

    internal static (string Label, string Path) Symbol(int index) => (Names[index], Marks[index]);

    internal static string Render(Puzzle puzzle, string nonce, bool retry)
    {
        var reminder = retry ? "<p role=\"alert\">One attempt left.</p>" : "";
        var buttons = string.Concat(Enumerable.Range(0, 3).Select(i =>
            $"""<button name="mark" value="{i}" aria-label="{puzzle.ChoiceLabels[i]}" type="submit">{puzzle.ChoicesHtml[i]}</button>"""));
        return Shell("One quick <em>check.</em>", $"""
            {reminder}<p id="instructions">{puzzle.Instruction}</p>
            <div class="target">{puzzle.TargetHtml}</div>
            <form method="post" action="{Action}" aria-labelledby="instructions">
            <input type="hidden" name="nonce" value="{nonce}">{buttons}</form>
            """);
    }

    public static string Closed => Shell("Take a <em>break.</em>", "<p>Both attempts have been used. Come back in 20 minutes to try again.</p>");
    public static string Stale => Shell("Check <em>expired.</em>", "<p>Go back and reload the page to try again. Allow first-party cookies for this site.</p>");

    private static string Shell(string title, string body) => $"""
        <!doctype html><html lang="en-GB"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex,nofollow"><title>Visitor check</title>
        <style>{Css}</style></head><body><main>
        <header>Copyblock <span>Visitor check</span></header>
        <h1>{title}</h1>{body}</main></body></html>
        """;

    // Keep the stylesheet on one line for a stable CSP hash across operating systems.
    private const string Css =
        "*{box-sizing:border-box}body{margin:0;background:#fff8e9;color:#191819;font:17px/1.5 system-ui,sans-serif;display:grid;place-items:center;min-height:100svh;padding:20px}" +
        "main{width:min(100%,28rem);text-align:center;padding:1rem 0 2rem}header{display:flex;justify-content:space-between;align-items:baseline;border-bottom:2px solid;padding-bottom:.75rem;font-weight:850;letter-spacing:-.04em}" +
        "span{font:700 .75rem ui-monospace,monospace;letter-spacing:.08em;text-transform:uppercase}h1{font:700 clamp(2.4rem,9vw,3.8rem)/1 Georgia,serif;letter-spacing:-.065em;margin:2.4rem 0 .75rem}em,.target{color:#bd1323}p{margin:0 auto;max-width:34ch}" +
        "svg{display:block;width:100%;height:auto}p[role=alert]{font-weight:700;color:#bd1323}.target{width:5.25rem;margin:1.6rem auto}form{display:flex;justify-content:center;gap:clamp(10px,3vw,20px)}" +
        "button{cursor:pointer;touch-action:manipulation;appearance:none;-webkit-appearance:none;width:min(24%,5.5rem);aspect-ratio:1;padding:3%;color:inherit;border:2px solid;border-radius:14px;background:#fff;box-shadow:3px 4px #191819}" +
        "button:focus-visible{outline:3px solid #bd1323;outline-offset:6px}@media(hover:hover){button:hover{background:#191819;border-color:#191819;color:#fff}}button:active{box-shadow:none;transform:translate(2px,3px)}";
}
