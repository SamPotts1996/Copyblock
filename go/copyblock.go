// Package copyblock connects selected net/http handlers to a local Copyblock Host.
package copyblock

import (
	"bytes"
	"encoding/hex"
	"encoding/json"
	"errors"
	"io"
	"mime"
	"net/http"
	"net/url"
	"os"
	"strings"
	"time"
)

const (
	CheckPath   = "/_copyblock/check"
	service     = "http://127.0.0.1:7319/v1/check"
	cookieName  = "__Host-cb-reading"
	maxResponse = 128 * 1024
)

// Gate is safe for concurrent use. Create it once when the application starts.
type Gate struct {
	origin    string
	host      string
	proxied   bool
	authorize func(*http.Request)
}

// New reads COPYBLOCK_KEY and pins form submissions to one public HTTPS origin.
func New(publicOrigin string) (*Gate, error) {
	return newGate(publicOrigin, false)
}

// NewBehindProxy is for a private listener reachable only by the trusted HTTPS front end.
func NewBehindProxy(publicOrigin string) (*Gate, error) {
	return newGate(publicOrigin, true)
}

func newGate(publicOrigin string, proxied bool) (*Gate, error) {
	u, err := url.Parse(publicOrigin)
	if err != nil || u.Scheme != "https" || u.Hostname() == "" ||
		u.User != nil || publicOrigin != "https://"+u.Host {
		return nil, errors.New("copyblock: use an HTTPS origin without a path")
	}
	key := os.Getenv("COPYBLOCK_KEY")
	if !isHex(key, 64) {
		return nil, errors.New("copyblock: COPYBLOCK_KEY must have 64 hexadecimal characters")
	}
	return &Gate{
		origin: publicOrigin,
		host:   u.Host,
		proxied: proxied,
		authorize: func(r *http.Request) {
			r.Header.Set("Authorization", "Bearer "+key)
		},
	}, nil
}

func (g *Gate) Page(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		g.handle(w, r, "page", next)
	})
}

func (g *Gate) Asset(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		g.handle(w, r, "asset", next)
	})
}

func (g *Gate) Check(w http.ResponseWriter, r *http.Request) {
	g.handle(w, r, "check", nil)
}

func isHex(value string, length int) bool {
	if len(value) != length {
		return false
	}
	_, err := hex.DecodeString(value)
	return err == nil
}

func localTarget(value string) bool {
	if len(value) == 0 || len(value) > 2048 || value[0] != '/' || strings.HasPrefix(value, "//") {
		return false
	}
	for _, c := range value {
		if c < '!' || c > '~' || c == '#' || c == '\\' {
			return false
		}
	}
	path, _, _ := strings.Cut(value, "?")
	for _, part := range strings.Split(path, "/") {
		decoded, err := url.PathUnescape(part)
		if err != nil || decoded == "." || decoded == ".." || strings.ContainsAny(decoded, "/\\\x00\r\n") {
			return false
		}
	}
	return true
}

type visit struct {
	Method    string `json:"method"`
	Kind      string `json:"kind"`
	Target    string `json:"target"`
	UserAgent string `json:"userAgent"`
	Brands    string `json:"brands"`
	Site      string `json:"site"`
	Cookie    string `json:"cookie"`
	Nonce     string `json:"nonce"`
	Mark      string `json:"mark"`
}

// Parse only the submitted body. Request.Form also includes query parameters.
func (v *visit) answer(w http.ResponseWriter, r *http.Request) bool {
	if r.ContentLength > 512 || len(r.Header.Values("Content-Encoding")) > 0 ||
		len(r.Header.Values("Content-Type")) != 1 {
		return false
	}
	media, params, err := mime.ParseMediaType(r.Header.Get("Content-Type"))
	if err != nil || media != "application/x-www-form-urlencoded" || len(params) > 1 ||
		(len(params) == 1 && !strings.EqualFold(params["charset"], "utf-8")) {
		return false
	}
	body, err := io.ReadAll(http.MaxBytesReader(w, r.Body, 512))
	if err != nil {
		return false
	}
	form, err := url.ParseQuery(string(body))
	if err != nil || len(form) != 2 || len(form["nonce"]) != 1 || len(form["mark"]) != 1 {
		return false
	}
	v.Nonce, v.Mark = form.Get("nonce"), form.Get("mark")
	return isHex(v.Nonce, 32) && len(v.Mark) == 1 && v.Mark[0] >= '0' && v.Mark[0] <= '2'
}

