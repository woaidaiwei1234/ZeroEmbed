"""Build and test on Windows. First GUI build restores pinned NuGet packages."""
import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile


root = Path(__file__).resolve().parents[1]
build = root / "build"
native = build / "msvc"
version = "1.3.0"
win = f"ZeroEmbed-{version}-win-x64"
library = f"ZeroEmbed-{version}-C99"
# Explicit lists keep recordings, user data, compiler intermediates and test
# toolchains out of public packages even when building from a working tree.
source = (
    "src/zeroembed.c", "src/zeroembed.h", "src/ze_node.c", "src/ze_node.h",
    "src/ze_protocol.c", "library.properties", "examples/host.c", "examples/telemetry.c",
    "examples/SerialNode/SerialNode.ino", "README.md", "CMakeLists.txt",
    "tests/core.c", "tests/node.c", "tests/loopback.py", "tests/uno.cjs", "tests/arm.py",
)
resources = ("docs/GUIDE.md", "samples/bench.zcap", "samples/node.zecmd", "samples/layout.hex",
             "samples/fan-step.csv", "samples/fan-timed.csv", "samples/sensor.zcap", "samples/sensor.zeprofile", "samples/events.zcap",
             "samples/node.zetest", "samples/points.csv",
             "THIRD-PARTY-NOTICES.txt", "licenses/Apache-2.0.txt")
ui = ("MaterialDesignThemes.Wpf.dll", "MaterialDesignColors.dll", "Microsoft.Xaml.Behaviors.dll")


def run(*args, cwd=root, timeout=300):
    print("+", *args, flush=True)
    subprocess.run([str(a) for a in args], cwd=cwd, timeout=timeout, check=True)


def compile_and_check(screens):
    os.environ.pop("ZE_TEST", None)
    os.environ.pop("ZE_SHOTS", None)
    if screens:
        os.environ["ZE_SHOTS"] = "1"
    run("cmake", "-S", "firmware", "-B", native, "-G", "Visual Studio 17 2022", "-A", "x64",
        "-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded", "-DPython3_EXECUTABLE=" + sys.executable,
        "-DBUILD_TESTING=ON")
    run("cmake", "--build", native, "--config", "Release", "--parallel", "4")
    run("ctest", "-C", "Release", "--output-on-failure", cwd=native)
    os.environ["ZE_NODE"] = str(native / "Release/ZeroNode.exe")
    run(os.environ.get("COMSPEC", "cmd.exe"), "/d", "/c", "build.cmd")
    run(sys.executable, "test/cli.py", build / "ze.exe")


def archive(path, prefix, files):
    with zipfile.ZipFile(path, "x", zipfile.ZIP_DEFLATED, compresslevel=9) as out:
        for name, src in sorted(files.items()):
            entry = prefix + "/" + name
            if name == "START-HERE.txt":
                text = src.read_text("utf-8").replace("\n", "\r\n")
                out.writestr(entry, text.encode("utf-8-sig"))
            else:
                out.write(src, entry)
    return hashlib.sha256(path.read_bytes()).hexdigest() + "  " + path.name + "\n"


def package(out):
    firmware = {name: root / "firmware" / name for name in source}
    firmware["LICENSE"] = root / "LICENSE"
    windows = {name: root / name for name in resources}
    windows.update({name: build / name for name in ui})
    windows.update({"ZeroEmbed.exe": build / "ZeroEmbed.exe", "ze.exe": build / "ze.exe",
                    "ZeroNode.exe": native / "Release/ZeroNode.exe", "LICENSE": root / "LICENSE",
                    "START-HERE.txt": root / "docs/START-HERE.txt"})
    windows.update({"firmware/" + name: src for name, src in firmware.items()})
    sums = archive(out / (win + ".zip"), win, windows)
    sums += archive(out / (library + ".zip"), "ZeroEmbed", firmware)
    (out / "SHA256SUMS.txt").write_bytes(sums.encode("ascii"))
    run(sys.executable, "test/distribution.py", out, timeout=480)
    print(sums, end="")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Test temporary packages without retaining them")
    parser.add_argument("--screens", action="store_true", help="Render WPF examples in build/checks")
    parser.add_argument("--out", type=Path, default=root / "dist", help="New or empty output folder")
    args = parser.parse_args()
    if sys.platform != "win32":
        parser.error("Windows x64 with .NET Framework 4.8 and Visual Studio 2022 C++ tools is required")
    target = args.out.resolve()
    if not args.check and target.exists() and (not target.is_dir() or any(target.iterdir())):
        parser.error("Output is not empty. Select another folder with --out or use --check.")
    compile_and_check(args.screens)
    with tempfile.TemporaryDirectory(prefix="release-", dir=build) as scratch:
        stage = Path(scratch)
        package(stage)
        if not args.check:
            target.mkdir(parents=True, exist_ok=True)
            for filename in (win + ".zip", library + ".zip", "SHA256SUMS.txt"):
                with (stage / filename).open("rb") as inp, (target / filename).open("xb") as out:
                    shutil.copyfileobj(inp, out)
            with zipfile.ZipFile(target / (win + ".zip")) as z:
                (target / win).mkdir()
                z.extractall(target)
            print("Portable build:", target / win)


if __name__ == "__main__":
    main()
