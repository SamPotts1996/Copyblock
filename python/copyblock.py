"""Copyblock Host adapters for WSGI and asyncio-based ASGI applications."""

from __future__ import annotations

import asyncio
import http.client
import json
import os
import re
from http import HTTPStatus
from urllib.parse import parse_qsl, quote, quote_from_bytes, urlsplit

_CHECK = "/_copyblock/check"
_COOKIE = "__Host-cb-reading="
_PRIVATE = [("Cache-Control", "private, no-store"), ("CDN-Cache-Control", "no-store")]
_RELAY = ("Content-Type", "Content-Security-Policy", "X-Robots-Tag", "Retry-After", "Set-Cookie")
_MAX_REPLY = 128 * 1024
_FORM = re.compile(r"application/x-www-form-urlencoded(?:\s*;\s*charset=utf-8)?", re.I)
_HEX = re.compile(r"[0-9A-Fa-f]{32}")


class _Reject(Exception):
    def __init__(self, status, allow=None):
        self.reply = status, ([("Allow", allow)] if allow else []), b""


def _local(target):
    return (0 < len(target) <= 2048 and target.startswith("/") and not target.startswith("//")
            and not re.search(r"[^!-~]|[\\#]", target)
            and not re.search(r"%2f|%5c", target.partition("?")[0], re.I))


def _paths(values):
    if isinstance(values, str):
        raise ValueError("Pass paths in a list, for example ['/portfolio'].")
    result = set()
    for path in values:
        if (not isinstance(path, str) or not _local(path) or "//" in path
                or any(c in path for c in "?%*") or path.startswith("/_copyblock")
                or any(part in {".", ".."} for part in path.split("/"))):
            raise ValueError("Use literal local paths outside /_copyblock.")
        result.add(path.rstrip("/") or "/")
    return result


def _reading_cookie(raw):
    cookies = [part.strip() for part in raw.split(";") if part.strip().startswith(_COOKIE)]
    value = cookies[0][len(_COOKIE):] if len(cookies) == 1 else ""
    return value if _HEX.fullmatch(value) else ""


def _form(body):
    try:
        pairs = parse_qsl(body.decode("ascii"), strict_parsing=True, max_num_fields=2)
    except ValueError:
        raise _Reject(400) from None
    fields = dict(pairs)
    if (set(fields) != {"nonce", "mark"} or not _HEX.fullmatch(fields["nonce"])
            or fields["mark"] not in {"0", "1", "2"}):
        raise _Reject(400)
    return fields


def _private(headers):
    return [(name, value) for name, value in headers
            if name.lower() not in ("cache-control", "cdn-cache-control", "surrogate-control")] + _PRIVATE


def _one(reply, name):
    values = reply.headers.get_all(name, [])
    if not values:
        return None
    if len(values) != 1 or re.search(r"[^\x20-\x7e]", values[0]):
        raise _Reject(503)
    return values[0]


def _decision(reply, message):
    status = reply.status
    if status == 204 and message["kind"] != "check":
        return None
    if status not in {200, 303, 400, 403, 409, 429, 503}:
        raise _Reject(503)
    headers = []
    if status == 303:
        location = _one(reply, "Location")
        if not location or not _local(location):
            raise _Reject(503)
        headers.append(("Location", location))
    for name in _RELAY:
        value = _one(reply, name)
        if value is None:
            continue
        if name == "Set-Cookie":
            cookie, *attrs = value.split(";")
            flags = {part.strip().lower() for part in attrs}
            if (not cookie.startswith(_COOKIE) or not _HEX.fullmatch(cookie[len(_COOKIE):])
                    or not {"secure", "httponly", "path=/"}.issubset(flags)
                    or any(a.startswith("domain=") for a in flags)):
                raise _Reject(503)
        headers.append((name, value))
    body = reply.read(_MAX_REPLY + 1)
    if len(body) > _MAX_REPLY or reply.length:
        raise _Reject(503)
    return status, headers, b"" if message["method"] == "HEAD" else body


