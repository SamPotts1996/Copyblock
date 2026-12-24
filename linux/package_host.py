"""Build a self-contained Linux Host with the same engine as the portable ZIP."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tarfile
from tempfile import TemporaryDirectory


TARGETS = ("linux-x64", "linux-arm64", "linux-musl-x64", "linux-musl-arm64")


def runtime_notices(data, app, rid, destination):
    assets = json.loads((data / "obj/Copyblock.Host/project.assets.json").read_text(encoding="utf-8-sig"))
    config = json.loads((app / "Copyblock.Host.runtimeconfig.json").read_text(encoding="utf8"))
    for framework in config["runtimeOptions"]["includedFrameworks"]:
        name, version = framework["name"], framework["version"]
        package = f"{name}.Runtime.{rid}"
        paths = (Path(folder) / package.lower() / version for folder in assets["packageFolders"])
        source = next(path for path in paths if path.is_dir())
        notices = {file.name.upper(): file for file in source.iterdir()}
        folder = destination / f"{package}-{version}"
        folder.mkdir(parents=True)
        for filename in ("LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"):
            shutil.copyfile(notices[filename], folder / filename)


def linux_permissions(entry):
    # Windows checkouts have no POSIX execute bits. Set them explicitly on extraction.
    if not (entry.isfile() or entry.isdir()):
        raise ValueError(f"Unexpected archive entry {entry.name}")
    entry.uid = entry.gid = 0
    entry.uname = entry.gname = "root"
    entry.mtime = 0
    executable = Path(entry.name).name in {"Copyblock.Host", "createdump", "install-systemd.sh"}
    entry.mode = 0o755 if entry.isdir() or executable else 0o644
    return entry


def package(source, output, version, rid):
    name = f"copyblock-host-{version}-{rid}"
    with TemporaryDirectory(dir=output) as temporary:
        work = Path(temporary)
        data, bundle = work / "build", work / name
        app = bundle / "app"
        subprocess.run([
            "dotnet", "publish", "dotnet/Copyblock.Host/Copyblock.Host.csproj",
            "-c", "Release", "-r", rid, "--self-contained", "true", "--nologo",
            "-p:DebugType=None", "-p:DebugSymbols=false", "-p:UseAppHost=true",
            "--artifacts-path", str(data), "-o", str(app)
        ], cwd=source, check=True)
        with (app / "Copyblock.Host").open("rb") as binary:
            header = binary.read(20)
        machine = 183 if rid.endswith("arm64") else 62
        if header[:6] != b"\x7fELF\x02\x01" or int.from_bytes(header[18:20], "little") != machine:
            raise ValueError(f"Expected a 64-bit Linux executable for {rid}")
        runtime_notices(data, app, rid, bundle / "licenses")
        for filename in ("LICENSE.md", "SECURITY.md", "operations.md", "collective.md", "protocol.md"):
            shutil.copyfile(source / filename, bundle / filename)
        for filename in ("README.md", "install-systemd.sh", "copyblock-host.service"):
            text = (source / "linux" / filename).read_text(encoding="utf8")
            (bundle / filename).write_text(text, encoding="utf8", newline="\n")
        archive = work / f"{name}.tar.gz"
        with tarfile.open(archive, "w:gz", compresslevel=6) as tar:
            tar.add(bundle, arcname=name, filter=linux_permissions)
        print(archive.replace(output / archive.name), flush=True)


def build_linux(root, version, sources, target):
    output = root / "dist/linux" / version
    output.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="copyblock-") as temporary:
        source = Path(temporary)
        for filename in sources:
            if filename.startswith(("dotnet/", "linux/")) or (filename.endswith(".md") and "/" not in filename):
                path = source / filename
                path.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(root / filename, path)
        for rid in TARGETS if target == "all" else (target,):
            package(source, output, version, rid)
    sums = []
    for current in TARGETS:
        archive = output / f"copyblock-host-{version}-{current}.tar.gz"
        if archive.is_file():
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            sums.append(f"{digest}  {archive.name}\n")
    (output / "SHA256SUMS.txt").write_text("".join(sums), encoding="ascii", newline="\n")
