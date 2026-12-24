# Copyblock for WordPress

Choose which WordPress pages show a visitor puzzle before the theme loads. Activating the plugin leaves every page unchanged until you select one.

The [Copyblock Community Licence](https://github.com/SamPotts1996/Copyblock/blob/main/LICENSE.md) covers the separate Host. It grants no licence for the WordPress plugin itself.

## Can my host run it?

**Your host must let you run a background service.** A managed plan that only allows PHP plugins cannot run this preview.

- WordPress 6.4+ on a single site, with PHP 8.1+ and cURL
- HTTPS at the domain root, recognised by PHP even behind a trusted proxy
- Pretty permalinks, such as **Post name** for `https://example.org/work/`
- One Copyblock Host per site, reachable from PHP at `127.0.0.1:7319`. Both processes must share a network namespace. Keep that port private.

## 1. Start the local service

Back up your staging site. For the [Linux Host](../linux/README.md), use the Linux guide to start the service and change modes. Give PHP the same private `COPYBLOCK_KEY` as the Host. The systemd installer generates this key for you.

For the portable ZIP, generate a random 64-character hexadecimal `COPYBLOCK_KEY` with a secure generator such as `openssl rand -hex 32`. Give PHP and Copyblock Host the same key through their environment.

If PHP cannot read the environment, define `COPYBLOCK_KEY` in `wp-config.php` before WordPress loads. Keep the key out of source control, web pages and logs.

For the portable ZIP, install ASP.NET Core Runtime 10 and extract `dist/copyblock-host-0.1.0-preview.5.zip`. Run this from the extracted host folder.

```sh
dotnet Copyblock.Host.dll --mode Observe
```

With the .NET 10 SDK, you can instead run `dotnet run --project dotnet/Copyblock.Host -- --mode Observe` from the source root. Configure your process manager to restart the host after a reboot.

## 2. Install the plugin

1. In WordPress, open **Plugins**, then **Add New Plugin** and **Upload Plugin**.
2. Choose `dist/copyblock-wordpress-0.1.0.zip`. Select **Install Now**, then **Activate**. For manual installation, copy the `copyblock` folder into `wp-content/plugins/` and activate it.
3. Send `POST /_copyblock/check` to WordPress unchanged. Avoid redirects that add a trailing slash.
4. Bypass page and CDN caches for the form and every page you intend to select. Include aliases such as `/?page_id=42` and purge older copies.

## 3. Select one page

Open **Settings**, then **Copyblock**. Choose a published reading page with no form that posts to itself and select **Save Changes**. Leave contact, sign-in and checkout pages outside the selection.

Sign out. In **Observe**, both the selected page and a public page should load normally. Opening the selected page should produce a decision in the service logs.

**The settings screen cannot tell if the service is running.** If it stops, selected pages return 503 even in Observe.

## 4. Try the check

Choose [visitor puzzles and crawler responses](../collective.md) in the Copyblock Host environment. Defaults are symbol matching and HTTP 403. To show an approved brand introduction, select its published WordPress page and each deeper protected page in Settings. Use the exact landing permalink path for `COPYBLOCK_BRAND_PATH` and give the Host access to the approved HTML file outside the web root.

Restart the local service in **Enforce** using the [Linux guide](../linux/README.md) or `dotnet Copyblock.Host.dll --mode Enforce` for the portable ZIP. In a fresh session, solve the puzzle to return to your selected page. The contact page should still open directly. Try a phone, a keyboard and a second fresh browser before using this preview in production.

- The selection follows the WordPress page ID. Review cache exclusions after a slug change.
- Selected pages accept GET and HEAD. Other methods return 405. The form uses its own POST route.
- Search engines may lose access to selected pages.

## What travels to the service?

The plugin sends the method, local path and query, request type, browser declaration, optional client brands and fetch-site value, and the `__Host-cb-reading` cookie value if present. Form submissions include the challenge nonce and selected answer. Keep sensitive data out of URLs.

The plugin excludes WordPress login cookies, page content and visitor IP addresses. WordPress stores selected page IDs in its options table. The local service handles visitor sessions.

## Check other ways the page can be read

The plugin runs before the [front-end template loads](https://developer.wordpress.org/reference/hooks/template_redirect/). It only covers matching page requests that reach WordPress. A public copy can remain available elsewhere.

| Delivery path | Action before relying on the check |
| --- | --- |
| [REST pages](https://developer.wordpress.org/rest-api/reference/pages/) | Inspect the individual page and collection endpoints, including `?rest_route=` aliases. Apply a separate access policy to API consumers if needed. Keep editorial access working. |
| Search, feeds and blocks | Search for a distinctive sentence. Review RSS, excerpts, embeds and any theme or plugin that republishes the page. Remove or shorten public copies there. |
| Uploads and downloadable originals | Open the direct URL in a fresh session. Store private originals outside public uploads and require account authorisation when delivering them. |
| Page cache and CDN | Load a page after an approved visit from a different browser. A warm cache must never bypass the visitor check or replay someone else’s cookie. |

## Troubleshooting and removal

- **503 on a selected page**. Confirm PHP cURL is active, PHP and the host use the same key and PHP can reach the local process. A separate container has its own loopback address.
- **404 or a redirect after answering**. Check permalink rewrites and remove redirects, cache rules or security filters that intercept the exact POST path.
- **The check repeats**. Confirm the browser accepts the secure first-party cookie, the public host stays the same and the service is not restarting.
- **Immediate rollback**. Clear the selections and save, or deactivate Copyblock from **Plugins**. Do this before stopping the service. Purge caches again. Deactivation preserves selections. Deleting the plugin through WordPress removes its saved option. Remove the dedicated key and service separately.
