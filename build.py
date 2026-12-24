"""Assemble a local preview from an explicit list of public candidate files."""
import hashlib
import base64
import html
import json
import os
from pathlib import Path
import posixpath
import re
import shutil
import subprocess
import argparse
import tarfile
from tempfile import TemporaryDirectory
from xml.etree import ElementTree
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parent
version = ElementTree.parse(root / "dotnet/Directory.Build.props").findtext("PropertyGroup/Version", "").strip()
if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?", version):
    raise ValueError("Set a concrete package version in dotnet/Directory.Build.props.")

# Local candidates may be ahead of the publicly downloadable GitHub installer.
published_tag = "v0.1.0-preview.5"
workspace = root / "dist" / version
dist = Path("dist")  # Relative to the staged workspace and to extracted bundles.
host = f"copyblock-host-{version}.zip"
react = f"copyblock-react-{version}.tgz"
wp = "copyblock-wordpress-0.1.0.zip"
rust = f"copyblock-axum-{version}.zip"
gate = f"Copyblock.AspNetCore.{version}.nupkg"
engine = f"Copyblock.Engine.{version}.nupkg"
captcha = f"Copyblock.Captcha.{version}.nupkg"
bundle = f"copyblock-preview-{version}.zip"
agent_kit = f"copyblock-ai-{version}.zip"
adapters = {"python":"copyblock.py", "go":"copyblock.go", "ruby":"copyblock.rb"}
archives = {name:f"copyblock-{name}-{version}.zip" for name in adapters}
packages = [gate, engine, captcha, host, react, wp, rust, *archives.values()]
frameworks = {"dotnet":"ASP.NET Core / Blazor", "react":"React / Express", "wordpress":"WordPress",
              "python":"Python · Flask, Django, FastAPI, Starlette", "go":"Go · net/http, chi",
              "ruby":"Ruby · Rack, Rails, Sinatra", "rust":"Rust · Axum"}
project_url = "https://github.com/SamPotts1996/Copyblock"
release = f"{project_url}/releases/download/v{version}"
recipes = [f"{name}/install.json" for name in frameworks]
public_origin = "https://copyblock.co.uk"

pages = {
    "index": ("Start here", "README.md", "Developer guide", []),
    "quickstart": ("Install with AI", "QUICKSTART.md", "Install with <em>AI.</em>", [(agent_kit, "AI kit"), ("install.html", "Offline installer")]),
    "dotnet": ("ASP.NET Core", "dotnet/README.md", "ASP.NET <em>Core.</em>", [(gate, "Middleware"), (engine, "Engine"), (captcha, "CAPTCHA")]),
    "react": ("React", "react/README.md", "React on <em>Express.</em>", [(react, "Node package"), (host, "Host")]),
    "wordpress": ("WordPress", "wordpress/README.md", "Word<em>Press.</em>", [(wp, "Plugin ZIP"), (host, "Host")]),
    "python": ("Python", "python/README.md", "Python <em>middleware.</em>", [(archives["python"], "Python adapter"), (host, "Host")]),
    "go": ("Go", "go/README.md", "Go <em>middleware.</em>", [(archives["go"], "Go adapter"), (host, "Host")]),
    "ruby": ("Ruby", "ruby/README.md", "Ruby <em>on Rack.</em>", [(archives["ruby"], "Ruby adapter"), (host, "Host")]),
    "rust": ("Rust", "rust/README.md", "Rust with <em>Axum.</em>", [(rust, "Crate source"), (host, "Host")]),
    "captcha": ("Visitor puzzles", "dotnet/Copyblock.Captcha/README.md", "Eight CAPTCHA <em>puzzles.</em>", [(captcha, "CAPTCHA")]),
    "host": ("Local service", "host.md", "Copyblock <em>Host.</em>", [(host, "Host ZIP")]),
    "linux": ("Linux Host", "linux/README.md", "Copyblock on <em>Linux.</em>", []),
    "collective": ("The Collective", "collective.md", "Copyblock <em>Collective.</em>", []),
    "operations": ("Rollout & recovery", "operations.md", "Roll out the <em>check.</em>", []),
    "protocol": ("Adapter interface", "protocol.md", "Adapter <em>interface.</em>", []),
    "agents": ("Agent instructions", "INSTALL.md", "Agent <em>instructions.</em>", []),
}
labels = {"index":"Getting started", "dotnet":"Frameworks", "captcha":"Reference", "agents":"For agents"}
drawings = {
    "python": '<path d="M12 2C6 2 6 4 6 7h6M3 10q-3 8 4 8v-3q0-3 3-3h5q3 0 3-3V5q0-3-6-3M12 22q6 0 6-5h-6M21 14q3-8-3-8M6 18q0 4 6 4M10 5h.1M14 19h.1"/>',
    "go": '<path d="M2 8h8M1 12h6M3 16h6M14 8a4 4 0 1 0 0 8h1v-4h-2"/><ellipse cx="20" cy="12" rx="2.8" ry="4"/>',
    "ruby": '<path d="M2 9 8 3h8l6 6-10 12Z M2 9h20M8 3l-1 6 5 12 5-12-1-6M7 9l5-6 5 6"/>',
    "index": '<path d="m3 11 9-8 9 8M5 10v11h5v-7h4v7h5V10"/>',
    "quickstart": '<rect x="2" y="4" width="20" height="16" rx="3"/><path d="m6 9 3 3-3 3m6 0h5"/>',
    "dotnet": '<path d="m7 7-5 5 5 5m10-10 5 5-5 5M14 4l-4 16"/>',
    "react": '<ellipse cx="12" cy="12" rx="11" ry="4"/><ellipse cx="12" cy="12" rx="11" ry="4" transform="rotate(60 12 12)"/><ellipse cx="12" cy="12" rx="11" ry="4" transform="rotate(120 12 12)"/><circle cx="12" cy="12" r="1"/>',
    "wordpress": '<circle cx="12" cy="12" r="10"/><path d="m4 8 5 12 3-9m-2-3 5 12 4-12M3 8h4m2 0h4"/>',
    "rust": '<path d="m12 1 2 2 3-.5 1.5 3 3 1.5-.5 3 2 2-2 2 .5 3-3 1.5-1.5 3-3-.5-2 2-2-2-3 .5-1.5-3-3-1.5.5-3-2-2 2-2-.5-3 3-1.5 1.5-3 3 .5zM9 16V8h4a2.4 2.4 0 0 1 0 5H9m4 0 3 3"/>',
    "host": '<rect x="3" y="4" width="18" height="7" rx="2"/><rect x="3" y="14" width="18" height="7" rx="2"/><path d="M6 7.5h4M6 17.5h4"/>',
    "linux": '<path d="M3 4h18v16H3zM7 9l3 3-3 3m6 0h4"/>',
    "operations": '<path d="M5 8a8 8 0 1 1 0 8M4 4v6h6M12 8v5l3 2"/>',
    "protocol": '<path d="M2 7h19l-4-4M22 17H3l4 4"/>',
    "agents": '<rect x="3" y="6" width="18" height="14" rx="4"/><path d="M12 6V2m-4 9v2m8-2v2m-6 3h4M1 11v4m22-4v4"/>',
    "collective": '<path d="M9 6H3v5h6zM21 6h-6v5h6zM15 16H9v5h6zM6 11v2l6 3 6-3v-2M9 8h6"/>',
    "captcha": '<path d="m12 2 9 4v6q0 6-9 10-9-4-9-10V6zM8 12l3 3 5-6"/>',
    "arrow": '<path d="M4 12h16m-7-7 7 7-7 7"/>',
    "up": '<path d="M12 20V4m-7 7 7-7 7 7"/>',
    "reset": '<path d="M4 10a8 8 0 1 1 1 7M4 4v6h6"/>',
    "download": '<path d="M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5"/>',
    "plus": '<path d="M12 4v16M4 12h16"/>',
    "copy": '<rect x="8" y="8" width="13" height="13" rx="2"/><path d="M16 5V3H3v13h2"/>',
    "search": '<circle cx="10" cy="10" r="7"/><path d="m15 15 6 6"/>',
}

