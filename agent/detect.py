"""Print local framework hints. Usage: python detect.py /path/to/website"""
import json
import os
from pathlib import Path
import re
import stat
import sys


SKIP = set("""
node_modules vendor bower_components target bin obj build out release
coverage cache tmp temp uploads backups secrets credentials private logs __pycache__
venv generated artifacts publish wp-admin wp-includes
""".split())
MAX_DEPTH, MAX_ENTRIES, MAX_BYTES = 7, 12000, 8 * 1024 * 1024


def identify(root):
    results, limits = [], set()
    pending = [(root, 0)]
    entries, budget = 0, MAX_BYTES

    def report(path, stack, evidence):
        results.append(dict(path=path.relative_to(root).as_posix(), stack=stack, evidence=evidence))

    def read(path, size=256 * 1024):
        nonlocal budget
        if budget < size:
            limits.add("byte budget")
            return ""
        with path.open("rb") as stream:
            data = stream.read(size)
        budget -= len(data)
        if len(data) == size:
            limits.add("partial manifest or header")
        return data.decode("utf-8-sig", "replace")

    while pending and entries < MAX_ENTRIES:
        folder, depth = pending.pop(0)
        files, dirs = {}, {}
        try:
            with os.scandir(folder) as children:
                for child in children:
                    entries += 1
                    if entries >= MAX_ENTRIES:
                        limits.add("entry limit")
                        break
                    name = child.name.lower()
                    if name.startswith(".") or name in SKIP:
                        continue
                    info = child.stat(follow_symlinks=False)
                    if getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                        continue
                    if stat.S_ISDIR(info.st_mode):
                        dirs[name] = Path(child.path)
                    elif stat.S_ISREG(info.st_mode):
                        files[name] = Path(child.path)
        except OSError:
            limits.add("unreadable directory")
            continue
        if ("install.md" in files and "dist" in dirs) or (
            "dotnet" in dirs and "react" in dirs and "wordpress" in dirs and "protocol.md" in files
        ):
            continue
        dirs.pop("dist", None)
        if depth < MAX_DEPTH:
            pending.extend((path, depth + 1) for path in dirs.values())
        elif dirs:
            limits.add("depth limit")
        if "wp-settings.php" in files and "wp-load.php" in files:
            report(files["wp-settings.php"], "wordpress", "WordPress core files present")
        for name, path in files.items():
            try:
                if name == "package.json":
                    package = json.loads(read(path))
                    deps = {}
                    for group in ("peerDependencies", "devDependencies", "dependencies"):
                        deps.update(package.get(group, {}))
                    if "react" in deps or "express" in deps:
                        react = "React declared" if "react" in deps else "React absent here"
                        express = "Express absent here"
                        if "express" in deps:
                            express = "Express 5 declared" if re.match(r"^[~^]?5(?:\.|$)", str(deps["express"])) else "check Express version"
                        report(path, "node", f"{react}, {express}")
                elif name in ("pyproject.toml", "requirements.txt", "pipfile", "asgi.py", "wsgi.py", "manage.py"):
                    source = re.sub(r"(?m)#.*$", "", read(path))
                    python = sorted(set(re.findall(r"\b(flask|django|fastapi|starlette)\b", source.lower())))
                    if python or name in ("asgi.py", "wsgi.py"):
                        report(path, "python", f"{', '.join(python) or name}, confirm WSGI or ASGI entry point")
                elif name in ("gemfile", "config.ru"):
                    source = re.sub(r"(?m)#.*$", "", read(path))
                    gems = sorted(set(re.findall(r"\b(rails|rack|sinatra)\b", source.lower())))
                    if gems or name == "config.ru":
                        report(path, "ruby", f"{', '.join(gems) or name}, confirm Rack 3 entry point")
                elif name == "go.mod":
                    report(path, "go", "Go module, confirm a net/http or chi server")
                elif name.endswith(".csproj"):
                    xml = re.sub(r"<!--.*?-->", "", read(path), flags=re.S)
                    if re.search(r'\bMicrosoft\.NET\.Sdk\.Web\b', xml, re.I):
                        ten = re.search(r"<TargetFrameworks?>[^<]*\bnet10\.0\b", xml, re.I)
                        report(path, "aspnetcore", "Web SDK with net10.0" if ten else "Web SDK, confirm target framework")
                elif name == "cargo.toml":
                    cargo = re.sub(r"(?m)#.*$", "", read(path))
                    axum = re.search(r"(?m)^\s*axum\s*=\s*(\{[^}]*\}|[^}\n]*)", cargo)
                    table = re.search(r"(?m)^\s*\[[^\]]*dependencies\.axum\]([^\[]*)", cargo)
                    if axum or table:
                        value = (axum or table)[1]
                        version = re.search(r"""(?:^|version\s*=\s*)["'][~^=]?0\.8(?:\.|["'])""", value)
                        report(path, "rust", "Axum 0.8 declared" if version else "Axum declared, confirm resolved version")
                elif name == "style.css" and re.search(r"(?im)^[ \t/*]*Theme Name:", read(path, 8192)):
                    report(path, "wordpress", "Theme only, confirm a WordPress installation")
                elif name == folder.name.lower() + ".php" and not re.search("config|secret|credent|password|token|private|key", name):
                    if re.search(r"(?im)^[ \t/*]*Plugin Name:", read(path, 8192)):
                        report(path, "wordpress", "Plugin only, confirm a WordPress installation")
            except (OSError, ValueError, TypeError, AttributeError, RecursionError):
                limits.add("unreadable manifest")
    return {"candidates": sorted(results, key=lambda item: item["path"]), "limits": sorted(limits),
            "note": "Hints only. In monorepos trace the deployed server, workspace versions and actual routes. A manifest cannot establish hosting support."}


if __name__ == "__main__":
    base = Path(sys.argv[1] if len(sys.argv) == 2 else ".").absolute()
    try:
        info = base.lstat()
        if not stat.S_ISDIR(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise OSError
        print(json.dumps(identify(base), indent=2))
    except OSError:
        print(json.dumps({"error": "Choose a local checkout directory without symlinks or junctions."}))
        sys.exit(1)
