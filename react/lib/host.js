import { request } from "node:http";

// A fixed loopback destination. Never pass a visitor's credentials or follow a redirect.
export function askHost(key, message) {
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