def svg(name):
    return f'<svg viewBox="0 0 24 24" aria-hidden="true">{drawings[name]}</svg>'

def snippet(code, lang, attrs):
    lang = lang.split(",")[0]
    try:
        text = highlight(code, get_lexer_by_name(lang), HtmlFormatter(nowrap=True))
    except ClassNotFound:
        text = html.escape(code)
    label = {"csharp": "C#", "sh": "Terminal", "js": "JavaScript", "powershell": "PowerShell"}.get(lang, lang)
    return f'''<pre data-snippet><div class="snippet"><div class="copyline">{html.escape(label)}
    <button class="copy" type="button">{svg("copy")}<span aria-live="polite">Copy</span></button></div>
    <pre tabindex="0"><code>{text}</code></pre></div></pre>'''

def landing():
    preview = Path("dotnet/Showcase/obj/gallery.json").resolve()
    run("dotnet", "run", "--project", "dotnet/Showcase", "-c", "Release", "--", str(preview))
    catalogue = preview.read_text(encoding="utf8")
    data = json.loads(catalogue)
    def picker(group, labels):
        return "".join(f'<button type="button" data-{group}="{key}" aria-pressed="{str(i == 0).lower()}">{label}</button>'
                       for i, (key, label) in enumerate(zip(data[group], labels, strict=True)))
    puzzles = picker("examples", ["Match symbols", "Count stars", "Addition", "Sequence", "Odd one out", "Direction", "Largest shape", "Mirror"])
    templates = picker("pages", ["Notice", "Design studio", "Journal", "Catalogue", "Coastal print", "Unstable"])
    requirements = {
        "dotnet": ".NET 10 · Runs inside your app",
        "react": "Node 22+ · Express 5",
        "wordpress": "WordPress 6.4+ · PHP 8.1+ · cURL",
        "python": "Python 3.10+ · WSGI or ASGI",
        "go": "Go 1.23+ · Standard library",
        "ruby": "Ruby 3.2+ · Rack 3",
        "rust": "Axum 0.8 · Tokio",
    }
    rows = "".join(f'''<div class="platform">
       <a class="guide-link" href="{name}.html">{svg(name)}<span><b>{label}</b><small>{requirements[name]}</small></span>
       <span class="read-guide">Guide {svg("arrow")}</span></a>
       <a class="json-link" href="{name}.html#recipe" aria-label="Read {label} installation JSON">JSON</a></div>'''
       for name, label in frameworks.items())
    return f'''<header class="welcome">
    <h1>Install <em>Copyblock.</em></h1>
    <p>Start with one page. See what Copyblock would block before you switch on the visitor check.</p>
    <nav class="stack-jump" aria-label="Find your integration">{"".join(f'<a href="{name}.html">{svg(name)}{pages[name][0]}</a>' for name in frameworks)}</nav></header>
    <section class="handoff" id="agent" aria-labelledby="agent-title">
    <p class="fine">Check the <a href="../LICENSE.md">Community Licence</a> for eligibility. Use a local assistant or a provider whose terms and settings prevent training on your submission and reuse for other customers.</p>
    <div class="choice-title"><h2 id="agent-title">Use a coding agent</h2>
    <div class="modes" role="group" aria-label="Choose the source of the installation instructions">
    <button data-prompt="local" hidden aria-pressed="false">Local URL</button>
    <button data-prompt="zip" aria-pressed="true">Preview ZIP</button>
    <button data-prompt="github" aria-pressed="false" data-release="https://raw.githubusercontent.com/SamPotts1996/Copyblock/{published_tag}/agent/start.md">GitHub</button></div></div>
    <div class="prompt"><p id="instruction">Install Copyblock on this website using INSTALL.md in the attached Copyblock kit.</p>
    <button class="take" type="button" data-copy="instruction">{svg("copy")}<span aria-live="polite">Copy prompt</span></button></div>
    <div class="next-step"><p id="prompt-note" aria-live="polite">Attach the kit to your agent, then paste the prompt.</p>
    <a id="kit-action" href="../dist/{agent_kit}" download>{svg("download")}Download ZIP</a></div>
    <div class="tools"><a href="../dist/install.html">Customise the prompt</a><a href="agents.html">Agent instructions</a>
    <a href="quickstart.html#use-the-terminal">Codex CLI</a></div>
    </section>
    <section id="manual" aria-labelledby="manual-title"><div class="stack-title"><h2 id="manual-title">Install by hand</h2>
    <a href="host.html">Hosting requirements {svg("arrow")}</a></div>
    <div class="stacks">{rows}</div>
    <p class="fine">ASP.NET Core runs in your app. All other integrations use <a href="host.html">Copyblock Host</a> on the same server.</p></section>
    <section class="hero tour" id="demo"><div><div class="eyebrow">Visitor experience</div>
    <h2>Try the <em>check.</em></h2>
    <p class="intro">Try all eight puzzles. Visitors get two attempts. The default is a simple symbol match.</p>
    <div class="preview-switches" role="group" aria-label="Choose a puzzle">{puzzles}</div>
    <code id="puzzle-setting">COPYBLOCK_PUZZLE=Symbols</code>
    <div class="tools"><a href="captcha.html">How it works</a><a href="#decoys">Preview decoys</a></div></div>
    <section class="demo" aria-label="Try the visitor check">
    <div class="label">Interactive example<button class="reset" type="button">{svg("reset")}Reset</button></div>
    <div aria-live="polite" aria-atomic="true"><h2>One quick <em>check.</em></h2>
    <p>Choose the matching symbol.</p><div id="target"></div></div>
    <div class="options"></div><noscript>Enable scripts to try this example. The server form works without them.</noscript></section></section>
    <section id="decoys" class="tour"><div class="eyebrow">Crawler response</div>
    <h2>Choose a <em>decoy.</em></h2>
    <p class="intro">The default block is HTTP 403. Switch to Decoy for a plain notice, or pick a different page below.</p>
    <div class="preview-switches" role="group" aria-label="Choose a decoy">{templates}</div>
    <code id="decoy-setting">COPYBLOCK_RESPONSE=Decoy &nbsp; COPYBLOCK_DECOY=Notice</code>
    <iframe title="Decoy preview" id="preview-page" sandbox="" loading="lazy"></iframe>
    <p class="fine"><b>Show your brand first?</b> Choose one landing address for your approved public HTML. Other protected pages still show the decoy.</p>
    <div class="tools"><a href="collective.html">Branding and response settings</a><a href="../dist/install.html">Customise the install prompt</a></div>
    </section><template id="gallery">{html.escape(catalogue, quote=False)}</template>'''

