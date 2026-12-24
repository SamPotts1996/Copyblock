# Run Copyblock Host

Use this service for Express, WordPress, Python, Go, Ruby and Rust. ASP.NET Core applications run the same code in their process. Your web application sends a small request to a local process before delivering the selected content. Visitors connect only to your website.

**Linux users** can follow the [Linux Host guide](linux/README.md) for self-contained x64 and ARM64 builds, Alpine and optional systemd setup. Those archives include the runtime. The commands below cover the portable ZIP and development builds.

## Check your hosting

Use an isolated server or container with both processes in the same network namespace. This preview binds only to `127.0.0.1:7319`. Run one service for one site per namespace. Two independent sites cannot share the port or the session store. Keep this port private and never forward internet traffic to it. Use HTTPS on your website at the domain root.

Install the [ASP.NET Core 10 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for your operating system. Extract `dist/copyblock-host-0.1.0-preview.5.zip` to a private directory outside the web root. This is a portable, framework-dependent server. A PHP-only host, static hosting or an isolated serverless function cannot run this configuration.

## Give both processes a key

Generate a new random 32-byte key for each installation. The value consists of 64 hexadecimal characters. Put it in a secret manager and inject the same `COPYBLOCK_KEY` into the site process and the host. Keep it out of source control, browser code, logs, public folders and command-line arguments.

For a temporary local session, use one of the following commands. Only child processes started from that shell inherit its variables. Opening a second shell and generating another key will cause requests to fail.

```powershell
$env:COPYBLOCK_KEY = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

```sh
export COPYBLOCK_KEY="$(openssl rand -hex 32)"
```

## Start in Observe

From the extracted host folder, run the first command. The second is an alternative when running from the source tree with the .NET 10 SDK.

```sh
dotnet Copyblock.Host.dll --mode Observe
```

```sh
dotnet run --project dotnet/Copyblock.Host -- --mode Observe
```

Run the service under an unprivileged account with your OS process manager. Start it before enabling the adapter, configure restart on failure and monitor availability. Capture console logs with a short retention period. No external dashboard is required.

Open a selected page. Expect a local log entry giving a route type, browser family and hypothetical action. **Observe still needs a working service.** The adapter can return 503 if a decision is unavailable, even when checks are off. Selected routes also bypass shared caching and have method restrictions.

## Switch to Enforce

Choose the visitor puzzle and crawler response in the **Copyblock Host environment**. Defaults are `COPYBLOCK_PUZZLE=Symbols` and `COPYBLOCK_RESPONSE=Forbidden`. For a plain notice, set `COPYBLOCK_RESPONSE=Decoy` and keep `COPYBLOCK_DECOY=Notice`.

For a public introduction, also set `COPYBLOCK_BRAND_PATH` and `COPYBLOCK_BRAND_FILE`. Select the landing and deeper pages in your adapter. The Host reads the approved file once at startup and must have permission to read it. [See the full settings table and branding example](collective.md) in the kit. Leave the Collective off while the official feed is pending.

After checking the [rollout guide](operations.md), stop the Observe process. Start the same executable with the same key and the new mode.

```sh
dotnet Copyblock.Host.dll --mode Enforce
```

An ordinary new browser gets a short form. One correct answer grants access to selected pages and assets for the remainder of the reading session. A separate public contact page stays accessible. A service restart clears all passes. Keep one instance running and avoid restarting it on every request.

## Resolve connection problems

| Symptom | What to do |
| --- | --- |
| Address in use | Check for an existing instance. Give unrelated sites separate isolated environments. |
| 503 from selected pages | Check both processes are running on the same loopback interface. Check the exact key, including letter case, and restart both after changing it. |
| Check repeats | Confirm public HTTPS, one consistent hostname, first-party cookies, no proxy cache and one stable host process. |
| Server cannot run background jobs | Leave the adapter disabled. This preview has no remote fallback. |

To rotate the key, disable the adapter, replace both secrets, restart both processes and re-enable the selected routes. For complete removal follow the adapter's rollback steps before stopping the service.
