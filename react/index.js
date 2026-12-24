import { askHost } from "./lib/host.js";
import { localTarget, sameSiteForm, readAnswer, visitRequest } from "./lib/request.js";
import { preventCaching, sendDecision, unavailable } from "./lib/response.js";

const checkPath = "/_copyblock/check";

export function createCopyblock() {
    const key = process.env.COPYBLOCK_KEY;
    if (!/^[0-9a-f]{64}$/i.test(key)) throw new Error("Set COPYBLOCK_KEY to a 64-digit hexadecimal key.");

    const protect = kind => async (req, res, next) => {
        preventCaching(res);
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
            reply = await askHost(key, visitRequest(req, kind, target, answer));
        } catch {
            return unavailable(res);
        }
        if (reply.status === 204 && !check) return next();
        return sendDecision(req, res, reply);
    };
    return Object.freeze({ page: protect("page"), asset: protect("asset"), check: protect("check") });
}