def article(name):
    label, source, title, files = pages[name]
    markdown = MarkdownIt("commonmark", {"html":False,"highlight":snippet}).enable("table")
    body = markdown.render(Path(source).read_text(encoding="utf8"))
    body = re.sub(r'^<h1>.*?</h1>\s*', "", body)
    body = body.replace("<pre data-snippet>", "").replace("</pre></div></pre>", "</pre></div>")
    body = body.replace("<table>", '<div class="scroll" tabindex="0"><table>').replace("</table>", "</table></div>")
    def link(match):
        if "://" in match[1] or match[1].startswith(("/", "#")):
            return match[0]
        path = posixpath.normpath(posixpath.join(posixpath.dirname(source), match[1]))
        for key, entry in pages.items():
            if entry[1] == path:
                return f'href="{key}.html"'
        return f'href="../{path}"'
    body = re.sub(r'href="([^"]+\.(?:md|json))"', link, body)
    toc = []
    def section(match):
        text = match[1]
        anchor = re.sub(r"[^a-z0-9]+", "-", html.unescape(text).lower().replace("/", "")).strip("-")
        toc.append(f'<a href="#{anchor}">{text}</a>')
        return f'<h2 id="{anchor}">{text}</h2>'
    body = re.sub(r"<h2>(.*?)</h2>", section, body)
    if files:
        links = "".join(f'<a class="package" download href="../dist/{file}">{svg("download")}{caption}</a>' for file,caption in files)
        body = body.replace("</p>", f'</p><div class="packages">{links}</div>', 1)
    if name in frameworks:
        filename = f"{name}/install.json"
        recipe = html.escape(Path(filename).read_text(encoding="utf8").rstrip())
        links = f'''<div class="reader-tabs" aria-label="Guide format"><a href="#guide" data-reader="guide" aria-current="page">Setup guide</a>
            <a href="#recipe" data-reader="recipe">{svg("dotnet")} Agent JSON</a></div>'''
        body = f'''{links}<div id="human-guide">{body}</div><section id="recipe" aria-label="Machine-readable installation instructions">
            <p>Use this file with <a href="agents.html">the agent instructions</a>. It lists prerequisites, package names, installation steps and rollback.</p>
            <a href="../{filename}" download>Download install.json</a>
            <div class="snippet"><div class="copyline">{filename}
            <button class="copy" type="button">{svg("copy")}<span aria-live="polite">Copy JSON</span></button></div>
            <pre tabindex="0"><code>{recipe}</code></pre></div></section>'''
    if name == "agents":
        links = '<div class="tools agent-files"><a href="../dist/install.md">Release instructions</a><a href="../dist/install.json">Manifest</a><a href="../agent/recipe.schema.json">Schema</a></div>'
        body = body.replace("</p>", f"</p>{links}", 1)
    label = "Install" if name == "quickstart" or name in frameworks else "Reference"
    return f'''<div class="read"><div><header class="lead"><div class="eyebrow">{label}</div><h1>{title}</h1></header>
    <article class="article">{body}</article></div><nav class="toc" aria-label="On this page">
    <strong>On this page</strong>{"".join(toc)}</nav></div>'''

