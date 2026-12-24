export function localTarget(value) {
    return typeof value === "string" && /^\/(?!\/|%2f|%5c)/i.test(value)
        && !/[\\\x00-\x20\x7f#]/.test(value);
}

export function sameSiteForm({ origin, host }) {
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

export async function readAnswer(req) {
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

// Only the fields in the Host protocol cross the loopback connection.
export function visitRequest(req, kind, target, answer) {
    return {
        method: req.method,
        target,
        kind,
        userAgent: req.get("User-Agent") ?? "",
        brands: req.get("Sec-CH-UA") ?? "",
        site: req.get("Sec-Fetch-Site") ?? "",
        cookie: readingCookie(req.headers.cookie),
        ...answer
    };
}
