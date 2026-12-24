import onHeaders from "on-headers";
import { localTarget } from "./request.js";

const statuses = new Set([200, 303, 400, 403, 409, 429, 503]);
const forwarded = ["retry-after", "content-type", "content-security-policy", "x-robots-tag"];

function privateResponse(res) {
    res.setHeader("Cache-Control", "private, no-store");
    res.setHeader("CDN-Cache-Control", "no-store");
}

// Apply again at send time in case a downstream file handler sets its own policy.
export function preventCaching(res) {
    privateResponse(res);
    onHeaders(res, () => privateResponse(res));
}

export function unavailable(res) {
    res.status(503).type("text").end("Visitor check unavailable. Please try again later.");
}

export function sendDecision(req, res, { status, headers, body }) {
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
}