def readme_preview():
    """Render the same README offline, with local links to the packaged guides."""
    source = Path("README.md").read_text(encoding="utf8")
    body = MarkdownIt("commonmark", {"html": True}).enable("table").render(source)
    body = re.sub(r"<h2>([^<]+)</h2>", lambda m: '<h2 id="' + m[1].lower().replace(" ", "-") + '">' + m[1] + '</h2>', body)
    body = body.replace('src="docs/mark.svg"', 'src="mark.svg"')
    body = body.replace("<table>", '<div class="table"><table>').replace("</table>", "</table></div>")
    for key, (_, path, _, _) in pages.items():
        body = body.replace(f'href="{path}"', f'href="{key}.html"')
        body = body.replace(f'href="{path}#', f'href="{key}.html#')
    body = body.replace('href="docs/README.md"', 'href="index.html"')
    for framework in frameworks:
        body = body.replace(f'href="{framework}/install.json"', f'href="{framework}.html#recipe"')
    body = re.sub(r'href="([^"]+\.json)"', r'href="../\1"', body)
    body = re.sub(r'href="([^"]+\.md)"', r'href="../\1"', body)
    page = """<!doctype html><html lang="en-GB"><head><meta charset="utf-8">
    <meta name="viewport" content="width=device-width,initial-scale=1"><title>Copyblock | README</title>
    <link rel="icon" href="mark.svg"><style>
    :root{color-scheme:light dark;--bg:#fff;--ink:#1f2328;--line:#d1d9e0;--code:#f6f8fa;--link:#0969da}
    @media(prefers-color-scheme:dark){:root{--bg:#0d1117;--ink:#f0f6fc;--line:#3d444d;--code:#151b23;--link:#6cb6ff}}
    *{box-sizing:border-box}body{margin:0;color:var(--ink);background:var(--bg);font:16px/1.55 -apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif}
    main{max-width:910px;margin:28px auto;border:1px solid var(--line);border-radius:8px}
    nav{display:flex;flex-wrap:wrap;gap:16px;font-size:14px;font-weight:600;padding:16px 24px;border-bottom:1px solid var(--line)}
    nav b{margin-right:auto}article{padding:24px clamp(18px,4vw,38px);overflow-wrap:anywhere}
    h1,h2{font-weight:630;border-bottom:1px solid var(--line);padding-bottom:.3em;line-height:1.25;scroll-margin-top:22px}
    h1{margin:0;font-size:2em}h1 img{vertical-align:middle;margin-right:3px}h2{font-size:1.5em;margin-top:1.3em}
    a{color:var(--link);text-decoration:underline;text-underline-offset:3px}a:hover{text-decoration-thickness:2px}
    code{font:85%/1.5 ui-monospace,Consolas,monospace}pre,:not(pre)>code{background:var(--code);border-radius:6px}
    :not(pre)>code{padding:.18em .35em}pre{padding:16px;white-space:pre-wrap;overflow-wrap:anywhere}
    ol{padding-left:1.8em}li+li{margin-top:6px}table{border-collapse:collapse;width:100%}
    th,td{text-align:left;border:1px solid var(--line);padding:8px 13px;vertical-align:top}tr:nth-child(2n){background:var(--code)}
    @media(max-width:660px){main{margin:0;border:0}th,td{font-size:14px;padding:8px}nav{padding:14px 18px}}
    </style></head><body><main><nav><b>README.md</b><a href="index.html">Guides</a><a href="../dist/install.html">Install with AI</a></nav>
    <article>""" + body + "</article></main></body></html>"
    Path("docs/readme.html").write_text(page, encoding="utf8")

