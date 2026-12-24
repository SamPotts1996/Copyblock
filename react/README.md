# Copyblock for React on Express

Protect a React page and its API with one visitor puzzle. Express handles the check before React loads.

Use this adapter on the server. The local [Copyblock Host](https://github.com/SamPotts1996/Copyblock/blob/main/host.md) handles detection, puzzles and reading sessions. The adapter passes the request to that service and translates its decision into an Express response.

## Requirements

- Node 22+, Express 5 and an existing React + Vite project for this example
- HTTPS at the domain root
- One Copyblock Host per site, running beside Node on the same machine

**Static hosting alone won't work.** Keep protected content out of public JavaScript, HTML, source maps and Vite's `public/` folder.

## 1. Start the local service

For the [self-contained Linux Host](../linux/README.md), follow the Linux guide, give Node the same private `COPYBLOCK_KEY` and continue to step 2. Keep the key out of the client build and all `VITE_*` variables.

For the portable ZIP, follow these steps.

1. Install the ASP.NET Core 10 Runtime and extract `dist/copyblock-host-0.1.0-preview.5.zip`.
2. Set the same `COPYBLOCK_KEY` in Node and Copyblock Host through your secret manager. Use 64 random hexadecimal characters. Keep it out of the client build and all `VITE_*` variables.
3. From the extracted host folder, start in **Observe**. The page loads while Copyblock logs its decisions.

```sh
dotnet Copyblock.Host.dll --mode Observe
```

## 2. Protect the page and API

Install Express 5 and the [Preview 5 adapter](https://www.npmjs.com/package/@copyblock/react/v/0.1.0-preview.5) in your Node project. Include the version so npm selects the preview.

```sh
npm install express@5 @copyblock/react@0.1.0-preview.5
```

For a local installation, [download the adapter](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-react-0.1.0-preview.5.tgz) to your project root and run the following.

```sh
npm install express@5 ./copyblock-react-0.1.0-preview.5.tgz
```

For TypeScript, also install `@types/express@5` as a development dependency.

Create `server.mjs` beside `package.json`. Register the check before body parsers. Place protected routes before any cache, static middleware or catch-all handler.

```js
import express from "express";
import { join } from "node:path";
import { createCopyblock } from "@copyblock/react";

const app = express();
const gate = createCopyblock();
const dist = join(import.meta.dirname, "dist");

app.post("/_copyblock/check", gate.check);
app.all("/portfolio", gate.page, (_req, res) => {
    res.sendFile(join(dist, "index.html"));
});
app.all("/api/portfolio", gate.asset, (_req, res) => {
    res.json({ title: "Coastal identity project" });
});
app.use("/assets", express.static(join(dist, "assets")));
app.get("/", (_req, res) => res.send('<a href="/portfolio">Open portfolio</a>'));
app.listen(3000, "127.0.0.1");
```

## 3. Load the data in React

Use this example in `src/App.jsx`. Enter through a normal page link so the browser requests the document. A client-side route change can skip that request.

```jsx
import { useEffect, useState } from "react";

export default function App() {
    const [title, setTitle] = useState(null);
    useEffect(() => {
        const controller = new AbortController();
        fetch("/api/portfolio", { signal: controller.signal })
            .then(response => {
                if (!response.ok) throw new Error();
                return response.json();
            })
            .then(data => setTitle(data.title))
            .catch(() => { if (!controller.signal.aborted) setTitle(false); });
        return () => controller.abort();
    }, []);
    if (title === false) return <a href="/portfolio">Reopen the portfolio</a>;
    return <h1>{title ?? "Loading…"}</h1>;
}
```

```sh
npm run build
node server.mjs
```

The [Vite build](https://vite.dev/guide/static-deploy.html) goes in `dist` by default. Express serves only the public assets folder directly.

- Route your HTTPS site to `127.0.0.1:3000`. Keep the Copyblock port `7319` private.
- Allow only your public hostname. Forward the original `Host`, `Origin`, path, cookies and browser headers unchanged. A supplied form origin must match the HTTPS site.
- Bypass shared caches for the selected routes and form. Purge old copies.

## 4. Try the check

Open the site and follow **Open portfolio**. In Observe, you should see **Coastal identity project** straight away.

Choose [visitor puzzles and crawler responses](https://github.com/SamPotts1996/Copyblock/blob/main/collective.md) in the Copyblock Host environment. Defaults are symbol matching and HTTP 403. To share an approved brand introduction, attach `gate.page` separately to the landing page and each deeper protected page. Use `gate.asset` for protected data.

Restart Copyblock Host with `--mode Enforce`. In a fresh browser session, solve the puzzle to see the title. In a second fresh session, opening `/api/portfolio` directly should return 403. Also try a phone, a deep link and keyboard navigation.

## Route reference

| Handler | Where to use it |
| --- | --- |
| `gate.page` | GET and HEAD requests for a page that can display a check |
| `gate.asset` | GET and HEAD requests for protected files or data |
| `gate.check` | POST to exactly `/_copyblock/check` with the original form body |

[Express 5](https://expressjs.com/en/5x/api.html) routes registered with `app.all` also send unsupported methods through the guard, which returns 405. Protect every alias and alternate delivery route. Keep independent authentication for private data.

The adapter sends the path and query, browser declarations, fetch site, reading cookie and submitted answer to the local service. Keep secrets out of URLs.

## Recovery

- **Check repeats** — Verify HTTPS, the browser's first-party cookies, the shared key and the absence of an upstream cache. A service restart can end the reading session.
- **Form returns 400** — Register the exact POST route before `express.urlencoded()` or any code that consumes the body.
- **Protected route returns 503** — Check the local service, key and port. The adapter withholds content if the service is unavailable.
- **Rollback** — Return to `Observe` to stop challenges while the host is running. To remove the dependency completely, remove the check route, gate middleware, initialisation and import, restart Node, then stop the host. Keep your site's normal access rules in place.
