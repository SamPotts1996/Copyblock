# Eight visitor puzzles

Visitors choose one of three buttons. The default puzzle asks them to match a horseshoe, heart or star. The form uses labelled SVGs and works without JavaScript. A retry changes the position of the correct answer and replaces the single-use form value. The second miss ends the challenge.

| `PuzzleKind` | Task |
| --- | --- |
| `Symbols` | Match the symbol. |
| `Count` | Count the stars. |
| `Sum` | Add two numbers. |
| `Sequence` | Find the next number. |
| `OddOneOut` | Choose the symbol that appears once. |
| `Direction` | Choose the arrow pointing the same way as the plane. |
| `Largest` | Pick the largest shape. |
| `Mirror` | Flip the shape from left to right. |

## Use the integrated version

For a website, install the middleware for your platform. It owns the cookie, submission endpoint, session lifetime and redirect. Choose `options.Puzzle` in ASP.NET Core or set `COPYBLOCK_PUZZLE` in Copyblock Host. The standalone package renders the form and checks a submitted answer. It has no network connection or persistent storage.

## Embed the component in a server

For a custom .NET 10 integration, register the local folder containing `Copyblock.Captcha.0.1.0-preview.5.nupkg` as a NuGet package source. Install `Copyblock.Captcha` at version `0.1.0-preview.5`. Keep the challenge instance in the visitor's short-lived server session between requests.

```csharp
using Copyblock.Captcha;

var challenge = new SymbolChallenge(PuzzleKind.Mirror);
string html = challenge.Render();
// In the separate POST handler, retrieve the same challenge for this session.
Answer outcome = challenge.Submit(nonce, mark);
```

Use `new SymbolChallenge()` for the default symbol match. The host supplies `nonce` and `mark` from the submitted form. Use `CheckPage.Action` for the same-origin POST endpoint, `CheckPage.Policy` for the response Content-Security-Policy header and `text/html; charset=utf-8` for the response type. Disable shared caching. Validate the origin and request size before reading the two form fields.

| Result | Server action |
| --- | --- |
| `Answer.Passed` | Mark this reading session as approved and redirect to its saved local page. Discard the instance before rendering another challenge. |
| `Answer.Retry` | Render the same instance again to show the next puzzle. |
| `Answer.Closed` | Show `CheckPage.Closed`. Retain the closed state until the session expires. |
| `Answer.Stale` | Show `CheckPage.Stale` and allow the visitor to reload the original page. Never grant a pass here. |

## What visitors experience

The button labels and target name support non-visual use. These names are also machine-readable. A bot can read them, and random guesses can succeed. Two attempts are a usability choice. Keep the form away from account authentication and do not use it as proof of identity.

The default middleware uses a 20-minute session from the initial challenge. If you write your own integration, implement expiry, bounded storage, rate limits and a recovery route. Leave a public contact path for anyone who cannot complete the form.