def docs():
    readme_preview()
    content_by_page = {name: landing() if name == "index" else article(name) for name in pages}
    results = []
    for name, (label, _, _, _) in pages.items():
        page_label = html.escape(frameworks.get(name, label))
        results.append(f'<a href="{name}.html"><b>{page_label}</b>{svg("arrow")}</a>')
        for anchor, caption in re.findall(r'<h2 id="([^"]+)">(.*?)</h2>', content_by_page[name]):
            results.append(f'<a href="{name}.html#{anchor}"><small>{page_label}</small><span>{caption}</span></a>')
        if name in frameworks:
            results.append(f'<a href="{name}.html#recipe"><small>{page_label}</small><span>Agent JSON</span></a>')
    finder = f'''<dialog id="finder" aria-label="Search documentation">
        <div class="find-field">{svg("search")}<input id="find" type="search" placeholder="Search guides and topics" aria-label="Search guides and topics" autocomplete="off">
        <button type="button" aria-label="Close search" id="dismiss">{svg("plus")}</button></div>
        <div id="matches">{"".join(results)}<p hidden role="status">No matching topics. Try “WordPress” or “rollback”.</p></div></dialog>'''
    for current, (title, source, _, _) in pages.items():
        nav = ""
        mobile = ""
        for key, entry in pages.items():
            if key in labels:
                nav += f"<h2>{labels[key]}</h2>"
            active = ' aria-current="page"' if key == current else ""
            line = f'<a class="chapter" href="{key}.html"{active}>{svg(key)}{html.escape(entry[0])}</a>'
            nav += line
            mobile += line
        content = content_by_page[current]
        full = f'''<!doctype html><html lang="en-GB"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1"><title>{html.escape(title)} | Copyblock guides</title>
        <link rel="icon" href="mark.svg"><link rel="stylesheet" href="guide.css"><script src="guide.js" defer></script></head>
        <body id="top"><a class="skip" href="#guide">Skip to content</a>
        <header class="bar"><div class="row"><a class="brand" href="index.html"><img src="mark.svg" width="44" height="36" alt="">Copyblock<b>.</b></a>
        <a class="tag" href="index.html">Docs</a>
        <button id="search-open" type="button" aria-haspopup="dialog" aria-label="Search guides">{svg("search")}<span>Search guides</span><kbd>/</kbd></button>
        <a href="readme.html" class="readme-link">README</a>
        <details class="mobile"><summary>Menu {svg("plus")}</summary><nav aria-label="Mobile guides">{mobile}</nav></details>
        <a class="action" href="../{source}" aria-label="Read Markdown source">Markdown {svg("arrow")}</a></div></header>{finder}
        <div class="layout"><nav class="side" aria-label="All guides">{nav}<div class="build-tag"><a href="{project_url}">View on GitHub</a><br><code>{version}</code></div></nav>
        <main id="guide">{content}<footer class="bottom"><a href="#top">Back to top {svg("up")}</a>
        <a href="{"operations" if current != "operations" else "index"}.html">{"Rollout guide" if current != "operations" else "All guides"} {svg("arrow")}</a></footer></main>
        </div></body></html>'''
        Path(f"docs/{current}.html").write_text(full, encoding="utf8")

def run(*args):
    subprocess.run(args, check=True)

def archive(file, entries):
    with ZipFile(dist / file, "w", compression=ZIP_DEFLATED, compresslevel=9) as output:
        for source, dest in entries:
            output.write(source, dest)

def files(folder, names):
    return [f"{folder}/{name}" for name in names.split()]

react_files = files("react", "README.md index.js index.d.ts package.json lib/host.js lib/request.js lib/response.js")
linux_npm_files = files("linux/npm", "README.md package.json copyblock-linux.js SHA256SUMS.txt")
wp_files = files("wordpress/copyblock", "copyblock.php settings.php settings.css uninstall.php")
rs_files = files("rust", "Cargo.toml README.md examples/portfolio.rs src/lib.rs")

