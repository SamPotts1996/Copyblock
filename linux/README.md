# Copyblock Host for Linux

Run visitor checks on the same server as your website. The archive includes the .NET 10 runtime, the Copyblock engine and the CAPTCHA module. You still need the website adapter for Express, WordPress, Python, Go, Ruby or Rust. ASP.NET Core and Blazor Server can use the middleware directly.

## Choose your build

Run `uname -m` on the server. Choose x64 for `x86_64` or ARM64 for `aarch64`. Each link downloads a Preview 5 archive from GitHub.

| Linux distribution | Intel or AMD 64-bit | ARM64 |
| --- | --- | --- |
| Ubuntu, Debian, Fedora and other glibc systems | [Download x64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-x64.tar.gz) | [Download ARM64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-arm64.tar.gz) |
| Alpine and other musl systems | [Download musl x64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-musl-x64.tar.gz) | [Download musl ARM64](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-host-0.1.0-preview.5-linux-musl-arm64.tar.gz) |

Use a distribution supported by .NET 10. Minimal installations may need native libraries such as ICU and OpenSSL. See Microsoft's [Linux requirements](https://learn.microsoft.com/en-us/dotnet/core/install/linux), [Ubuntu dependencies](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu-install#dependencies) and [Alpine guidance](https://learn.microsoft.com/en-us/dotnet/core/install/linux-alpine).

## Download with npm

With Node.js 22 or later, the [npm helper](https://github.com/SamPotts1996/Copyblock/tree/main/linux/npm) picks the build for this server and verifies its SHA-256. Run it in a private directory outside the web root. To download for a different machine, append `--target` with `linux-x64`, `linux-arm64`, `linux-musl-x64` or `linux-musl-arm64`.

```sh
npx @copyblock/linux-host@0.1.0-preview.5 download
```

If your npm registry cannot find the preview, use the identical package on GitHub.

```sh
npm exec --package=https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-linux-host-0.1.0-preview.5.tgz -- copyblock-linux download
```

## Verify and extract

For a manual download, save [SHA256SUMS-linux.txt](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/SHA256SUMS-linux.txt) next to your chosen archive outside the web root. Replace the filename below with the archive you downloaded. The npm helper already performed this check.

```sh
archive=copyblock-host-0.1.0-preview.5-linux-x64.tar.gz
grep -F "  $archive" SHA256SUMS-linux.txt | sha256sum -c -
```

Once the selected file reports `OK` or the helper reports `Verified SHA-256`, extract it. This example uses Ubuntu on x64.

```sh
archive=copyblock-host-0.1.0-preview.5-linux-x64.tar.gz
tar -xzf "$archive"
cd "${archive%.tar.gz}"
```

## Start with systemd

The installer uses `flock` from util-linux. It installs the app in `/opt/copyblock-host/app`, creates a private `/etc/copyblock-host/host.env` with a random key and sets the initial mode to **Observe**. The service runs under an unprivileged systemd account. You control when it starts.

```sh
sudo sh ./install-systemd.sh
sudo systemctl daemon-reload
sudo systemctl enable --now copyblock-host
sudo systemctl status copyblock-host
```

Give the website process the **same** `COPYBLOCK_KEY` via its private server-side configuration. Keep the environment file readable only by root. If systemd also manages the website, its service can load the same file with `EnvironmentFile=/etc/copyblock-host/host.env` under `[Service]`. Reload systemd and restart the website process after changing its unit. Never put the key in the browser, command line or repository.

## Start without systemd

On Alpine or in a container, set a random 64-character hexadecimal `COPYBLOCK_KEY` in your process manager for both processes. Run the following as an unprivileged user from the extracted directory. Keep the entire `app` folder together.

```sh
./app/Copyblock.Host --mode Observe
```

For a temporary development session with OpenSSL installed, run `export COPYBLOCK_KEY="$(openssl rand -hex 32)"` once before launching both processes from the same shell. The executable takes its mode from `--mode`. The bundled systemd unit passes that argument from `COPYBLOCK_MODE`.

## Connect one page

1. Start the Host before enabling your adapter. It listens only on `127.0.0.1:7319`. Keep this port private. Run one site per network namespace. Separate containers must share the same loopback interface.
2. Follow your adapter guide to select one public page on an HTTPS site. Leave login, checkout and support outside the selected routes.
3. Visit that page. Observe records the decision without issuing a challenge. On systemd, read recent decisions with `sudo journalctl -u copyblock-host -n 20`. **Selected pages can return 503 even in Observe** if the service is unavailable or the keys differ.
4. Read `operations.md` before enabling protection. With systemd, use `sudoedit /etc/copyblock-host/host.env` to set `COPYBLOCK_MODE=Enforce`, then run `sudo systemctl restart copyblock-host`. For other process managers, replace `--mode Observe` with `--mode Enforce`.

Enforce defaults to the Symbols puzzle and a 403 for detected crawlers. Set `COPYBLOCK_RESPONSE=Decoy` for the plain notice. See `collective.md` for other settings. The Collective stays off by default.

## Update or roll back

The runtime ships with the archive. Refresh the archive to pick up runtime patches. Keep the previous archive for rollback. Run the installer from the replacement archive, then run `sudo systemctl daemon-reload` and `sudo systemctl restart copyblock-host`. The installer preserves the key and current mode. Restarting clears visitor passes.

To stop challenging visitors, switch back to Observe and restart. To take the service offline, disable the website adapter first, then run `sudo systemctl disable --now copyblock-host`.

## Build from source

From the root of the Copyblock source checkout, use Python 3.10+ and the .NET 10 SDK. The first build downloads the required runtime packs from NuGet.

```sh
python3 build.py --linux linux-x64
python3 build.py --linux
```

The first command builds one target. The second builds all four. Archives and `SHA256SUMS.txt` go to `dist/linux/<version>/`. Neither command installs a service or publishes a release.

To package the npm helper, run `python3 build.py --linux-npm` with npm installed. It uses the release hashes in `linux/npm/SHA256SUMS.txt`. When preparing a new release, update that file from the four final archives and match the version in `linux/npm/package.json` to the Host.
