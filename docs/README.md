# Copyblock documentation

[Linux downloads](../linux/README.md) · [npm](../README.md#npm) · [Start with a coding agent](../QUICKSTART.md) · [Try the demo](../README.md#try-the-demo) · [Choose a framework](#install-by-hand)

Copyblock checks requests before your server sends a page or file. Choose a visitor puzzle, decide what known crawlers receive and select the routes those choices apply to.

Read [why we built Copyblock](../README.md) and the [Community Licence](../LICENSE.md). Check the organisation exclusions before installing. For hosted coding assistants, use terms and settings that prevent training on submitted materials and reuse for other customers.

## Install with an agent

Attach the [AI kit](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-ai-0.1.0-preview.5.zip) to a coding agent with your website project open. Copy this instruction.

```text
Install Copyblock on this website using INSTALL.md in the attached Copyblock kit.
```

If your agent can open GitHub, skip the attachment.

```text
Install Copyblock on this website using https://raw.githubusercontent.com/SamPotts1996/Copyblock/v0.1.0-preview.5/agent/start.md
```

The agent should identify your server, choose the matching instructions and prepare a change to one page. It should leave the site in Observe mode and show you how to undo the change.

[Get the kit or build from source](../QUICKSTART.md) · [Read the instructions](../INSTALL.md) · [Inspect the JSON schema](../agent/recipe.schema.json)

## Install by hand

| Your site | Setup guide | Agent instructions |
| --- | --- | --- |
| ASP.NET Core or Blazor | [Configure middleware](../dotnet/README.md) | [dotnet/install.json](../dotnet/install.json) |
| React on Express | [Protect a page and its data](../react/README.md) | [react/install.json](../react/install.json) |
| WordPress | [Choose pages in Settings](../wordpress/README.md) | [wordpress/install.json](../wordpress/install.json) |
| Python | [Flask](../python/README.md#flask) · [Django](../python/README.md#django) · [FastAPI](../python/README.md#fastapi) · [Starlette](../python/README.md#starlette) | [python/install.json](../python/install.json) |
| Go | [net/http](../go/README.md#nethttp) · [chi](../go/README.md#chi) | [go/install.json](../go/install.json) |
| Ruby | [Rack](../ruby/README.md) · [Rails](../ruby/README.md#rails) · [Sinatra](../ruby/README.md#sinatra) | [ruby/install.json](../ruby/install.json) |
| Rust with Axum | [Wrap existing handlers](../rust/README.md) | [rust/install.json](../rust/install.json) |

ASP.NET Core runs both components inside the app. Every other integration needs [Copyblock Host](../host.md) on the same server. On Linux, [choose a build and start the service](../linux/README.md). A static site alone can’t make server-side decisions.

## What changes for visitors?

| Mode | What visitors see | What you see |
| --- | --- | --- |
| Observe | The page loads without a puzzle. | A local log of the decisions Copyblock would make. |
| Enforce | A new visitor solves a puzzle before the page opens. | A known crawler gets HTTP 403 by default. A decoy and approved brand introduction are optional. |

Observe still changes caching and allowed methods. When using the separate Host, selected requests can return 503 if it stops. [Check a phone, a direct file link and a warm cache before enforcing](../operations.md).

## Reference

- [Visitor puzzles](../dotnet/Copyblock.Captcha/README.md) covers eight choices, accessibility, retries and expiry.
- [Response settings and the Collective](../collective.md) covers decoy pages, a public brand introduction and optional signed updates.
- [Adapter interface](../protocol.md) defines the local request and response formats.
- [Publisher](../dotnet/Copyblock.Collective/README.md) covers operating a separate update service.

The official update service is off. No installation needs a publisher, a private signing key or a training opt-in.