# The same allowlist controls what the build sees and what ships as source.
# In particular, never copy an existing dist, generated agent manifest or local configuration.
sources = [
    ".gitignore", "build.py", "LICENSE.md", "README.md", "MODULES.md", "SECURITY.md", "INSTALL.md", "QUICKSTART.md",
    "protocol.md", "operations.md", "host.md", "collective.md",
    *files("linux", ".gitattributes README.md package_host.py install-systemd.sh copyblock-host.service"),
    *linux_npm_files,
    *files("agent", "entry.md recipe.schema.json detect.py setup.html"),
    *files("docs", "README.md guide.css guide.js mark.svg"),
    *files("docs/fonts", "dm-serif-display-400-normal.woff2 dm-serif-display-400-italic.woff2 dm-serif-display-LICENSE.txt manrope-LICENSE.txt manrope-wght-normal.woff2"),
    *files("dotnet", "README.md Directory.Build.props Copyblock.slnx Shared/DetectionRelease.cs Shared/HttpDecision.cs"),
    *files("dotnet/Copyblock.Captcha", "Copyblock.Captcha.csproj CheckPage.cs Puzzle.cs SymbolChallenge.cs README.md"),
    *files("dotnet/Copyblock.Engine", "Copyblock.Engine.csproj README.md VisitorGate.cs VisitorOptions.cs BrowserAdmission.cs CrawlerDetection.cs ReadingSessions.cs DetectionResponse.cs DecoyTemplates.cs CollectiveUpdates.cs"),
    *files("dotnet/Copyblock.AspNetCore", "Copyblock.AspNetCore.csproj CopyblockExtensions.cs"),
    *files("dotnet/Copyblock.Host", "Copyblock.Host.csproj Program.cs"),
    *files("dotnet/Copyblock.Collective", "Copyblock.Collective.csproj Program.cs README.md"),
    *files("dotnet/Showcase", "Showcase.csproj Program.cs"),
    *files("dotnet/Sample", "Sample.csproj Program.cs"),
    *recipes, *react_files, *wp_files, "wordpress/README.md", *rs_files,
    *[path for name, source in adapters.items() for path in (f"{name}/{source}", f"{name}/README.md")],
]

def copy_input(source, destination):
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, destination)

def stage_inputs():
    for path in sources:
        copy_input(root / path, workspace / path)
    os.chdir(workspace)
    dist.mkdir(exist_ok=True)
    if json.loads(Path("react/package.json").read_text(encoding="utf8"))["version"] != version:
        raise ValueError("Align react/package.json with dotnet/Directory.Build.props.")
    shutil.copyfile("LICENSE.md", "react/LICENSE.md")

def install_files(zipped):
    """Pin the website instructions and manifest to the same bytes as the offline installer."""
    digest = hashlib.sha256(zipped.read_bytes()).hexdigest()
    url = f"{public_origin}/downloads/{zipped.name}"
    metadata = {
        "schemaVersion": 1, "version": version, "instructions": f"{public_origin}/install.md",
        "kit": {"url":url, "sha256":digest, "bytes":zipped.stat().st_size, "root":"copyblock-ai/"},
        "pathsRelativeTo":"kit.root", "start":"INSTALL.md", "schema":"agent/recipe.schema.json",
        "checksums":"dist/SHA256SUMS.txt", "adapters": {}
    }
    rows = ["| Server | JSON | Guide |", "| --- | --- | --- |"]
    for name, label in frameworks.items():
        filename = f"{name}/install.json"
        recipe = json.loads(Path(filename).read_text(encoding="utf8"))
        if (recipe["id"] != name or sorted(recipe["packages"]) != sorted(file for file, _ in pages[name][3])
                or recipe["defaults"] != {"mode":"Observe", "response":"Forbidden", "puzzle":"Symbols",
                                          "decoy":"Notice", "branding":False, "collective":False,
                                          "reporting":False, "training":False, "deploy":False}):
            raise ValueError(f"Update {filename} to match the packaged files.")
        guide = f'{name}/{recipe["guide"]}'
        metadata["adapters"][name] = {"recipe":filename, "guide":guide, "requiresHost":recipe["requiresHost"]}
        rows.append(f"| {label} | `{filename}` | `{guide}` |")
    entry = Path("agent/entry.md").read_text(encoding="utf8")
    for key, value in {"URL":url, "HASH":digest, "VERSION":version, "ROUTES":"\n".join(rows)}.items():
        entry = entry.replace("{{"+key+"}}", value)
    (dist/"install.md").write_text(entry, encoding="utf8")
    (dist/"install.json").write_text(json.dumps(metadata, indent=2)+"\n", encoding="utf8")
    github_entry = entry.replace(url, f"{release}/{zipped.name}").replace(
        "reject redirects to a different origin", "allow only HTTPS redirects to GitHub’s release-assets.githubusercontent.com download host").replace(
        f"{public_origin}/install.json", f"{project_url}/blob/v{version}/agent/release.json")
    Path("agent/start.md").write_text(github_entry, encoding="utf8")
    metadata["instructions"] = f"https://raw.githubusercontent.com/SamPotts1996/Copyblock/v{version}/agent/start.md"
    metadata["kit"]["url"] = f"{release}/{zipped.name}"
    Path("agent/release.json").write_text(json.dumps(metadata, indent=2)+"\n", encoding="utf8")
    return digest

