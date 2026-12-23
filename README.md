<h1 align="center"><img src="docs/mark.svg" width="46" alt=""> <a href="https://copyblock.co.uk/">Copyblock</a></h1>

<p align="center"><strong>Block known AI crawlers before your server sends them your work.</strong></p>

<p align="center">
  <a href="#choose-your-stack">Find your stack</a> ·
  <a href="#install-with-ai">Install with AI</a> ·
  <a href="https://github.com/SamPotts1996/Copyblock/releases/tag/v0.1.0-preview.4">Downloads</a> ·
  <a href="#try-the-demo">Try the demo</a> ·
  <a href="docs/README.md">All docs</a>
</p>

Pick a page and the files it uses. In Enforce mode, visitors solve a short puzzle and known crawlers get **403 Forbidden** by default.

Choose from [eight puzzles and five standard decoy pages](collective.md). You can also give AI assistants an approved introduction to your brand while serving a decoy on deeper protected pages.

## Choose your stack

Pick the server that delivers your pages. Each guide covers setup, what visitors see and how to undo the change.

| Server | Jump to a guide | Agent recipe |
| --- | --- | --- |
| **.NET** | [ASP.NET Core and Blazor](dotnet/README.md) | [JSON](dotnet/install.json) |
| **Node.js** | [Express and React](react/README.md) | [JSON](react/install.json) |
| **PHP** | [WordPress plugin](wordpress/README.md) | [JSON](wordpress/install.json) |
| **Python** | [Flask](python/README.md#flask) · [Django](python/README.md#django) · [FastAPI](python/README.md#fastapi) · [Starlette](python/README.md#starlette) | [JSON](python/install.json) |
| **Go** | [net/http](go/README.md#nethttp) · [chi](go/README.md#chi) | [JSON](go/install.json) |
| **Ruby** | [Rails](ruby/README.md#rails) · [Sinatra](ruby/README.md#sinatra) · [Rack](ruby/README.md) | [JSON](ruby/install.json) |
| **Rust** | [Axum](rust/README.md) | [JSON](rust/install.json) |

**Hosting.** ASP.NET Core runs the check in your app. The six other integrations call [Copyblock Host](host.md) on the same server, which requires the ASP.NET Core 10 runtime. Static hosting alone cannot run Copyblock.

[Download the full preview](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.4/copyblock-preview-0.1.0-preview.4.zip) for the packages, offline installer and interactive guides. Extract it, then open `docs/index.html` to try the puzzles and decoys. The GitHub source checkout contains the build scripts. [Build from source](QUICKSTART.md#build-from-source).

## Install with AI

Paste this into a coding agent with access to your website project.

```text
Install Copyblock on this website using https://raw.githubusercontent.com/SamPotts1996/Copyblock/v0.1.0-preview.4/agent/start.md
```

Your agent picks the matching integration and starts in **Observe**. You can see what would be blocked before you turn on the CAPTCHA. The agent leaves deployment to you.

If the agent can’t open GitHub, attach the [AI kit](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.4/copyblock-ai-0.1.0-preview.4.zip) and ask it to follow `INSTALL.md`.

[Read the instructions](INSTALL.md) · [Inspect the release manifest](agent/release.json) · [View the JSON format](agent/recipe.schema.json)

## Try the demo

With the .NET 10 SDK and a [trusted local HTTPS certificate](dotnet/README.md), run the sample from this folder.

```sh
dotnet run --project dotnet/Sample -- --urls https://localhost:7291 --mode Enforce
```

Open [the portfolio](https://localhost:7291/portfolio) and match the symbol to see the artwork. Open [the image directly](https://localhost:7291/originals/tide.svg) in a fresh session. You should get a 403.

## Before going live

- **Check other routes.** A public API, cache or asset URL can still serve the same work. [Test your rollout](operations.md).
- **Keep private files behind sign-in.** A crawler can disguise itself or solve a puzzle. Anyone who sees a page can save it.
- **Choose whether to get updates.** The [Copyblock Collective](collective.md) is off by default. Its planned rule updates require no visitor reports or website code.

**Developer preview.** Try your integration on staging before enabling enforcement on a live site.
