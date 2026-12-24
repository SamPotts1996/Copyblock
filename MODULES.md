# Copyblock modules

Choose the row that matches where your website handles a request. All seven integrations use the same base. No account or Collective connection is required.

| What you want to do | Start with | What it uses |
| --- | --- | --- |
| Run the Host on Linux | [Direct downloads](linux/README.md) or [npm helper](linux/npm/README.md) | x64 and ARM64 for glibc or musl, with optional systemd setup |
| Add a puzzle to your own server flow | [Copyblock.Captcha](dotnet/Copyblock.Captcha/README.md) | Standalone .NET 10 library with eight puzzles |
| Build a custom server adapter | [Copyblock.Engine](dotnet/Copyblock.Engine/README.md) | Captcha, request classification, reading sessions, branding and decoys |
| Protect a Blazor or ASP.NET Core site | [Copyblock.AspNetCore](dotnet/README.md) | Engine in the web process |
| Protect a React site served by Express | [@copyblock/react](react/README.md) | Express middleware and the local [Host](host.md) |
| Use a different web server | [Python](python/README.md), [Go](go/README.md), [Ruby](ruby/README.md), [Rust](rust/README.md) or [WordPress](wordpress/README.md) | The same Host over the local [protocol](protocol.md) |

The Host runs the engine on the same machine as your web server. The [Linux builds](linux/README.md) include the ASP.NET Core 10 runtime. The portable ZIP uses a separately installed runtime. The optional [Collective publisher](dotnet/Copyblock.Collective/README.md) is separate from all installations. The [Community Licence](LICENSE.md) excludes the WordPress plugin itself.

## Build locally

Open [Copyblock.slnx](dotnet/Copyblock.slnx) in Visual Studio to work on the .NET components. To prepare the base packages in one step, use the .NET 10 SDK, Node 22+ with npm and Python 3.10+ from this repository's root.

```sh
python build.py --packages
```

The output folder is `dist/0.1.0-preview.5/dist/`. The command only builds local files. For published packages, see the [npm commands](README.md#npm) and [NuGet packages](https://www.nuget.org/packages/Copyblock.AspNetCore/0.1.0-preview.5).

- **NuGet** — Point a private feed at the output. Reference just `Copyblock.AspNetCore` for a web project. Keep the matching Engine and Captcha packages in the feed for dependency resolution. For puzzles alone, install only `Copyblock.Captcha`.
- **npm** — From your Express project, run `npm install /path/to/copyblock-react-0.1.0-preview.5.tgz`. Start the matching Host separately. The server entry point remains `createCopyblock()`.
- **Host** — Extract `copyblock-host-0.1.0-preview.5.zip` outside the public web folder. Follow [Host setup](host.md) for the shared key and startup command.

For all adapters, the offline installer, source and documentation, follow [Build from source](QUICKSTART.md#build-from-source). The local build has its own versioned directory. Use one matching version for the Host, adapter and installation kit.

## Where to make a change

| Responsibility | Source |
| --- | --- |
| Challenge presentation, answer state and retry limits | `dotnet/Copyblock.Captcha/` |
| Request classification and browser compatibility | `Copyblock.Engine/CrawlerDetection.cs` and `BrowserAdmission.cs` |
| Observe and Enforce decisions | `Copyblock.Engine/VisitorGate.cs` |
| Reading passes and expiry | `Copyblock.Engine/ReadingSessions.cs` |
| Branding, rejection and replacement pages | `Copyblock.Engine/DetectionResponse.cs` and `DecoyTemplates.cs` |
| Optional signed rule refresh | `Copyblock.Engine/CollectiveUpdates.cs` |
| Mapping decisions to HTTP headers, cookies and bodies | `dotnet/Shared/HttpDecision.cs` |
| Express request parsing, Host communication and replies | `react/lib/request.js`, `host.js` and `response.js` |

Keep site-specific routes and credentials in the consuming application. One installation starts in Observe and uses its own in-memory sessions. Moving to Enforce remains an explicit site-owner choice.