def ai_setup():
    """Keep the setup page independent of the source tree by embedding the pinned archive."""
    entries = ["LICENSE.md", "SECURITY.md", "INSTALL.md", "agent/detect.py", "agent/recipe.schema.json", *recipes, "host.md", "linux/README.md", "linux/npm/README.md", "operations.md",
               *[f"{name}/README.md" for name in frameworks], "collective.md",
               "dist/SHA256SUMS.txt", *["dist/"+name for name in packages]]
    archive(agent_kit, [(name, "copyblock-ai/"+name) for name in entries])
    def encode(path):
        return base64.b64encode(Path(path).read_bytes()).decode("ascii")
    zipped = dist / agent_kit
    digest = install_files(zipped)
    text = Path("agent/setup.html").read_text(encoding="utf8")
    fonts = Path("docs/fonts")
    variables = {
        "MARK": Path("docs/mark.svg").read_text(encoding="utf8").replace("<svg ", '<svg aria-hidden="true" '),
        "SANS": encode(fonts / "manrope-wght-normal.woff2"),
        "SERIF": encode(fonts / "dm-serif-display-400-normal.woff2"),
        "ITALIC": encode(fonts / "dm-serif-display-400-italic.woff2"),
        "SIZE": str(round(zipped.stat().st_size / 1000)),
        "DATA": encode(zipped), "KIT": agent_kit,
        "HASH": digest,
    }
    for key, value in variables.items():
        text = text.replace("{{"+key+"}}", value)
    licences = "\n".join((fonts / file).read_text(encoding="utf8") for file in
                         ["manrope-LICENSE.txt", "dm-serif-display-LICENSE.txt"])
    text = text.replace("</head>", '<script type="text/plain" id="font-licences">'+html.escape(licences)+'</script></head>')
    (dist / "install.html").write_text(text, encoding="utf8")

def check_package_contents():
    """Stop if a package adds build hooks, extra files or a different dependency graph."""
    licence = Path("LICENSE.md").read_bytes()
    for filename, dependency in ((gate, "Copyblock.Engine"), (engine, "Copyblock.Captcha"), (captcha, None)):
        name = filename.removesuffix(f".{version}.nupkg")
        with ZipFile(dist / filename) as archive_file:
            entries = archive_file.namelist()
            expected = {"_rels/.rels", "[Content_Types].xml", "LICENSE.md", "README.md",
                        f"{name}.nuspec", f"lib/net10.0/{name}.dll"}
            metadata = [path for path in entries if re.fullmatch(
                r"package/services/metadata/core-properties/(?:nuget|[0-9a-fA-F]{32})\.psmdcp", path)]
            if (len(metadata) != 1 or len(entries) != len(expected) + 1 or
                    set(entries) != expected.union(metadata) or archive_file.read("LICENSE.md") != licence):
                raise ValueError(f"Unexpected contents in {filename}.")
            manifest = ElementTree.fromstring(archive_file.read(f"{name}.nuspec"))
            deps = [(node.get("id"), node.get("version")) for node in manifest.findall(".//{*}dependency")]
            if (manifest.findtext(".//{*}id") != name or manifest.findtext(".//{*}version") != version
                    or deps != ([(dependency, version)] if dependency else [])):
                raise ValueError(f"Unexpected package identity or dependencies in {filename}.")
    check_npm(dist / react, "@copyblock/react", {
        "package/" + path.removeprefix("react/"): Path(path) for path in [*react_files, "react/LICENSE.md"]
    })

def check_npm(archive_file, name, expected):
    with tarfile.open(archive_file, "r:gz") as package:
        if len(package.getmembers()) != len(expected) or set(package.getnames()) != set(expected):
            raise ValueError("Unexpected npm package contents.")
        for member in package.getmembers():
            if not member.isfile() or package.extractfile(member).read() != expected[member.name].read_bytes():
                raise ValueError(f"Unexpected npm module or link in {member.name}.")
        manifest = json.loads(expected["package/package.json"].read_bytes())
        if manifest.get("name") != name or manifest.get("version") != version or manifest.get("scripts"):
            raise ValueError("Unexpected npm package identity, version or lifecycle scripts.")

def pack_linux_npm():
    """Package the downloader against published hashes, independent of local rebuilds."""
    output = root / "dist/linux" / version
    output.mkdir(parents=True, exist_ok=True)
    filename = f"copyblock-linux-host-{version}.tgz"
    with TemporaryDirectory(dir=output) as temporary:
        stage = Path(temporary) / "package"
        stage.mkdir()
        for path in [*linux_npm_files, "LICENSE.md"]:
            (stage / Path(path).name).write_bytes((root / path).read_bytes().replace(b"\r\n", b"\n"))
        manifest = json.loads((stage / "package.json").read_bytes())
        if (manifest.get("name") != "@copyblock/linux-host" or manifest.get("version") != version
                or manifest.get("dependencies") or manifest.get("optionalDependencies") or manifest.get("scripts")):
            raise ValueError("Expected the dependency-free Linux downloader for this release.")
        names = {f"copyblock-host-{version}-{target}.tar.gz" for target in TARGETS}
        lines = (stage / "SHA256SUMS.txt").read_text(encoding="ascii").splitlines()
        if (len(lines) != len(names) or {line[66:] for line in lines} != names
                or any(not re.fullmatch("[a-f0-9]{64}  ", line[:66]) for line in lines)):
            raise ValueError("Update linux/npm/SHA256SUMS.txt from the four published Linux archives.")
        run(shutil.which("npm.cmd" if os.name=="nt" else "npm") or "npm", "pack", str(stage),
            "--ignore-scripts", "--offline", "--pack-destination", temporary)
        archive_file = Path(temporary) / filename
        check_npm(archive_file, manifest["name"], {"package/" + p.name: p for p in stage.iterdir()})
        print(archive_file.replace(output / filename))

