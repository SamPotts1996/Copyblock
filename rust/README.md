# Copyblock for Axum

Protect selected pages and files in a Rust app. Axum asks a local Copyblock service for a decision before it calls your existing handlers.

## Requirements

- Stable Rust via [rustup](https://rust-lang.org/tools/install/), Axum 0.8 and Tokio. On Windows, install the C++ build tools when prompted and reopen your terminal.
- The [Linux Host](../linux/README.md) with its bundled runtime, the portable ZIP with ASP.NET Core 10 Runtime, or the .NET 10 SDK to run the host from source.
- One host per site. Both processes must share the same private loopback address, `127.0.0.1:7319`.

## 1. Start Copyblock Host

For Linux archives, follow the [Linux startup instructions](../linux/README.md), give the Rust app the same private `COPYBLOCK_KEY` and continue to step 2.

Give both processes the same private `COPYBLOCK_KEY` through your secret manager. Use 32 random bytes encoded as 64 hexadecimal characters. Use a different key for each site.

For a temporary PowerShell 7 session, generate the key once and pass the same environment to both processes.

```powershell
$env:COPYBLOCK_KEY = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

Extract `dist/copyblock-host-0.1.0-preview.5.zip` and run this from the extracted host folder.

```sh
dotnet Copyblock.Host.dll --mode Observe
```

If you have the full source tree, you can instead run `dotnet run --project dotnet/Copyblock.Host -- --mode Observe` from its root.

## 2. Run the portfolio example

Keep the host running. Open the `rust/` source folder or extract `dist/copyblock-axum-0.1.0-preview.5.zip`. Run the example from the crate folder containing `Cargo.toml`.

```sh
cargo run --example portfolio
```

Open [the studio](http://127.0.0.1:3030/) and select **View portfolio**. In **Observe**, both pages load immediately. Only the portfolio asks Copyblock for a decision.

## 3. Try the check

Put a trusted HTTPS reverse proxy in front of `127.0.0.1:3030` at the site root. Forward the original path, query, browser headers and cookies.

Choose [visitor puzzles and crawler responses](../collective.md) in the Copyblock Host environment. Defaults are symbol matching and HTTP 403. For an approved brand introduction, include the landing and deeper pages in the router passed to `gate.protect`.

Restart the host with `--mode Enforce`. Open the HTTPS address in a fresh browser session. Solving the puzzle should return you to the portfolio. Try a phone, keyboard navigation and a direct link before adding more routes.

## Add it to your app

Add a local dependency under `[dependencies]` in your application's `Cargo.toml`. Adjust the relative path to this crate.

```toml
copyblock-axum = { path = "../open-source/rust" }
```

Build a nonempty router of page handlers, then call `protect` once at the root. Use `assets` on a separate nonempty router for files or data that should never receive a visitor puzzle. Leave health checks and public pages outside both groups.

```rust,no_run
use axum::{routing::get, Router};
use copyblock_axum::Copyblock;

fn routes() -> Result<Router, Box<dyn std::error::Error>> {
    let gate = Copyblock::from_env()?;
    let pages = Router::new().route("/work", get(|| async { "Portfolio" }));
    let files = Router::new().route("/work/data", get(|| async { "Portfolio data" }));
    Ok(Router::new()
        .route("/health", get(|| async { "ok" }))
        .merge(gate.protect(pages))
        .merge(gate.assets(files)))
}
```

[Axum route middleware](https://docs.rs/axum/latest/axum/middleware/fn.from_fn_with_state.html) protects GET and HEAD on routes already registered in the supplied routers. Fallbacks, routes added later and other methods keep their usual behaviour.

Reserve `POST /_copyblock/check` for the form. If your app's form token checks interfere, limit any exemption to this endpoint.

## Operational limits

- The host receives the local path and query, method, route kind, three browser headers, the reading cookie and, for the check, the two answer fields. Keep secrets out of URLs. The adapter never sends the application session or authorisation header.
- Keep normal access controls on private files. Anyone who can view content can copy it. A check adds friction and can inconvenience genuine visitors. Use your web server's request limits for public traffic.
- Exclude these routes from shared caches and purge existing copies. Also protect any other server that serves the same bytes. Set up a separate host per site. This preview uses a fixed loopback port.

## Troubleshooting

| Symptom | First action |
| --- | --- |
| Startup fails | Check the installed toolchains and the key format. |
| Selected pages return 503 | Check the host process and matching keys. A missing, invalid or late decision stops the request even in Observe. The timeout is two seconds. |
| The check repeats | Verify HTTPS, cookies, the root form endpoint, shared cache exclusions and that all requests reach the same service instance. |
| A file remains visible | Look for a fallback, a public file alias or a cache serving the file before Axum. |

## Roll back

Return the running host to Observe to stop challenging visitors. For complete removal replace `gate.protect(pages)` and `gate.assets(files)` with `pages` and `files`, remove the gate constructor and redeploy the app before shutting down the host. Restore caching only where the response is meant to be public.
