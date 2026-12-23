#![forbid(unsafe_code)]
#![doc = include_str!("../README.md")]

use axum::{
    body::{to_bytes, Body},
    extract::{OriginalUri, Request, State},
    http::{header, HeaderMap, HeaderValue, Method, StatusCode},
    middleware::{self, Next},
    response::{IntoResponse, Response},
    routing::post,
    Router,
};
use reqwest::{redirect::Policy, Client};
use serde::{Deserialize, Serialize};
use std::{env, error::Error, time::Duration};

const CHECK: &str = "/_copyblock/check";
const SERVICE: &str = "http://127.0.0.1:7319/v1/check";
const DOWN: StatusCode = StatusCode::SERVICE_UNAVAILABLE;

/// A reusable HTTP client for the local visitor check.
#[derive(Clone)]
pub struct Copyblock(Client);

impl Copyblock {
    /// Read COPYBLOCK_KEY once at startup. Keep it out of browser code.
    pub fn from_env() -> Result<Self, Box<dyn Error>> {
        let key = env::var("COPYBLOCK_KEY").map_err(|_| "Missing COPYBLOCK_KEY")?;
        if key.len() != 64 || !key.bytes().all(|b| b.is_ascii_hexdigit()) {
            return Err("COPYBLOCK_KEY must be 64 hexadecimal characters".into());
        }
        let mut bearer = HeaderValue::from_str(&format!("Bearer {key}"))?;
        bearer.set_sensitive(true);
        let mut defaults = HeaderMap::new();
        defaults.insert(header::AUTHORIZATION, bearer);
        let client = Client::builder()
            .default_headers(defaults)
            .no_proxy()
            .redirect(Policy::none())
            .timeout(Duration::from_secs(2))
            .build()?;
        Ok(Self(client))
    }

    /// Wrap existing GET and HEAD routes. Call once on a nonempty router at the site root.
    pub fn protect<S: Clone + Send + Sync + 'static>(&self, pages: Router<S>) -> Router<S> {
        pages
            .route_layer(middleware::from_fn_with_state((self.clone(), "page"), read))
            .route(CHECK, post(check).with_state(self.clone()))
    }

    /// Wrap existing GET and HEAD routes that should never receive a check in place of data.
    pub fn assets<S: Clone + Send + Sync + 'static>(&self, files: Router<S>) -> Router<S> {
        files.route_layer(middleware::from_fn_with_state((self.clone(), "asset"), read))
    }
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct Visit<'a> {
    kind: &'static str,
    target: &'a str,
    method: &'a str,
    user_agent: &'a str,
    brands: &'a str,
    site: &'a str,
    cookie: &'a str,
    nonce: &'a str,
    mark: &'a str,
}

#[derive(Deserialize, Default)]
#[serde(deny_unknown_fields)]
struct Answer {
    nonce: String,
    mark: String,
}

fn reading_cookie(headers: &HeaderMap) -> &str {
    let cookies = headers.get_all(header::COOKIE);
    let mut values = cookies.iter()
        .filter_map(|value| value.to_str().ok())
        .flat_map(|line| line.split(';'))
        .filter_map(|pair| pair.trim().strip_prefix("__Host-cb-reading="));
    match (values.next(), values.next()) {
        (Some(v), None) if v.len() == 32 && v.bytes().all(|b| b.is_ascii_hexdigit()) => v,
        _ => "",
    }
}

async fn read(
    State((gate, kind)): State<(Copyblock, &'static str)>,
    OriginalUri(uri): OriginalUri,
    request: Request,
    next: Next,
) -> Response {
    if request.method() != Method::GET && request.method() != Method::HEAD {
        return next.run(request).await;
    }
    let target = uri.path_and_query().map_or("/", |v| v.as_str());
    let decision = evaluate(
        &gate, kind, target, request.method(), request.headers(), &Answer::default(),
    ).await;
    let result = match decision {
        Ok(None) => next.run(request).await,
        Ok(Some(response)) => response,
        Err(status) => status.into_response(),
    };
    private(result)
}

async fn check(State(gate): State<Copyblock>, OriginalUri(uri): OriginalUri, request: Request) -> Response {
    let (parts, body) = request.into_parts();
    let mime = parts.headers.get(header::CONTENT_TYPE)
        .and_then(|v| v.to_str().ok())
        .and_then(|v| v.split(';').next()).unwrap_or("").trim();
    if uri.path() != CHECK || uri.query().is_some() || !mime.eq_ignore_ascii_case("application/x-www-form-urlencoded") {
        return private(StatusCode::BAD_REQUEST.into_response());
    }
    let Ok(bytes) = to_bytes(body, 512).await else {
        return private(StatusCode::PAYLOAD_TOO_LARGE.into_response());
    };
    let Ok(answer) = serde_urlencoded::from_bytes::<Answer>(&bytes) else {
        return private(StatusCode::BAD_REQUEST.into_response());
    };
    private(match evaluate(&gate, "check", CHECK, &parts.method, &parts.headers, &answer).await {
        Ok(Some(response)) => response,
        Ok(None) => DOWN.into_response(),
        Err(status) => status.into_response(),
    })
}

// None is reserved for an explicit approval on a protected read.
async fn evaluate(
    gate: &Copyblock, kind: &'static str, target: &str, method: &Method,
    headers: &HeaderMap, answer: &Answer,
) -> Result<Option<Response>, StatusCode> {
    let field = |name: &str| headers.get(name).and_then(|v| v.to_str().ok()).unwrap_or("");
    let mut reply = gate.0.post(SERVICE).json(&Visit {
        kind, target, method: method.as_str(),
        user_agent: field("user-agent"), brands: field("sec-ch-ua"),
        site: field("sec-fetch-site"), cookie: reading_cookie(headers),
        nonce: &answer.nonce, mark: &answer.mark,
    }).send().await.map_err(|_| DOWN)?;

    let status = reply.status();
    match status.as_u16() {
        204 if kind != "check" => return Ok(None),
        200 | 303 | 400 | 403 | 409 | 429 | 503 => {}
        _ => return Err(DOWN),
    }
    let mut response = status.into_response();
    if status == StatusCode::SEE_OTHER {
        let value = reply.headers().get(header::LOCATION).ok_or(DOWN)?;
        let path = value.to_str().map_err(|_| DOWN)?;
        if !path.starts_with('/') || path.starts_with("//") || path.contains('\\') || path.contains('\t') {
            return Err(DOWN);
        }
        response.headers_mut().insert(header::LOCATION, value.clone());
    }
    for key in ["set-cookie", "retry-after", "content-type", "content-security-policy", "x-robots-tag"] {
        if let Some(value) = reply.headers().get(key) {
            response.headers_mut().insert(key, value.clone());
        }
    }
    if method != Method::HEAD {
        let mut body = Vec::new();
        while let Some(bytes) = reply.chunk().await.map_err(|_| DOWN)? {
            if body.len() + bytes.len() > 128 * 1024 {
                return Err(DOWN);
            }
            body.extend_from_slice(&bytes);
        }
        *response.body_mut() = Body::from(body);
    }
    Ok(Some(response))
}

fn private(mut response: Response) -> Response {
    let headers = response.headers_mut();
    headers.insert(header::CACHE_CONTROL, HeaderValue::from_static("private, no-store"));
    headers.insert("cdn-cache-control", HeaderValue::from_static("no-store"));
    response
}
