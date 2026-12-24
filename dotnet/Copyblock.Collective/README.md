# Copyblock Collective publisher

The [Community Licence](../../LICENSE.md) allows private testing for authorised sites. Operating a public Collective update service requires separate written permission.

This operator preview distributes a single signed list of reviewed crawler names. Site owners can run the local product independently. The publisher is **off by default**. It accepts no reports, CAPTCHA responses or training data. There is no remote administration endpoint.

The proposed official service uses one operator-managed origin. Copies of the source can run independently. A client identifies the official release by the public key it trusts. Keep the release key under separate control from the machine serving updates. A public download can be copied by anyone who obtains it.

## Prepare a signing machine

Use the .NET 10 SDK. Run the commands below from the preview root in PowerShell. Pre-create private directories outside the repository, deployment tree and any web root. The example paths are placeholders. On Windows restrict the signing directory's permissions to the signing account before creating files. On Unix each new file starts with owner-only permissions.

The signing key is an unencrypted PKCS#8 PEM. Use encrypted offline storage and a protected offline backup. Never upload this key to the publishing server, a tunnel, a repository or an installation kit.

~~~powershell
dotnet run --project dotnet/Copyblock.Collective -- create-keys D:/offline/signing.pem D:/offline/public.pem
~~~

Run this once. Existing files are never overwritten. Distribute the public SPKI PEM to clients through an independently trusted installation channel. A replacement key requires an explicit client trust change.

## Review and sign a version

Use a new integer above 1 and above every previous version. Set an expiry in UTC ending in Z, no more than 30 days ahead. Review the source and possible false positives for each name. The example below creates an empty update for local staging. Avoid publishing an empty list accidentally as it withdraws previous additions.

~~~powershell
$expires = [DateTime]::UtcNow.AddDays(7).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
$body = @{ version = 2; expiresUtc = $expires; tokens = @() } | ConvertTo-Json -Compress
[IO.File]::WriteAllText("D:/offline/v2.json", $body, [Text.UTF8Encoding]::new($false))
dotnet run --project dotnet/Copyblock.Collective -- sign D:/offline/signing.pem D:/offline/v2.json D:/offline/v2.signed.json
~~~

Each release supplies the full set of additions to the built-in rules. Use up to 64 distinct names, each 2–48 characters, starting with an ASCII letter, containing only ASCII letters, digits and hyphens and ending in Bot or Crawler. The publisher signs the exact UTF-8 bytes with ECDSA P-256 and SHA-256 using fixed-width P1363 signatures. It verifies the envelope before writing a new file. The envelope is limited to 16 KiB.

## Turn on one origin

Transfer only the public PEM and signed envelope to a private, read-only release directory on the publishing VM. The serving account needs read access to these two files. Use an unprivileged service account. Prepare and patch the isolated VM separately. Running this project does not configure a VM, DNS, firewall or tunnel.

~~~powershell
$env:COPYBLOCK_PUBLISHER_ENABLED = 'true'
dotnet run --project dotnet/Copyblock.Collective -- --serve C:/publisher/public.pem C:/publisher/v2.signed.json
~~~

The only route is `GET http://127.0.0.1:7320/v1/detections`. Startup requires a valid signed envelope matching the pinned public key. The process serves that verified snapshot. It returns 503 after expiry. It does not watch files or accept uploads. A publisher restart with a newly signed version is required to change the response.

If an official tunnel is approved later, run its connector inside the same isolated VM. Route only the public detection endpoint to this listener. Keep the local visitor service on port 7319, desktop, file shares and administration separate. Restrict unexpected requests and caching at the public edge. Treat connection metadata and infrastructure logs separately from the contents of the feed.

## Withdraw or stop

To remove a bad addition, sign and serve a higher version without it. To remove all additions, publish a higher version containing an empty token array. Stopping the publisher alone cannot recall previously downloaded rules.

Stop the process, disable any service restart policy and remove the environment flag from the launch configuration. For the PowerShell example, press Ctrl+C and run `Remove-Item Env:COPYBLOCK_PUBLISHER_ENABLED`. Disable any separately configured tunnel route as well. The publisher can only start again when explicitly enabled.
