"""Functional CLI tests with independent fixtures, temporary outputs only."""
import hashlib
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zlib


exe = Path(sys.argv[1]).resolve()
sample = Path(__file__).resolve().parents[1] / "samples" / "layout.hex"


def cli(*args, expect=0):
    result = subprocess.run([str(exe), *map(str, args)], capture_output=True, timeout=15)
    if expect != result.returncode:
        raise AssertionError((args, result.returncode, result.stdout, result.stderr))
    return result.stdout.decode("utf-8-sig").strip()


class Console(unittest.TestCase):
    def test_point_reads_only(self):
        src = sample.with_name("points.csv")
        self.assertIn("01 03 00 00 00 05 85 C9", cli("points", src))
        self.assertIn("00 01 00 00 00 06 01 03 00 00 00 05", cli("points", src, "tcp"))
        cli("points", src, "other", expect=2)

    def test_step_and_timing(self):
        input_a = sample.with_name("fan-step.csv")
        input_b = sample.with_name("fan-timed.csv")
        self.assertIn(",27.44,2150,", cli("step", input_a, "cmd_pct", "speed_pct"))
        self.assertIn(",27.44,1500,", cli("step", input_a, "cmd_pct", "speed_pct", 5))
        self.assertIn(",4.28,", cli("step", input_b, "cmd_pct", "speed_pct", 2, 1))
        cli("step", input_a, "cmd_pct", "cmd_pct", expect=2)
        cli("timing", input_a, expect=2)
        with tempfile.TemporaryDirectory() as temp:
            csv = Path(temp) / "clock.csv"
            summary = cli("timing", input_b, csv)
            self.assertIn("MISSING=1", summary)
            self.assertIn("REPEATED=1", summary)
            self.assertEqual(162, len(csv.read_text("utf-8-sig").splitlines()))
            cli("timing", input_b, csv, expect=1)

    def test_frame_series(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "frames.csv"
            src = sample.with_name("sensor.zcap")
            profile = sample.with_name("sensor.zeprofile")
            output = cli("series", src, path, "--profile", profile)
            self.assertIn("ROWS=2", output)
            result = path.read_text("utf-8-sig").splitlines()
            self.assertEqual(["ms,温度_°C,转速_rpm", "15,24.1,790", "40,-12.3,790"], result)
            cli("series", src, path, "--profile", profile, expect=1)

    def test_run_offline(self):
        with tempfile.TemporaryDirectory() as temp:
            p = Path(temp)
            f = sample.with_name("bench.zcap")
            steps = sample.with_name("node.zetest")
            text = cli("test", f, steps)
            self.assertIn("PASS", text)
            self.assertIn("2/2", text)
            (p / "wrong.zetest").write_text("range | HEX 01 03 00 00 00 05 85 C9 | REG 3 10 15 | 1000", encoding="utf-8")
            text = cli("test", f, p / "wrong.zetest", expect=3)
            self.assertIn("RANGE", text)
            self.assertIn("40", text)
            out = cli("events", sample.with_name("events.zcap"), "ERROR", "motor", "过高")
            self.assertIn("温度过高", out)
            self.assertNotIn("WARN", out)

    def test_checksums(self):
        self.assertIn("CRC16_MODBUS=4B37", cli("crc", "--text", "123456789"))
        self.assertIn("CRC32=CBF43926", cli("crc", "313233", "343536373839"))
        self.assertIn("CRC16_MODBUS=0BC4", cli("crc", "01 03 00 00 00 02"))
        cli("crc", "AA B", expect=2)

    def test_modbus(self):
        self.assertEqual("01 03 00 00 00 02 C4 0B", cli("rtu", 1, 3, 0, 2))
        self.assertEqual("01 03 00 6B 00 03 74 17", cli("rtu", 1, 3, "0x6b", 3))
        cli("rtu", 1, 6, 1, 1, expect=2)
        cli("rtu", 0, 3, 0, 1, expect=2)

    def test_files(self):
        with tempfile.TemporaryDirectory(prefix="ZeroEmbed test ") as name:
            out = Path(name)
            details = cli("inspect", sample)
            self.assertIn("START=0x08000000", details)
            self.assertIn("STORED=208", details)
            self.assertIn("CRC32=3A5BB5F0", details)
            binfile = out / "zero.bin"
            cli("convert", sample, binfile, "--fill", "0x00")
            flat = binfile.read_bytes()
            self.assertEqual(len(flat), 304)
            self.assertEqual(zlib.crc32(flat), 0xf35e6bbd)
            self.assertEqual(bytes(32), flat[96:128])
            dest = out / "repacked.hex"
            cli("convert", binfile, dest, "--base", "0x2000FFFE")
            self.assertIn("START=0x2000FFFE", cli("inspect", dest))
            self.assertIn(hashlib.sha256(flat).hexdigest().upper(), cli("inspect", dest))
            cli("convert", dest, binfile, expect=1)
            self.assertEqual(flat, binfile.read_bytes())
            cli("convert", binfile, out / "p.h")
            self.assertIn("ze_firmware[]", (out / "p.h").read_text("ascii"))
            cli("convert", sample, out / "copy.hex")
            self.assertIn("STORED=208", cli("inspect", out / "copy.hex"))
            cli("convert", sample, out / "bad.bin", "--base", "42", expect=2)
            cli("convert", binfile, out / "bad.hex", "--fill", "999", expect=2)
            cli("convert", binfile, out / "bad.hex", "--base", "0xffffffff", expect=2)
            self.assertFalse((out / "bad.hex").exists())

    def test_capture(self):
        with tempfile.TemporaryDirectory() as tmp:
            source, dest = Path(tmp) / "test.zcap", Path(tmp) / "data.csv"
            source.write_bytes(b"ZeroEmbed/1\n50\tTX\tUElORwo=\n99\tRX\tMSwyCg==\n")
            cli("csv", source, dest)
            self.assertEqual(dest.read_text("utf-8-sig"), "ms,CH1,CH2\n99,1,2\n")
            cli("csv", source, dest, expect=1)
            source.write_text("invalid")
            cli("csv", source, Path(tmp) / "bad.csv", expect=2)

    def test_series(self):
        with tempfile.TemporaryDirectory(prefix="ZeroEmbed 分卷 ") as tmp:
            source, dest = Path(tmp) / "test.zcap", Path(tmp) / "data.csv"
            source.write_bytes(b"ZeroEmbed/1\tserial\n50\tRX\tMSw=\n")
            end = Path(tmp) / "test.0003.zcap"
            end.write_bytes(b"ZeroEmbed/1\tserial\n99\tRX\tMyw0Cg==\n")
            cli("series", source, dest, expect=2)
            self.assertFalse(dest.exists())
            (Path(tmp) / "test.0002.zcap").write_bytes(b"ZeroEmbed/1\tserial\n78\tRX\tMgo=\n")
            self.assertIn("ROWS=2", cli("series", source, dest))
            cli("series", source, dest, expect=1)
            self.assertEqual(dest.read_text("utf-8-sig"), "ms,CH1,CH2\n78,1,2\n99,3,4\n")
            end.write_bytes(b"ZeroEmbed/1\tserial\n99\tRX\tMwo=\n")
            cli("series", source, Path(tmp) / "mixed.csv", expect=2)
            self.assertEqual(4, len(list(Path(tmp).iterdir())))


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]])
