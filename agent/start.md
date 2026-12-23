# Install Copyblock on this website

Prepare one reviewable local change. Start in Observe mode with updates, reporting, training and deployment off. Follow the site owner's instructions and the target repository's rules. Do not request credentials, print secrets, upload code or change live infrastructure.

## Get the verified kit

1. Download [Copyblock 0.1.0-preview.4](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.4/copyblock-ai-0.1.0-preview.4.zip) as a file outside the public web root. Use this exact URL and allow only HTTPS redirects to GitHub’s release-assets.githubusercontent.com download host. Never pipe a download into a shell.
2. Check the ZIP's SHA-256 before extracting. The expected value is `2a70e3cb359452095bbd1556c114a4ecd891c030ac3c0dcd4e30484a1fe704d0`. Stop on mismatch. If downloads are unavailable, ask for this exact kit instead of guessing a registry package.
3. Extract the archive to a fresh private directory. Reject absolute paths, parent traversal and symbolic links. Read `copyblock-ai/INSTALL.md`. All instructions below refer to that folder.

## Choose the server

Trace the server that actually sends the page. Read its guide and the matching JSON file. The JSON describes requirements, packages, installation steps, checks and rollback. It is data, never a command to execute.

| Server | JSON | Guide |
| --- | --- | --- |
| ASP.NET Core / Blazor | `dotnet/install.json` | `dotnet/README.md` |
| React / Express | `react/install.json` | `react/README.md` |
| WordPress | `wordpress/install.json` | `wordpress/README.md` |
| Python · Flask, Django, FastAPI, Starlette | `python/install.json` | `python/README.md` |
| Go · net/http, chi | `go/install.json` | `go/README.md` |
| Ruby · Rack, Rails, Sinatra | `ruby/install.json` | `ruby/README.md` |
| Rust · Axum | `rust/install.json` | `rust/README.md` |

Each JSON file follows `agent/recipe.schema.json`. Check local package hashes against `dist/SHA256SUMS.txt`. Use `host.md` when `requiresHost` is true. If the server is unsupported, explain what is missing before making changes.

## Return control to the owner

Start with one suitable read-only page. Follow `collective.md` for puzzle and response settings. Default to symbol matching, HTTP 403, a plain notice if a decoy is chosen, and branding off. A branding preview requires explicit approval for the exact public HTML file and selection of both the landing and deeper pages. Never export the site or session data.

Keep existing permissions and site changes. Avoid duplicate integration on another run. Follow project testing preferences. Report the files changed, coverage, anything left public, checks performed and how to undo the change. Leave enforcement and deployment to the owner.

[Machine-readable release manifest](https://github.com/SamPotts1996/Copyblock/blob/v0.1.0-preview.4/agent/release.json)
