"""Check release archives independently of the packaging code.

Usage: python test/distribution.py dist
Requires build/Smoke.exe and the Windows test toolchain. Only test packages you built or trust.
"""
import hashlib
import shutil
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile


root = Path(__file__).resolve().parents[1]
folder = Path(sys.argv[1]).resolve()
win = "ZeroEmbed-1.3.0-win-x64"
library = "ZeroEmbed-1.3.0-C99"
portable = folder / (win + ".zip")
board = folder / (library + ".zip")


def run(*args, cwd=root):
    return subprocess.run([str(a) for a in args], cwd=cwd, check=True, timeout=180)


class Distribution(unittest.TestCase):
    def test_checksums(self):
        specs = (folder / "SHA256SUMS.txt").read_text("ascii").splitlines()
        self.assertEqual(2, len(specs))
        for path in [portable, board]:
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            self.assertIn(digest + "  " + path.name, specs)

    def extract(self, path, destination, dirname):
        with zipfile.ZipFile(path) as archive:
            self.assertIsNone(archive.testzip())
            names = archive.namelist()
            self.assertEqual(len(names), len({name.lower() for name in names}))
            for name in names:
                self.assertTrue(name.startswith(dirname + "/"), name)
                self.assertNotIn("\\", name)
                self.assertNotIn(":", name)
                self.assertNotIn("..", name.split("/"))
                self.assertNotIn(Path(name).suffix.lower(), [".pdb", ".obj", ".pyc", ".log"])
            archive.extractall(destination)
        base = Path(destination) / dirname
        self.assertEqual((base / "LICENSE").read_bytes(), (root / "LICENSE").read_bytes())
        return base

    def test_desktop(self):
        with tempfile.TemporaryDirectory(prefix="ZeroEmbed 解压 ") as temp:
            app = self.extract(portable, temp, win)
            expected = {
                "MaterialDesignThemes.Wpf.dll": "35ac0781e9069cd704998e20899aca939d22c38c7505c202765ac48bf39ee471",
                "MaterialDesignColors.dll": "a382b005fd2a2a9a3774bee7ff13a07314e99af616ef0517bb94d36bc200fe6e",
                "Microsoft.Xaml.Behaviors.dll": "7d365f17c1ae3f3135db73c3e76cedf40b175deec7771969aabc4acec9cf7ae6",
            }
            self.assertEqual(expected, {str(p.relative_to(app)): hashlib.sha256(p.read_bytes()).hexdigest()
                                        for p in app.rglob("*.dll")})
            for license_file in ("THIRD-PARTY-NOTICES.txt", "licenses/Apache-2.0.txt"):
                self.assertEqual((app / license_file).read_bytes(), (root / license_file).read_bytes())
            self.assertEqual({"ZeroEmbed.exe", "ze.exe", "ZeroNode.exe"},
                             {p.name for p in app.rglob("*.exe")})
            for file in ("START-HERE.txt", "docs/GUIDE.md", "samples/fan-step.csv", "firmware/src/zeroembed.h",
                         "firmware/examples/SerialNode/SerialNode.ino", "samples/node.zecmd"):
                self.assertTrue((app / file).is_file(), file)
            # WPF resolves loose XAML from the host's application base. Use the
            # extracted directory as that base, with an unrelated working directory.
            smoke = shutil.copyfile(root / "build/Smoke.exe", app / "Smoke.exe")
            run(smoke, app / "ZeroEmbed.exe", cwd=temp)
            run(sys.executable, root / "test/cli.py", app / "ze.exe", cwd=temp)
            run(sys.executable, root / "firmware/tests/loopback.py", app / "ZeroNode.exe", cwd=temp)
            run(app / "ze.exe", "inspect", "samples/layout.hex", cwd=app)
            run(app / "ze.exe", "csv", "samples/bench.zcap", "../samples.csv", cwd=app)
            run(app / "ze.exe", "series", "samples/sensor.zcap", "../sensor.csv",
                "--profile", "samples/sensor.zeprofile", cwd=app)
            run(app / "ze.exe", "test", "samples/bench.zcap", "samples/node.zetest", cwd=app)
            run(app / "ze.exe", "points", "samples/points.csv", "tcp", cwd=app)
            run(app / "ze.exe", "step", "samples/fan-step.csv", "cmd_pct", "speed_pct", cwd=app)
            run(app / "ze.exe", "timing", "samples/fan-timed.csv", cwd=app)
            run(app / "ze.exe", "events", "samples/events.zcap", "ERROR", "motor", cwd=app)
            points = (Path(temp) / "samples.csv").read_text("utf-8-sig").splitlines()
            self.assertEqual(202, len(points))
            self.assertEqual("8000,86,54,18", points[-1])

    def test_library(self):
        with tempfile.TemporaryDirectory(prefix="C99 check ", dir=root / "build") as temp:
            src = self.extract(board, temp, "ZeroEmbed")
            self.assertFalse(list(src.rglob("*.exe")))
            self.assertFalse(list(src.rglob("*.dll")))
            self.assertIn("version=1.3.0", (src / "library.properties").read_text("utf-8"))
            for folder_name in ("src", "examples", "tests"):
                original = root / "firmware" / folder_name
                for p in original.rglob("*"):
                    if p.is_file() and p.suffix in (".c", ".h", ".ino", ".py", ".cjs"):
                        self.assertEqual(p.read_bytes(), (src / folder_name / p.relative_to(original)).read_bytes())
            build = Path(temp) / "out"
            run("cmake", "-S", src, "-B", build, "-G", "Visual Studio 17 2022", "-A", "x64",
                "-DPython3_EXECUTABLE=" + sys.executable)
            run("cmake", "--build", build, "--config", "Release", "--parallel", "4")
            run("ctest", "-C", "Release", "--output-on-failure", cwd=build)


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]])
