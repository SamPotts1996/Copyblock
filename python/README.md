# Copyblock for Python

Protect a portfolio page and its original files before your app returns them. Pick the server you run. The adapter uses Python’s standard library.

| Framework | Integration |
| --- | --- |
| [Flask](#flask) | Wrap `app.wsgi_app` |
| [Django](#django) | Wrap the WSGI or ASGI deployment entry point |
| [FastAPI](#fastapi) | Wrap the application exported to Uvicorn |
| [Starlette](#starlette) | Wrap the ASGI application |

## Before you start

1. Use Python 3.10 or later. For ASGI, use an asyncio server such as Uvicorn. Serve the site over HTTPS at the domain root.
2. Follow the [Copyblock Host guide](../host.md). Extract `dist/copyblock-host-0.1.0-preview.4.zip` on the same machine and network namespace. The Host needs the ASP.NET Core 10 Runtime. Set the same private `COPYBLOCK_KEY` in both processes and start the Host in **Observe**.
3. Copy `copyblock.py` from the Python adapter ZIP into the application’s import path, outside directories served to visitors. From a source checkout use `python/copyblock.py`. No pip package is required.
4. In one of the examples below, replace `https://studio.example` with your public HTTPS origin, without a trailing slash. Change the protected paths to match your existing routes.

Requests to selected paths can return 503 if the Host is offline, even in Observe. Leave the adapter disabled until the Host is available.

## Flask

In your application factory, wrap Flask’s WSGI application immediately before returning the Flask instance. This keeps the usual Flask CLI and extension setup.

```python
from copyblock import CopyblockWSGI

app.wsgi_app = CopyblockWSGI(
    app.wsgi_app,
    origin="https://studio.example",
    pages=["/portfolio"],
    assets=["/originals"],
)
```

[Flask request lifecycle](https://flask.palletsprojects.com/en/stable/lifecycle/)

## Django

Use the entry point your deployment actually runs. In `wsgi.py`, place this after Django creates `application`.

```python
from copyblock import CopyblockWSGI

application = CopyblockWSGI(
    application,
    origin="https://studio.example",
    pages=["/portfolio/"],
    assets=["/media/originals/"],
)
```

If your server runs `asgi.py`, use `CopyblockASGI` in both places in the snippet, after `get_asgi_application()`. Keep `ALLOWED_HOSTS` and your existing permissions. A front-end server that serves `/media/` itself skips Python. Route the protected prefix through the wrapped app or enforce access at the file server.

[Django WSGI deployment](https://docs.djangoproject.com/en/5.2/howto/deployment/wsgi/)

## FastAPI

Keep the existing FastAPI instance and route decorators. Add this at the end of your entry module after registering the handlers.

```python
from copyblock import CopyblockASGI

application = CopyblockASGI(
    app,
    origin="https://studio.example",
    pages=["/portfolio"],
    assets=["/api/portfolio", "/originals"],
)
```

If the file is `main.py`, point your ASGI server at `main:application`. Starting `main:app` would skip the wrapper. The page displays the visitor puzzle first. Data endpoints in `assets` never receive an HTML puzzle.

[FastAPI middleware](https://fastapi.tiangolo.com/advanced/middleware/)

## Starlette

Wrap the existing Starlette app after setting up routes and mounts. Keep the same entry point if your server already starts `app`.

```python
from copyblock import CopyblockASGI

app = CopyblockASGI(
    app,
    origin="https://studio.example",
    pages=["/portfolio"],
    assets=["/downloads"],
)
```

The wrapper passes lifespan events and WebSockets through. Keep access controls on any WebSocket that carries project data.

## Choose the scope

| Option | Behaviour |
| --- | --- |
| `origin` | One public HTTPS origin. Include a nonstandard port when needed. Selected requests must arrive with the expected Host and HTTPS scheme. |
| `pages` | One or more literal, case-sensitive paths. A trailing slash is optional. Add aliases explicitly. Selecting `/` covers only the homepage. |
| `assets` | Optional list of dedicated path prefixes. Each covers the exact path and its descendants. Avoid shared or writable paths. |

Reserve `POST /_copyblock/check` at the domain root. The form requires a matching Origin and Content-Length. Selected pages and assets accept GET and HEAD only. Leave login, checkout and shared form routes outside the selection.

Configure trusted proxy handling before Copyblock so it receives the public scheme and host. Keep shared caches, redirects and static file handlers from serving a protected response first. Use a single canonical path for each route. The local Host receives the requested path and query, so keep sensitive data out of URLs.

Choose [puzzles, decoys and branding](../collective.md) on the Host. For a branding preview, explicitly select both the landing page and each deeper page in `pages`. Protected files belong in `assets`. Paths outside the selection still use your normal application.

## Try it locally

| Request | Observe | Enforce in a fresh browser |
| --- | --- | --- |
| `/portfolio` | Existing page, with a decision logged by the Host | Complete the puzzle to reach the original page |
| An existing protected file | Existing file | HTTP 403 before passing |
| An unrelated contact page | Normal response | Normal response |

Use a separate fresh session for the direct file check. Keep authentication and permissions on private content. [Rollout and recovery](../operations.md) covers mobile browsers, caches and failure responses.

## Roll back

Restart the Host in Observe to suspend puzzles. To remove the route and caching changes, undo the wrapper, restore the original server entry point and restart the Python workers. Remove the module and stop the dedicated Host once nothing uses it.
