# Roll out a visitor check

Choose a public reading page where a short interruption is acceptable. Leave support, accessibility information, login and checkout reachable. This preview applies friction to automated reads. Keep account and file permissions in your application.

## Before you switch modes

1. Make a list of every route serving the same content. Include alternate slugs, direct files, JSON, feeds, exports, previews and any other asset host. Put protected material behind the guarded handler.
2. Reserve `POST /_copyblock/check` at the root of the site. Serve it on the same HTTPS host. Preserve the original path, query, cookies and browser headers through trusted proxies. Set valid public hostnames at the web server.
3. Bypass page, proxy, CDN and service-worker caches for all selected routes and the form. Purge old copies. Set traffic limits at the public web server, especially on the form and new page visits. The local session cap is a memory bound and cannot prevent request floods.
4. Start in **Observe** on staging. This logs what would happen to a new request without issuing a reading pass. Valid reads continue. Method, URL and availability checks still apply. Expect more origin traffic when caching is disabled.
5. Choose your [puzzle and crawler response](collective.md). Start with one page or, for a branding preview, the approved landing and a deeper protected page. Switch staging to **Enforce**. Expect a change to search visibility. A browser declaration can be wrong, and this version has no automatic search-engine exemption.

## What to try on staging

| Visit | Expected behaviour in Enforce |
| --- | --- |
| Open a selected URL on a real phone, including an in-app browser | A recognised browser or a compatible mobile declaration gets a check. Missing navigation hints alone never trigger a decoy. Try touch, zoom and screen-reader labels. |
| Use Tab and Enter to solve the selected puzzle | The original page opens at the saved local path and query. The form itself works with scripts off. |
| Choose a wrong answer | A new puzzle appears. A second miss closes that session. A public help path must remain available. |
| Open a direct protected asset before visiting a page | 403 with no HTML puzzle. After a successful check the same file should load. WordPress uploads need separate controls. |
| Request an unselected page | Existing behaviour continues. |
| Open a previously visited page in a different fresh browser | No previous visitor's content or cookie is served from cache. |
| Use a recognised crawler declaration | Expect 403 by default or the selected decoy. A missing hint or incorrect answer alone cannot trigger the decoy. |
| With the brand preview on, request a deeper protected page first as a recognised crawler | The decoy appears immediately. Only the chosen landing path serves the approved file. Review the entire HTML source for private details. |
| Stop the local host on staging | The external adapters should return 503 on selected reads. Restore it before continuing. |

Compare actual server responses and visitor completion. Record false challenges, page load time and unavailable requests separately. Use the table as a checklist for your own measurements.

## What the middleware remembers

The first form starts a server-side reading session. An opaque `__Host-cb-reading` cookie is Secure, HttpOnly, SameSite=Lax and restricted to this host with path `/`. Its fixed lifetime is 20 minutes. One match opens all selected routes within that installation. The latest checked page sets the return destination if more than one tab is pending.

The server keeps up to 4,096 in-memory sessions, each with the browser family, return path and query, challenge state and decision. Avoid sensitive data in URLs. A restart or eviction can prompt another check. A new session can try again. Multiple replicas and shared sessions are outside this preview.

No visitor reports go to Copyblock. The optional [Collective](collective.md) retrieves signed updates separately. Local web servers, logs and proxies have independent privacy settings. Do not record the secret, cookies, answer or return query.

## Read the response

| Code | Meaning |
| --- | --- |
| 200 | A check, approved brand introduction, decoy or ordinary page. Compare the body with your expected content. |
| 303 | Return to the saved page after a correct answer or the first miss. |
| 400 or 405 | Invalid submission, unsupported URL or wrong method. Check form routing and request parsers. |
| 403 | Withheld asset, unsupported client or rejected form context. |
| 409 | Expired or stale form. Reload the page with cookies enabled. |
| 429 | Closed challenge or full session store. Back off and review traffic controls. |
| 503 | Decision unavailable or the host configuration needs attention. |

## Undo the change

Switch to Observe to stop challenges. To restore original behaviour, remove the adapter from selected routes or deactivate the WordPress plugin, then stop the local host. Restore your previous cache policy only for content intended to be public. Purge stale challenge responses.
