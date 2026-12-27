"""Builds the installers into dist/: python packaging/build.py 1.0.1 [win-x64 linux-x64 osx-arm64 osx-x64]

Needs the .NET 10 SDK. The Windows installer also needs Inno Setup 6 and can only be built on Windows;
the others build on any system. Nothing is signed with a developer certificate.
"""
import glob, gzip, hashlib, io, json, lzma, os, plistlib, re, shutil, struct, subprocess, sys, tarfile, time, zipfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIST = os.path.join(ROOT, "dist")
WORK = os.path.join(DIST, "work")
RIDS = ["win-x64", "linux-x64", "osx-arm64", "osx-x64"]
NAME, CLI = "EZmcp-Server", "EZmcpServer.Cli"
NOW = int(time.time())


def run(*cmd):
    r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode:
        sys.exit("failed: %s\n%s%s" % (" ".join(cmd), r.stdout[-3000:], r.stderr[-3000:]))
    return r.stdout


def read(path):
    with open(path, "rb") as f:
        return f.read()


def publish(rid, version):
    """Both programs go into one folder: they share the runtime, and the app looks for the command line beside itself."""
    out = os.path.join(WORK, rid, "app")
    for project in ("EZmcpServer.Cli", "EZmcpServer.App"):
        run("dotnet", "publish", "src/" + project, "-c", "Release", "-r", rid, "--self-contained", "true", "-o", out,
            "--artifacts-path", os.path.join(WORK, rid, "build"), "-p:Version=" + version, "-p:DebugType=none",
            "-p:SatelliteResourceLanguages=en", "--nologo")
    for symbols in glob.glob(os.path.join(out, "*.pdb")):  # the graphics libraries ship 100 MB of these
        os.remove(symbols)
    shutil.copy(os.path.join(ROOT, "LICENSE"), os.path.join(out, "LICENSE.txt"))
    with open(os.path.join(out, "THIRD-PARTY-NOTICES.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(notices(out, rid))
    return out


def notices(out, rid):
    """The licences of everything shipped, taken from the packages themselves."""
    cache = run("dotnet", "nuget", "locals", "global-packages", "--list").split(":", 1)[1].strip()
    packages = set()
    for deps in glob.glob(os.path.join(out, "*.deps.json")):
        for key, lib in json.loads(read(deps))["libraries"].items():
            if lib["type"] in ("package", "runtimepack"):
                packages.add(tuple(key.replace("runtimepack.", "", 1).lower().split("/")))
    text, missing = ["EZmcp-Server includes the following components."], []
    for name, version in sorted(packages):
        folder = os.path.join(cache, name, version)
        spec = read(os.path.join(folder, name + ".nuspec")).decode("utf-8-sig") if os.path.isdir(folder) else ""
        licence = re.search(r"<license [^>]*>([^<]+)</license>", spec)
        link = re.search(r"<(?:projectUrl|licenseUrl)>([^<]+)<", spec)
        owner = re.search(r"<copyright>([^<]+)<", spec) or re.search(r"<authors>([^<]+)<", spec)
        files = [p for p in glob.glob(os.path.join(folder, "*")) if re.match(r"(licen[sc]e|third-?party|notice)", os.path.basename(p), re.I)]
        if not licence and not files:
            missing.append(name)
        text.append("=" * 78 + "\n%s %s\n%s\nLicence: %s\n%s" % (name, version, owner.group(1) if owner else "",
                    licence.group(1) if licence else "see below", link.group(1) if link else ""))
        text += [read(p).decode("utf-8-sig", "replace").replace("\r\n", "\n") for p in sorted(files)]
    if missing:
        sys.exit("no licence found for: " + ", ".join(missing))
    return "\n\n".join(text) + "\n"


def windows(app, version):
    places = [os.path.join(os.environ.get(v, ""), *p) for v, p in (("LOCALAPPDATA", ("Programs", "Inno Setup 6")),
              ("ProgramFiles(x86)", ("Inno Setup 6",)), ("ProgramFiles", ("Inno Setup 6",)))]
    iscc = shutil.which("iscc") or next((p for p in (os.path.join(d, "ISCC.exe") for d in places) if os.path.exists(p)), None)
    if not iscc:
        sys.exit("Inno Setup 6 is needed for the Windows installer")
    # a copy of the launcher under the name used in the help text
    shutil.copy(os.path.join(app, CLI + ".exe"), os.path.join(app, "ezmcp.exe"))
    base = "%s-%s-windows-x64-setup" % (NAME, version)
    run(iscc, "/Qp", "/DVersion=" + version, "/DApp=" + app, "/O" + DIST, "/F" + base, os.path.join(ROOT, "packaging", "windows.iss"))
    return base + ".exe"


def programs(rel):
    """Files that must be executable; Windows cannot record that, so it is set in the archive."""
    return os.path.basename(rel) in (NAME, CLI, "createdump")


def files(folder):
    for base, _, names in sorted(os.walk(folder)):
        for n in sorted(names):
            path = os.path.join(base, n)
            yield path, os.path.relpath(path, folder).replace(os.sep, "/")


def linux(app, version):
    lib = "usr/lib/ezmcp-server/"
    data = io.BytesIO()
    size, sums, folders = 0, [], set()
    with tarfile.open(fileobj=data, mode="w", format=tarfile.GNU_FORMAT) as tar:
        def add(name, content=b"", mode=0o644, kind=tarfile.REGTYPE, link=""):
            nonlocal size
            parts = name.split("/")
            for i in range(1, len(parts)):
                folder = "/".join(parts[:i])
                if folder not in folders:
                    folders.add(folder)
                    entry(tar, "./" + folder, b"", 0o755, tarfile.DIRTYPE)
            entry(tar, "./" + name, content, mode, kind, link)
            size += len(content)
            if kind == tarfile.REGTYPE:
                sums.append("%s  %s" % (hashlib.md5(content).hexdigest(), name))
        for path, rel in files(app):
            add(lib + rel, read(path), 0o755 if programs(rel) else 0o644)
        add("usr/bin/ezmcp", mode=0o777, kind=tarfile.SYMTYPE, link="../lib/ezmcp-server/" + CLI)
        add("usr/bin/ezmcp-server", mode=0o777, kind=tarfile.SYMTYPE, link="../lib/ezmcp-server/" + NAME)
        add("usr/share/icons/hicolor/256x256/apps/ezmcp-server.png", read(os.path.join(ROOT, "assets", "icon-256.png")))
        add("usr/share/doc/ezmcp-server/copyright", read(os.path.join(ROOT, "LICENSE")).replace(b"\r\n", b"\n"))
        add("usr/share/applications/ezmcp-server.desktop", (
            "[Desktop Entry]\nType=Application\nName=EZmcp-Server\nComment=Set up local LLMs and MCP servers\n"
            "Comment[zh_TW]=設定本地 LLM 與 MCP 伺服器\nExec=ezmcp-server\nIcon=ezmcp-server\nTerminal=false\n"
            "Categories=Development;Utility;\n").encode())
    icu = " | ".join("libicu%d" % v for v in (78, 77, 76, 74, 72, 70))
    control = ("Package: ezmcp-server\nVersion: %s\nArchitecture: amd64\nMaintainer: Kevin99872 <https://github.com/Kevin99872>\n"
               "Installed-Size: %d\nDepends: libc6, libgcc-s1, libstdc++6, ca-certificates, libssl3t64 | libssl3, %s, "
               "libx11-6, libice6, libsm6, libfontconfig1\nRecommends: libxcursor1, libxi6, libxrandr2\nSection: devel\nPriority: optional\n"
               "Homepage: https://github.com/Kevin99872/EZmcp-Server\nDescription: Set up local LLMs and MCP servers\n"
               " Desktop app and terminal interface that writes MCP and agent tool settings,\n picks models that fit the GPU and builds launch commands.\n"
               % (version, size // 1024 + 1, icu)).encode()
    head = io.BytesIO()
    with tarfile.open(fileobj=head, mode="w", format=tarfile.GNU_FORMAT) as tar:
        entry(tar, "./control", control)
        entry(tar, "./md5sums", ("\n".join(sums) + "\n").encode())
    name = "%s-%s-linux-x64.deb" % (NAME, version)
    with open(os.path.join(DIST, name), "wb") as f:
        f.write(b"!<arch>\n")
        for member, content in (("debian-binary", b"2.0\n"), ("control.tar.gz", gzip.compress(head.getvalue(), mtime=NOW)),
                                ("data.tar.xz", lzma.compress(data.getvalue(), preset=6))):
            f.write(("%-16s%-12d%-6d%-6d%-8s%-10d`\n" % (member, NOW, 0, 0, "100644", len(content))).encode())
            f.write(content + (b"\n" if len(content) % 2 else b""))
    return name


def entry(tar, name, content=b"", mode=0o644, kind=tarfile.REGTYPE, link=""):
    info = tarfile.TarInfo(name)
    info.size, info.mode, info.type, info.linkname, info.mtime = len(content), mode, kind, link, NOW
    info.uname = info.gname = "root"
    tar.addfile(info, io.BytesIO(content) if kind == tarfile.REGTYPE else None)


def macos(app, version, rid):
    icons = b"".join(kind + struct.pack(">I", len(png) + 8) + png for kind, png in
                     ((b"ic08", read(os.path.join(ROOT, "assets", "icon-256.png"))), (b"ic10", read(os.path.join(ROOT, "assets", "icon-1024.png")))))
    plist = plistlib.dumps({
        "CFBundleName": NAME, "CFBundleDisplayName": NAME, "CFBundleIdentifier": "io.github.kevin99872.ezmcp-server",
        "CFBundleExecutable": NAME, "CFBundleIconFile": "icon", "CFBundlePackageType": "APPL", "CFBundleVersion": version,
        "CFBundleShortVersionString": version, "LSMinimumSystemVersion": "14.0", "NSHighResolutionCapable": True,
        "LSApplicationCategoryType": "public.app-category.developer-tools", "CFBundleDevelopmentRegion": "en",
        "CFBundleLocalizations": ["en", "zh-Hant"]})
    name = "%s-%s-macos-%s.zip" % (NAME, version, rid.split("-")[1])
    contents = NAME + ".app/Contents/"
    with zipfile.ZipFile(os.path.join(DIST, name), "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        def add(path, content, mode=0o644):
            info = zipfile.ZipInfo(path, time.localtime(NOW)[:6])
            info.create_system, info.external_attr, info.compress_type = 3, (0o100000 | mode) << 16, zipfile.ZIP_DEFLATED
            z.writestr(info, content)
        add(contents + "Info.plist", plist)
        add(contents + "PkgInfo", b"APPL????")
        add(contents + "Resources/icon.icns", b"icns" + struct.pack(">I", len(icons) + 8) + icons)
        for path, rel in files(app):
            add(contents + "MacOS/" + rel, read(path), 0o755 if programs(rel) else 0o644)
    return name


def package(rid, version):
    app = publish(rid, version)
    return windows(app, version) if rid.startswith("win") else linux(app, version) if rid.startswith("linux") else macos(app, version, rid)


def main():
    if len(sys.argv) < 2 or not re.fullmatch(r"\d+\.\d+\.\d+", sys.argv[1]):
        sys.exit(__doc__)
    version, rids = sys.argv[1], sys.argv[2:] or RIDS
    if set(rids) - set(RIDS):
        sys.exit("unknown target; choose from " + " ".join(RIDS))
    shutil.rmtree(WORK, ignore_errors=True)
    os.makedirs(WORK)
    with ThreadPoolExecutor(2) as pool:
        names = list(pool.map(lambda r: package(r, version), rids))
    with open(os.path.join(DIST, "SHA256SUMS.txt"), "w", newline="\n") as f:
        for path in sorted(glob.glob(os.path.join(DIST, "%s-%s-*" % (NAME, version)))):
            content = read(path)
            f.write("%s  %s\n" % (hashlib.sha256(content).hexdigest(), os.path.basename(path)))
            if os.path.basename(path) in names:
                print("%-46s %6.1f MB" % (os.path.basename(path), len(content) / 1e6))


main()
