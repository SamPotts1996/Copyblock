# Copyblock for Go

Protect a portfolio handler and the files behind it with the same visitor check. The adapter uses Go’s [net/http](https://pkg.go.dev/net/http) standard library. It also works with [chi v5](https://pkg.go.dev/github.com/go-chi/chi/v5).

## Before you start

- Use Go 1.23 or later, one public HTTPS origin and a server that can run [Copyblock Host](../host.md) beside the app. The [Linux Host](../linux/README.md) includes the ASP.NET Core 10 runtime.
- Copy `copyblock.go` from the source folder or `dist/copyblock-go-0.1.0-preview.5.zip` into `internal/copyblock/` in your existing Go module. Keep the file outside the web root.
- Set the same private `COPYBLOCK_KEY` for the app and Host using the [Host setup guide](../host.md). Start the Host in **Observe** before enabling any handlers. A missing Host returns 503, including in Observe.

Use your own canonical HTTPS origin without a trailing slash. Include the port if the browser uses a non-default one. Keep authentication, rate limits and server request timeouts in place.

## net/http

Replace the example module path with the `module` line from your `go.mod` followed by `/internal/copyblock`. Register the wrappers in place of the original registrations.

```go
import (
    "net/http"
    "example.com/studio/internal/copyblock"
)

func routes(portfolio, originals, contact http.Handler) (http.Handler, error) {
    gate, err := copyblock.New("https://studio.example")
    if err != nil {
        return nil, err
    }
    mux := http.NewServeMux()
    mux.HandleFunc(copyblock.CheckPath, gate.Check)
    mux.Handle("/portfolio", gate.Page(portfolio))
    mux.Handle("/originals/", gate.Asset(originals))
    mux.Handle("/contact", contact)
    return mux, nil
}
```

Pass the returned handler to your HTTPS server. Use `http.HandlerFunc(myHandler)` to wrap a plain function. The routing is explicit.

| Registration | Behaviour in Enforce |
| --- | --- |
| `gate.Page` | A new browser sees a puzzle. Known crawlers receive the configured response. |
| `gate.Asset` | A selected file or API requires an approved reading session. |
| `gate.Check` | Only a small, same-origin POST to `/_copyblock/check` can submit an answer. |
| Unwrapped handler | Copyblock leaves the request alone. |

`/portfolio` is an exact path. If you also serve `/portfolio/`, register `/portfolio/{$}` with the same wrapper. The trailing slash on `/originals/` selects the subtree in ServeMux. A more specific handler can win over the subtree, so wrap those handlers too.

## chi

For an existing chi v5 router, use its handler registrations instead of the ServeMux block. Use the same gate and existing handlers.

```go
r.HandleFunc(copyblock.CheckPath, gate.Check)
r.Handle("/portfolio", gate.Page(portfolio))
r.Handle("/originals/*", gate.Asset(originals))
r.Handle("/contact", contact)
```

Register the check at the domain root, outside route groups that redirect or consume form bodies. Register all methods for each protected path so Copyblock can reject unsupported methods itself. Keep unrelated routes public as needed.

## HTTPS and caching

`copyblock.New` requires TLS on the Go request. If a trusted reverse proxy terminates HTTPS, use `copyblock.NewBehindProxy("https://studio.example")` **only on a private listener reachable exclusively by that proxy**. Require HTTPS at the proxy and preserve the public Host, Origin and request path. The adapter ignores forwarded host and protocol headers.

Keep protection ahead of response caches and static content. Exclude selected paths and the check endpoint from CDN caches. The Host receives the local path and query, so keep private information out of URLs. Do not put the Host port on a public listener.

## Choose a response

Configure the [puzzle, decoy and optional branding page](../collective.md) in the Host environment. To show a public brand introduction at `/`, register the root with `mux.Handle("/{$}", gate.Page(home))` in ServeMux or `r.Handle("/", gate.Page(home))` in chi. Keep the deeper pages wrapped too. Only use an explicitly approved static public HTML file for the introduction.

## Rollout and removal

In Observe, the selected page and its files should open normally. Check the Host log for both route types. In Enforce, a fresh visit should see a puzzle and a direct request for an original without a pass should get 403. The contact page should stay accessible. See [rollout and recovery](../operations.md).

To roll back, restore the original handlers, remove the check route and restart Go before stopping the dedicated Host. Remove the copied package if unused. Restore previous cache settings where appropriate.
