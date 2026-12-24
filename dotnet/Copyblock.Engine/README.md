# Copyblock.Engine

Build a server adapter around the same decision logic used by Copyblock.AspNetCore and Copyblock.Host. This package targets .NET 10 and uses the ASP.NET Core shared runtime for logging and the bounded session cache. It depends on Copyblock.Captcha.

If your site already serves requests through ASP.NET Core, use the Copyblock.AspNetCore package. It handles routing, HTTPS checks, forms, cookies and response headers.

## Using the engine

Create one gate for a site at startup and dispose it at shutdown. The example assumes a server-provided `ILogger` and an adapter that has already selected the route. The gate snapshots the options at construction.

```csharp
using Copyblock.AspNetCore;
using Copyblock.Engine;

var settings = new VisitorOptions { Mode = CopyblockMode.Observe };
var gate = new VisitorGate(settings, logger, path => path == "/portfolio");
```

The optional predicate validates the configured branding page at startup. Your adapter must select the pages and assets to protect on each request.

Pass a `VisitRequest` to `gate.Decide`. A status of 204 means continue to the original handler. For every other status, send the decision and stop. Preserve the response policy, cookies, redirects, cache controls and HEAD behaviour. See the [adapter protocol](https://github.com/SamPotts1996/Copyblock/blob/main/protocol.md) and the bundled `dotnet/Shared/HttpDecision.cs` implementation.

Each gate has its own short-lived sessions. Use one process per site. A CAPTCHA pass never replaces authentication. Optional signed rule updates stay off unless configured. The engine does not open a listener.

The public option enums keep the `Copyblock.AspNetCore` namespace for compatibility. They ship in this package, so a custom adapter does not need the middleware package.
