<h1 align="center"><img src="docs/mark.svg" width="46" alt=""> <a href="https://copyblock.co.uk/">Copyblock</a></h1>

<p align="center"><strong>Block known AI crawlers before your server sends them your work.</strong></p>

<p align="center">
  <strong><a href="#linux-downloads">Linux downloads</a></strong> ·
  <strong><a href="#npm">npm</a></strong> ·
  <a href="#choose-your-stack">Find your stack</a> ·
  <a href="#install-with-ai">Install with AI</a> ·
  <a href="https://github.com/SamPotts1996/Copyblock/releases/tag/v0.1.0-preview.5">All downloads</a> ·
  <a href="#try-the-demo">Try the demo</a> ·
  <a href="docs/README.md">All docs</a>
· <a href="LICENSE.md">Community Licence</a>
</p>

**If showing your work costs you the next job, eventually you stop showing it.**

A developer takes down a live demo. A designer puts a portfolio behind a password. The next person trying to learn how it was done finds a sign-in screen.

We want a web where people can still learn from each other. That’s why Copyblock lives on GitHub. You can read the code, adapt it for your site and use an AI assistant to install it. **The person who made the work should decide who gets to collect it and train on it.**

## Linux downloads

**Copyblock Host · Preview 5** runs alongside your web server. Each download includes the .NET runtime, the protection engine and an optional systemd installer.

| Linux distribution | Intel or AMD 64-bit | ARM64 |
| --- | --- | --- |
| Ubuntu, Debian, Fedora and other glibc systems | [Download x64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-x64.tar.gz) | [Download ARM64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-arm64.tar.gz) |
| Alpine and other musl systems | [Download musl x64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-musl-x64.tar.gz) | [Download musl ARM64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-musl-arm64.tar.gz) |

[Linux setup guide](linux/README.md) · [SHA-256 checksums](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/SHA256SUMS-linux.txt) · [Choose your website adapter](#choose-your-stack)

Run `uname -m` on the server. Choose x64 for `x86_64` or ARM64 for `aarch64`. With Node.js 22+, [let npm choose the build](#npm).

## npm

Use Node.js 22 or newer. **Keep the version in each command.** The packages are published under `preview`. The default `latest` tag still points to npm’s staging placeholder.

**Download the Linux Host.** Run this on the server in a private folder outside your website. [@copyblock/linux-host](https://www.npmjs.com/package/@copyblock/linux-host/v/0.1.0-preview.5) detects the processor and Linux variant, verifies the archive and leaves it ready for [installation](linux/README.md).

```sh
npx @copyblock/linux-host@0.1.0-preview.5 download
```

**Add Copyblock to Express 5.** Install [@copyblock/react](https://www.npmjs.com/package/@copyblock/react/v/0.1.0-preview.5) in your Node project, then follow the [Express and React guide](react/README.md) to connect a page to the Host.

```sh
npm install express@5 @copyblock/react@0.1.0-preview.5
```

Prefer GitHub downloads? Get the [Linux helper](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-linux-host-0.1.0-preview.5.tgz) or [Express adapter](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-react-0.1.0-preview.5.tgz) from the same release.

## How it works

**Building from source?** [Choose a module](MODULES.md) or run `python build.py --packages` for the local NuGet, npm and Host packages. [Review installation and runtime permissions](SECURITY.md) before you deploy.

Pick a page and the files it uses. In Enforce mode, visitors solve a short puzzle and known crawlers get **403 Forbidden** by default.

Choose from [eight puzzles and five standard decoy pages](collective.md). You can also give AI assistants an approved introduction to your brand while serving a decoy on deeper protected pages.

## Choose your stack

Pick the server that delivers your pages. Each guide covers setup, what visitors see and how to undo the change.

| Server | Jump to a guide | Agent recipe |
| --- | --- | --- |
| **.NET** | [ASP.NET Core and Blazor](dotnet/README.md) | [JSON](dotnet/install.json) |
| **Node.js** | [Express and React](react/README.md) · [npm](#npm) | [JSON](react/install.json) |
| **PHP** | [WordPress plugin](wordpress/README.md) | [JSON](wordpress/install.json) |
| **Python** | [Flask](python/README.md#flask) · [Django](python/README.md#django) · [FastAPI](python/README.md#fastapi) · [Starlette](python/README.md#starlette) | [JSON](python/install.json) |
| **Go** | [net/http](go/README.md#nethttp) · [chi](go/README.md#chi) | [JSON](go/install.json) |
| **Ruby** | [Rails](ruby/README.md#rails) · [Sinatra](ruby/README.md#sinatra) · [Rack](ruby/README.md) | [JSON](ruby/install.json) |
| **Rust** | [Axum](rust/README.md) | [JSON](rust/install.json) |

ASP.NET Core runs the check in your app. The six other integrations call [Copyblock Host](host.md) on the same server. Static hosting alone cannot run Copyblock.

[Download the full preview](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-preview-0.1.0-preview.5.zip) for the packages, offline installer and interactive guides. Extract it, then open `docs/index.html` to try the puzzles and decoys. The GitHub source checkout contains the build scripts. [Build from source](QUICKSTART.md#build-from-source).

## Install with AI

Use a local assistant or a hosted agent whose terms and settings prevent training on the material you share and reuse for other customers. [Check the licence](LICENSE.md) before sharing the kit.

Paste this into your agent with your website project open.

```text
Install Copyblock on this website using https://raw.githubusercontent.com/SamPotts1996/Copyblock/v0.1.0-preview.5/agent/start.md
```

Your agent picks the matching integration and starts in **Observe**. You can see what would be blocked before you turn on the CAPTCHA. The agent leaves deployment to you.

If the agent can’t open GitHub, attach the [AI kit](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-ai-0.1.0-preview.5.zip) and ask it to follow `INSTALL.md`.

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

## Community Licence

Copyblock is **source-available** under the [Copyblock Community Licence v1.0](LICENSE.md). Eligible site owners and developers can use and modify it for free, including for paying clients.

- **Model training.** We grant no permission to train models on Copyblock or turn it into training data.
- **Excluded organisations.** OpenAI, Anthropic, Alphabet (including Google and DeepMind), Meta (including Facebook and Instagram) and their controlled entities receive no licence for their own use. This covers contractors acting for them too.
- **Your tools.** You can still use those providers for hosting or coding assistance solely on your behalf under sections 2–4.
- **Redistribution.** Repackaging Copyblock for others, selling it as a standalone service or running a public Collective needs separate permission.

The terms also cover the first-party materials in **v0.1.0-preview.4** going forward, even if your download predates this file. The WordPress plugin is excluded from this grant. The separate Host is covered. Third-party licences, statutory rights and independent permissions under [GitHub’s terms](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service) still apply.