class _Gate:
    def __init__(self, app, *, origin, pages, assets=()):
        self.app = app
        self.pages = _paths(pages)
        self.assets = _paths(assets)
        if (not self.pages or "/" in self.assets
                or any(self._asset(path) for path in self.pages)):
            raise ValueError("Choose at least one page outside your private file prefixes.")
        if not re.fullmatch(r"https://[a-zA-Z0-9.-]+(?::[0-9]{1,5})?", origin):
            raise ValueError("Set origin to your public HTTPS origin, without a trailing slash.")
        self.origin = origin.lower()
        self.authority = urlsplit(self.origin).netloc
        self.key = os.environ.get("COPYBLOCK_KEY", "")
        if not re.fullmatch(r"[a-fA-F0-9]{64}", self.key):
            raise ValueError("Set COPYBLOCK_KEY to a 64-character hexadecimal secret.")

    def _asset(self, path):
        return any(path == root or path.startswith(root + "/") for root in self.assets)

    def _kind(self, path):
        path = path.rstrip("/") or "/"
        if path == _CHECK:
            return "check"
        if path in self.pages:
            return "page"
        if self._asset(path):
            return "asset"
        return None

    def _prepare(self, method, scheme, kind, target, header):
        if scheme != "https" or header("host").lower() != self.authority:
            raise _Reject(403)
        check = kind == "check"
        if not _local(target) or (check and target != _CHECK):
            raise _Reject(400)
        if method not in ({"POST"} if check else {"GET", "HEAD"}):
            raise _Reject(405, "POST" if check else "GET, HEAD")
        site = header("sec-fetch-site")
        agent, brands = header("user-agent"), header("sec-ch-ua")
        if len(site) > 32 or max(len(agent), len(brands)) > 1024:
            raise _Reject(400)
        if check:
            if header("origin").lower() != self.origin or site not in ("", "same-origin"):
                raise _Reject(403)
            if header("content-encoding") or not _FORM.fullmatch(header("content-type")):
                raise _Reject(400)
            length = header("content-length")
            if not re.fullmatch(r"[0-9]{1,3}", length) or not 0 < int(length) <= 512:
                raise _Reject(400)
        return dict(method=method, kind=kind, target=target, userAgent=agent, brands=brands,
                    site=site, cookie=_reading_cookie(header("cookie")), nonce="", mark="")

    def _ask(self, message):
        payload = json.dumps(message, separators=(",", ":")).encode("ascii")
        if len(payload) >= 32768:
            raise _Reject(400)
        # HTTPConnection uses a direct socket and never follows redirects.
        client = http.client.HTTPConnection("127.0.0.1", 7319, timeout=2.5)
        try:
            client.request("POST", "/v1/check", payload, {
                "Content-Type": "application/json", "Authorization": "Bearer " + self.key,
            })
            with client.getresponse() as reply:
                return _decision(reply, message)
        except (OSError, http.client.HTTPException, ValueError):
            raise _Reject(503) from None
        finally:
            client.close()


class CopyblockWSGI(_Gate):
    """Wrap the WSGI application at the domain root."""

    def __call__(self, environ, start_response):
        path = environ.get("PATH_INFO") or "/"
        kind = self._kind(path)
        if kind is None:
            return self.app(environ, start_response)

        def header(name):
            key = name.upper().replace("-", "_")
            return environ.get(key if key in ("CONTENT_TYPE", "CONTENT_LENGTH") else "HTTP_" + key, "")

        def private_start(status, headers, exc_info=None):
            return start_response(status, _private(headers), exc_info)

        try:
            if environ.get("SCRIPT_NAME"):
                raise _Reject(503)
            target = environ.get("RAW_URI") or environ.get("REQUEST_URI")
            if not target:
                target = quote_from_bytes(path.encode("latin-1"))
                if environ.get("QUERY_STRING"):
                    target += "?" + environ["QUERY_STRING"]
            message = self._prepare(environ["REQUEST_METHOD"], environ["wsgi.url_scheme"], kind, target, header)
            if kind == "check":
                length = int(header("content-length"))
                body = environ["wsgi.input"].read(length)
                if len(body) != length:
                    raise _Reject(400)
                message.update(_form(body))
            result = self._ask(message)
        except _Reject as error:
            result = error.reply
        except (OSError, UnicodeError):
            result = (400, [], b"")
        if result is None:
            return self.app(environ, private_start)
        status, headers, body = result
        private_start(f"{status} {HTTPStatus(status).phrase}", headers)
        return [body]


class CopyblockASGI(_Gate):
    """Wrap an ASGI app using an asyncio server such as Uvicorn."""

    async def __call__(self, scope, receive, send):
        kind = self._kind(scope["path"]) if scope["type"] == "http" else None
        if kind is None:
            return await self.app(scope, receive, send)

        def header(name):
            items = [v.decode("latin-1") for k, v in scope["headers"] if k.lower() == name.encode("ascii")]
            if name != "cookie" and len(items) > 1:
                raise _Reject(400)
            return "; ".join(items)

        async def private_send(event):
            if event["type"] == "http.response.start":
                headers = [(k.decode("latin-1"), v.decode("latin-1")) for k, v in event.get("headers", [])]
                pairs = [(k.lower().encode("ascii"), v.encode("latin-1")) for k, v in _private(headers)]
                event = {**event, "headers": pairs}
            await send(event)

        try:
            if scope.get("root_path"):
                raise _Reject(503)
            raw = scope.get("raw_path")
            target = raw.decode("ascii") if raw else quote(scope["path"])
            if scope.get("query_string"):
                target += "?" + scope["query_string"].decode("ascii")
            message = self._prepare(scope["method"], scope.get("scheme"), kind, target, header)
            if kind == "check":
                length = int(header("content-length"))
                body = bytearray()
                while True:
                    event = await receive()
                    if event["type"] == "http.disconnect":
                        return
                    chunk = event.get("body", b"")
                    if len(body) + len(chunk) > length:
                        raise _Reject(400)
                    body.extend(chunk)
                    if not event.get("more_body"):
                        break
                if len(body) != length:
                    raise _Reject(400)
                message.update(_form(bytes(body)))
            result = await asyncio.wait_for(asyncio.to_thread(self._ask, message), timeout=2.5)
        except _Reject as error:
            result = error.reply
        except UnicodeError:
            result = (400, [], b"")
        except asyncio.TimeoutError:
            result = (503, [], b"")
        if result is None:
            return await self.app(scope, receive, private_send)
        status, headers, body = result
        pairs = [(k.lower().encode("ascii"), v.encode("latin-1")) for k, v in _private(headers)]
        await send({"type": "http.response.start", "status": status, "headers": pairs})
        await send({"type": "http.response.body", "body": body})