func (g *Gate) handle(w http.ResponseWriter, r *http.Request, kind string, next http.Handler) {
	preventCaching(w.Header())
	check := kind == "check"
	if (!g.proxied && r.TLS == nil) || !strings.EqualFold(r.Host, g.host) {
		w.WriteHeader(http.StatusForbidden)
		return
	}
	if !localTarget(r.RequestURI) || (check && r.RequestURI != CheckPath) {
		w.WriteHeader(http.StatusBadRequest)
		return
	}
	if (check && r.Method != "POST") || (!check && r.Method != "GET" && r.Method != "HEAD") {
		allow := "GET, HEAD"
		if check {
			allow = "POST"
		}
		w.Header().Set("Allow", allow)
		w.WriteHeader(http.StatusMethodNotAllowed)
		return
	}
	v := visit{
		Method: r.Method, Kind: kind, Target: r.RequestURI,
		UserAgent: r.UserAgent(), Brands: r.Header.Get("Sec-CH-UA"), Site: r.Header.Get("Sec-Fetch-Site"),
	}
	if len(v.UserAgent) > 1024 || len(v.Brands) > 1024 || len(v.Site) > 32 ||
		len(r.Header.Values("User-Agent")) > 1 || len(r.Header.Values("Sec-CH-UA")) > 1 {
		w.WriteHeader(http.StatusBadRequest)
		return
	}
	if cookies := r.CookiesNamed(cookieName); len(cookies) == 1 && isHex(cookies[0].Value, 32) {
		v.Cookie = cookies[0].Value
	}
	if check {
		if len(r.Header.Values("Origin")) != 1 || r.Header.Get("Origin") != g.origin ||
			len(r.Header.Values("Sec-Fetch-Site")) > 1 ||
			(len(r.Header.Values("Sec-Fetch-Site")) == 1 && v.Site != "same-origin") {
			w.WriteHeader(http.StatusForbidden)
			return
		}
		if !v.answer(w, r) {
			w.WriteHeader(http.StatusBadRequest)
			return
		}
	}
	if !g.decide(w, r, v, next) {
		w.WriteHeader(http.StatusServiceUnavailable)
	}
}

// The transport has no environment proxy, cookie jar or automatic redirect follow.
var client = &http.Client{
	Transport: &http.Transport{
		DisableCompression:     true,
		MaxResponseHeaderBytes: 16 * 1024,
		MaxConnsPerHost:        64,
		IdleConnTimeout:        30 * time.Second,
	},
	Timeout: 2500 * time.Millisecond,
	CheckRedirect: func(*http.Request, []*http.Request) error {
		return http.ErrUseLastResponse
	},
}

func (g *Gate) decide(w http.ResponseWriter, r *http.Request, v visit, next http.Handler) bool {
	body, err := json.Marshal(v)
	if err != nil || len(body) >= 32*1024 {
		return false
	}
	req, err := http.NewRequestWithContext(r.Context(), "POST", service, bytes.NewReader(body))
	if err != nil {
		return false
	}
	g.authorize(req)
	req.Header.Set("Content-Type", "application/json")
	reply, err := client.Do(req)
	if err != nil {
		return false
	}
	defer reply.Body.Close()
	switch reply.StatusCode {
	case http.StatusNoContent:
		if next == nil || v.Kind == "check" {
			return false
		}
		defer preventCaching(w.Header())
		next.ServeHTTP(privateWriter{w}, r)
		return true
	case 303:
		if len(reply.Header.Values("Location")) != 1 || !localTarget(reply.Header.Get("Location")) {
			return false
		}
	case 200, 400, 403, 409, 429, 503:
	default:
		return false
	}
	if reply.ContentLength > maxResponse || reply.Header.Get("Content-Encoding") != "" {
		return false
	}
	data, err := io.ReadAll(io.LimitReader(reply.Body, maxResponse+1))
	if err != nil || len(data) > maxResponse {
		return false
	}
	// Validate the entire decision before setting any response header.
	headers := make(http.Header)
	for _, name := range []string{"Retry-After", "Content-Type", "Content-Security-Policy", "X-Robots-Tag"} {
		values := reply.Header.Values(name)
		if len(values) > 1 {
			return false
		}
		if len(values) == 1 {
			headers.Set(name, values[0])
		}
	}
	if reply.StatusCode == http.StatusSeeOther {
		headers.Set("Location", reply.Header.Get("Location"))
	}
	if values := reply.Header.Values("Set-Cookie"); len(values) > 0 {
		c, err := http.ParseSetCookie(values[0])
		if len(values) != 1 || err != nil || c.Name != cookieName || !isHex(c.Value, 32) ||
			!c.Secure || !c.HttpOnly || c.Domain != "" || c.Path != "/" || c.SameSite != http.SameSiteLaxMode {
			return false
		}
		headers.Set("Set-Cookie", c.String())
	}
	for name, values := range headers {
		if name == "Set-Cookie" || name == "Content-Security-Policy" {
			w.Header().Add(name, values[0])
		} else {
			w.Header().Set(name, values[0])
		}
	}
	w.Header().Set("X-Content-Type-Options", "nosniff")
	w.WriteHeader(reply.StatusCode)
	if r.Method != http.MethodHead {
		_, _ = w.Write(data)
	}
	return true
}

func preventCaching(h http.Header) {
	h.Set("Cache-Control", "private, no-store")
	h.Set("CDN-Cache-Control", "no-store")
}

// A file server or inner handler can change cache headers before its first write.
type privateWriter struct{ http.ResponseWriter }

func (w privateWriter) WriteHeader(status int) {
	preventCaching(w.Header())
	w.ResponseWriter.WriteHeader(status)
}

func (w privateWriter) Write(data []byte) (int, error) {
	preventCaching(w.Header())
	return w.ResponseWriter.Write(data)
}

func (w privateWriter) Flush() {
	preventCaching(w.Header())
	_ = http.NewResponseController(w.ResponseWriter).Flush()
}
