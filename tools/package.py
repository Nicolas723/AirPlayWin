"""Builds a self-contained AirPlayWin distribution (and the installer, if Inno Setup is available).

    python tools/package.py            -> dist/AirPlayWin/ (portable folder) + dist/AirPlayWin-<ver>-portable.zip
    python tools/package.py --installer -> also dist/AirPlayWin-<ver>-setup.exe (needs Inno Setup 6)

Requirements on the build machine: MSYS2 UCRT64 (C:\\msys64) with the packages from the README,
.NET 10 SDK (dotnet on PATH or D:\\dotnet). The target PC needs nothing installed.
"""
import argparse
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MSYS = Path(r"C:\msys64")
UCRT = MSYS / "ucrt64"
DIST = ROOT / "dist"
APP = DIST / "AirPlayWin"
RUNTIME = APP / "runtime"

# GStreamer plugins used by the receiver (see renderers/*.c and the HLS / recording paths)
PLUGINS = [
    "coreelements", "app", "typefindfunctions", "playback", "autodetect",
    "audioconvert", "audioresample", "volume", "level", "audioparsers",
    "videoconvertscale", "videofilter", "videoparsersbad", "d3d11", "libav",
    "wasapi", "wasapi2", "isomp4", "mediafoundation",   # mediafoundation: re-encode for recording
    # AirPlay video (HLS / YouTube)
    "hls", "adaptivedemux2", "soup", "mpegtsdemux", "id3demux",
]
# loaded at runtime with g_module_open (not visible in import tables)
EXTRA_BIN = ["libsoup-3.0-0.dll"]
GIO_MODULES = ["libgioopenssl.dll"]   # TLS for https HLS segments


def run(cmd, **kw):
    print(">", " ".join(str(c) for c in cmd))
    subprocess.run(cmd, check=True, **kw)


def msys(script):
    env = dict(os.environ, MSYSTEM="UCRT64", CHERE_INVOKING="1")
    run([str(MSYS / "usr/bin/bash.exe"), "-lc", script], env=env, cwd=ROOT)


def dotnet():
    exe = shutil.which("dotnet")
    if exe:
        return exe
    alt = Path(r"D:\dotnet\dotnet.exe")
    if alt.exists():
        return str(alt)
    sys.exit("dotnet SDK not found")


def app_version():
    csproj = (ROOT / "src/AirPlayWin/AirPlayWin.csproj").read_text(encoding="utf-8")
    m = re.search(r"<Version>([^<]+)</Version>", csproj)
    return m.group(1) if m else "0.0.0"


def imports(path: Path):
    """DLL names imported by a PE file (via MSYS objdump)."""
    out = subprocess.run([str(UCRT / "bin/objdump.exe"), "-p", str(path)], capture_output=True, text=True, errors="replace").stdout
    return re.findall(r"DLL Name:\s*(\S+)", out)


def collect_dependencies(roots):
    """Transitive closure of MSYS DLLs needed by `roots` (system DLLs are skipped)."""
    seen, queue = {}, list(roots)
    while queue:
        f = queue.pop()
        for name in imports(f):
            key = name.lower()
            if key in seen:
                continue
            cand = UCRT / "bin" / name
            if cand.exists():
                seen[key] = cand
                queue.append(cand)
    return seen


def build_native():
    msys('cmake -S native/airplay_core -B build/native-release -G Ninja -DCMAKE_BUILD_TYPE=Release > /dev/null'
         ' && ninja -C build/native-release airplay_core'
         ' && strip --strip-unneeded build/native-release/airplay_core.dll')


def publish_app():
    if APP.exists():
        shutil.rmtree(APP)
    run([dotnet(), "publish", str(ROOT / "src/AirPlayWin"), "-c", "Release", "-r", "win-x64",
         "--self-contained", "true", "-p:DebugType=none", "-o", str(APP)])
    shutil.copy2(ROOT / "build/native-release/airplay_core.dll", APP / "airplay_core.dll")


def bundle_runtime():
    plugin_dir = RUNTIME / "lib/gstreamer-1.0"
    bin_dir = RUNTIME / "bin"
    gio_dir = RUNTIME / "lib/gio/modules"
    scanner_dir = RUNTIME / "libexec/gstreamer-1.0"
    for d in (plugin_dir, bin_dir, gio_dir, scanner_dir):
        d.mkdir(parents=True, exist_ok=True)

    roots = [APP / "airplay_core.dll"]
    for p in PLUGINS:
        src = UCRT / "lib/gstreamer-1.0" / f"libgst{p}.dll"
        if not src.exists():
            print(f"  ! plugin missing: {p}")
            continue
        shutil.copy2(src, plugin_dir / src.name)
        roots.append(src)
    for m in GIO_MODULES:
        src = UCRT / "lib/gio/modules" / m
        shutil.copy2(src, gio_dir / m)
        roots.append(src)
    scanner = UCRT / "libexec/gstreamer-1.0/gst-plugin-scanner.exe"
    shutil.copy2(scanner, scanner_dir / scanner.name)
    roots.append(scanner)
    for name in EXTRA_BIN:
        roots.append(UCRT / "bin" / name)

    deps = collect_dependencies(roots)
    for name in EXTRA_BIN:
        deps[name.lower()] = UCRT / "bin" / name
    for src in deps.values():
        shutil.copy2(src, bin_dir / src.name)
    size = sum(f.stat().st_size for f in RUNTIME.rglob("*") if f.is_file())
    print(f"  runtime: {len(deps)} DLLs + {len(PLUGINS)} plugins, {size / 1e6:.0f} MB")


def add_docs():
    for f in ("LICENSE", "README.md"):
        if (ROOT / f).exists():
            shutil.copy2(ROOT / f, APP / f)
    (APP / "runtime/README.txt").write_text(
        "GStreamer, GLib, FFmpeg, OpenSSL, libplist and other LGPL/GPL libraries from MSYS2 (UCRT64).\n"
        "Source code: https://packages.msys2.org/ - see each package for its license.\n", encoding="utf-8")


def make_zip(version):
    out = DIST / f"AirPlayWin-{version}-portable.zip"
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for f in APP.rglob("*"):
            if f.is_file():
                z.write(f, Path("AirPlayWin") / f.relative_to(APP))
    print(f"  zip: {out} ({out.stat().st_size / 1e6:.0f} MB)")


def find_iscc():
    for p in [Path(os.environ.get("LOCALAPPDATA", "")) / "Programs/Inno Setup 6/ISCC.exe",
              Path(r"C:\Program Files (x86)\Inno Setup 6\ISCC.exe"),
              Path(r"C:\Program Files\Inno Setup 6\ISCC.exe")]:
        if p.exists():
            return p
    return shutil.which("iscc")


def make_installer(version):
    iscc = find_iscc()
    if not iscc:
        print("  ! Inno Setup 6 not found: skipping installer (winget install JRSoftware.InnoSetup)")
        return
    run([str(iscc), f"/DAppVersion={version}", f"/DSourceDir={APP}", f"/DOutputDir={DIST}", str(ROOT / "installer/AirPlayWin.iss")])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--installer", action="store_true", help="also build the setup.exe with Inno Setup")
    ap.add_argument("--no-zip", action="store_true")
    args = ap.parse_args()
    version = app_version()
    print(f"AirPlayWin {version}")
    build_native()
    publish_app()
    bundle_runtime()
    add_docs()
    if not args.no_zip:
        make_zip(version)
    if args.installer:
        make_installer(version)


if __name__ == "__main__":
    main()