def pack_modules(assemble=False):
    if not assemble:
        for project in ("Copyblock.Captcha", "Copyblock.Engine", "Copyblock.AspNetCore"):
            run("dotnet", "pack", "dotnet/"+project, "-c", "Release", "-o", "dist", "-p:DebugType=None")
        run("dotnet", "build", "dotnet/Copyblock.Host", "-c", "Release", "-o", "dotnet/Copyblock.Host/obj/portable",
            "-p:DebugType=None", "-p:UseAppHost=false")
        with TemporaryDirectory(dir=dist) as stage:
            for source in [*react_files, "react/LICENSE.md"]:
                copy_input(source, Path(stage) / source.removeprefix("react/"))
            run(shutil.which("npm.cmd" if os.name=="nt" else "npm") or "npm", "pack", str(Path(stage).resolve()),
                "--ignore-scripts", "--offline", "--pack-destination", "dist")
    check_package_contents()
    binaries = "Copyblock.Host.dll Copyblock.Host.deps.json Copyblock.Host.runtimeconfig.json Copyblock.Host.staticwebassets.endpoints.json Copyblock.Captcha.dll Copyblock.Engine.dll"
    archive(host, [("dotnet/Copyblock.Host/obj/portable/"+item,item) for item in binaries.split()] +
            [("host.md","README.md"), ("LICENSE.md","LICENSE.md")])
def package(assemble):
    pack_modules(assemble)
    if not assemble:
        run("dotnet", "build", "dotnet/Copyblock.Collective", "-c", "Release", "-p:DebugType=None")
    archive(wp, [(p,p.removeprefix("wordpress/")) for p in wp_files]+[("wordpress/README.md","copyblock/README.md")])
    with TemporaryDirectory(dir=dist) as stage:
        manifest = Path(stage) / "Cargo.toml"
        manifest.write_text(Path("rust/Cargo.toml").read_text(encoding="utf8").replace('"../LICENSE.md"', '"LICENSE.md"'), encoding="utf8")
        archive(rust, [(manifest if p == "rust/Cargo.toml" else p, p.replace("rust/","copyblock-axum/")) for p in rs_files]
                + [("LICENSE.md", "copyblock-axum/LICENSE.md")])
    for name, source in adapters.items():
        paths = [f"{name}/{source}", f"{name}/README.md"]
        archive(archives[name], [(path, "copyblock-"+path) for path in paths] +
                [("LICENSE.md", f"copyblock-{name}/LICENSE.md"), (f"{name}/install.json", f"copyblock-{name}/install.json"),
                 *[(ref,ref) for ref in ["host.md","operations.md","collective.md","agent/recipe.schema.json"]]])
    hashes = [hashlib.sha256((dist / f).read_bytes()).hexdigest()+"  "+f for f in packages]
    (dist / "SHA256SUMS.txt").write_text("\n".join(hashes)+"\n", encoding="ascii")
    ai_setup()
    generated = [
        "react/LICENSE.md", "docs/readme.html", "agent/start.md", "agent/release.json",
        "dist/install.md", "dist/install.json", "dist/install.html", "dist/"+agent_kit,
        *[f"docs/{name}.html" for name in pages],
        *["dist/"+filename for filename in [*packages,"SHA256SUMS.txt"]],
    ]
    archive(bundle, [(p, "copyblock/"+p) for p in [*sources, *generated]])
    print((dist / bundle).resolve())

if __name__ == "__main__":
    from linux.package_host import TARGETS, build_linux

    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--linux", nargs="?", const="all", choices=("all", *TARGETS),
                      help="Build self-contained Linux Host archives for one or all architectures.")
    mode.add_argument("--linux-npm", action="store_true", help="Pack the Linux downloader using the pinned release checksums.")
    mode.add_argument("--packages", action="store_true", help="Build just NuGet, npm and the local Host.")
    mode.add_argument("--docs", action="store_true", help="Generate the staged guides only.")
    mode.add_argument("--assemble", action="store_true", help="Reuse staged packages and Host binaries.")
    args = parser.parse_args()
    if args.linux_npm:
        pack_linux_npm()
        raise SystemExit(0)
    if args.linux:
        build_linux(root, version, sources, args.linux)
        raise SystemExit(0)
    stage_inputs()
    if args.packages:
        pack_modules()
        print(dist.resolve())
    else:
        from markdown_it import MarkdownIt
        from pygments import highlight
        from pygments.formatters import HtmlFormatter
        from pygments.lexers import get_lexer_by_name
        from pygments.util import ClassNotFound
        docs()
        if not args.docs:
            package(args.assemble)
