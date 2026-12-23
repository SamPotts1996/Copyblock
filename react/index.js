import { request } from "node:http";
import onHeaders from "on-headers";

const checkPath = "/_copyblock/check";
const statuses = new Set([200, 303, 400, 403, 409, 429, 503]);
const forwarded = ["retry-after", "content-type", "content-security-policy", "x-robots-tag"];

function privateResponse(res) {
    res.setHeader("Cache-Control", "private, no-store");
    res.setHeader("CDN-Cache-Control", "no-store");
}

function localTarget(value) {
    return typeof value === "string" && /^\/(?!\/|%2f|%5c)/i.test(value)
        && !/[\\\x00-\x20\x7f#]/.test(value);
}

function sameSiteForm({ origin, host }) {
    if (origin === undefined) return true;
    if (!host || /[\s\\/?#@,]/.test(host)) return false;
    try {
        return origin === new URL("https://" + host).origin;
    } catch {
        return false;
    }
}

function readingCookie(raw = "") {
    const name = "__Host-cb-reading=";
    const matches = raw.split(";").map(part => part.trim()).filter(part => part.startsWith(name));
    const value = matches.length === 1 ? matches[0].slice(name.length) : "";
    return /^[0-9a-f]{32}$/i.test(value) ? value : "";
}

async function readAnswer(req) {
    const type = req.headers["content-type"] ?? "";
    if (!/^application\/x-www-form-urlencoded(?:\s*;\s*charset=utf-8)?$/i.test(type)
        || req.headers["content-encoding"] || Number(req.headers["content-length"]) > 512) return;
    const parts = [];
    let length = 0;
    for await (const chunk of req.iterator({ destroyOnReturn: false })) {
        length += chunk.length;
        if (length > 512) return;
        parts.push(chunk);
    }
    const form = new URLSearchParams(Buffer.concat(parts).toString("utf8"));
    const nonce = form.get("nonce");
    const mark = form.get("mark");
    if (form.size === 2 && /^[0-9a-f]{32}$/i.test(nonce) && /^[012]$/.test(mark))
        return { nonce, mark };
}

// A fixed loopback destination. Never pass a visitor's credentials or follow a redirect.
function ask(key, message) {
    const body = Buffer.from(JSON.stringify(message));
    return new Promise((resolve, reject) => {
        const call = request({
            hostname: "127.0.0.1", port: 7319, path: "/v1/check", method: "POST",
            agent: false, signal: AbortSignal.timeout(2500),
            headers: {
                Authorization: "Bearer " + key,
                "Content-Type": "application/json",
                "Content-Length": body.length
            }
        }, reply => {
            const parts = [];
            let length = 0;
            reply.on("error", reject);
            reply.on("data", chunk => {
                length += chunk.length;
                if (length > 128 * 1024) reply.destroy(new Error("Oversized response"));
                else parts.push(chunk);
            });
            reply.on("end", () => resolve({
                status: reply.statusCode, headers: reply.headers, body: Buffer.concat(parts)
            }));
        });
        call.on("error", reject);
        call.end(body);
    });
}

function unavailable(res) {
    res.status(503).type("text").end("Visitor check unavailable. Please try again later.");
}

export function createCopyblock() {
    const key = process.env.COPYBLOCK_KEY;
    if (!/^[0-9a-f]{64}$/i.test(key)) throw new Error("Set COPYBLOCK_KEY to a 64-digit hexadecimal key.");

    const protect = kind => async (req, res, next) => {
        // Set again at send time in case the downstream file handler adds its own policy.
        privateResponse(res);
        onHeaders(res, () => privateResponse(res));
        const target = req.originalUrl;
        const check = kind === "check";
        if (!localTarget(target) || (check && target !== checkPath)) return res.status(400).end();
        if (check ? req.method !== "POST" : !["GET", "HEAD"].includes(req.method)) {
            res.setHeader("Allow", check ? "POST" : "GET, HEAD");
            return res.status(405).end();
        }
        if (check && !sameSiteForm(req.headers)) return res.status(403).end();

        const answer = check ? await readAnswer(req).catch(() => undefined) : { nonce: "", mark: "" };
        if (!answer) {
            req.resume();
            return res.status(400).end();
        }
        let reply;
        try {
            reply = await ask(key, {
                method: req.method, target, kind,
                userAgent: req.get("User-Agent") ?? "",
                brands: req.get("Sec-CH-UA") ?? "",
                site: req.get("Sec-Fetch-Site") ?? "",
                cookie: readingCookie(req.headers.cookie),
                ...answer
            });
        } catch {
            return unavailable(res);
        }

        const { status, headers, body } = reply;
        if (status === 204 && !check) return next();
        if (!statuses.has(status) || (status === 303 && !localTarget(headers.location)))
            return unavailable(res);

        if (status === 303) res.setHeader("Location", headers.location);
        for (const name of forwarded) {
            if (headers[name]) res.setHeader(name, headers[name]);
        }
        for (const cookie of headers["set-cookie"] ?? []) {
            if (cookie.startsWith("__Host-cb-reading=")) res.append("Set-Cookie", cookie);
        }
        res.status(status).end(req.method === "HEAD" ? undefined : body);
    };
    return Object.freeze({ page: protect("page"), asset: protect("asset"), check: protect("check") });
}
