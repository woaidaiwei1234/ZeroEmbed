"""Optional differential tests with third-party CRC and Intel HEX readers."""
import hashlib
from pathlib import Path
from random import Random
import sys
from tempfile import TemporaryDirectory
import unittest

from crccheck import crc
from intelhex import IntelHex

from cli import cli


class Reference(unittest.TestCase):
    def test_random_bytes(self):
        rng = Random(93550)
        algorithms = {"CRC8_SMBUS": crc.Crc8Smbus, "CRC8_MAXIM": crc.Crc8MaximDow,
                      "CRC16_MODBUS": crc.Crc16Modbus, "CRC16_CCITT_FALSE": crc.Crc16Ibm3740,
                      "CRC16_XMODEM": crc.Crc16Xmodem, "CRC32": crc.Crc32IsoHdlc}
        for size in [1, 2, 3, 7, 8, 9, 31, 247, 255, 256, 1024, 4097]:
            data = bytes(rng.randrange(256) for _ in range(size))
            actual = dict(line.split("=") for line in cli("crc", data.hex()).splitlines())
            for key, check in algorithms.items():
                self.assertEqual(check.calc(data), int(actual[key], 16), (key, size))

    def test_sparse(self):
        rng = Random(11709)
        with TemporaryDirectory() as temp:
            temp = Path(temp)
            for i, address in enumerate([0, 0xfffc, 0x0800fff9, 0x80200001, 0xffffd000]):
                model = IntelHex()
                for offset in [0, 0x100, 0x200, 0x410, 0x2000]:
                    n = rng.randrange(13, 137)
                    model.puts(address + offset, bytes(rng.randrange(256) for _ in range(n)))
                model.start_addr = {"EIP": address}
                src = temp / f"{i}.hex"
                dst = temp / f"{i}_copy.hex"
                model.write_hex_file(str(src), byte_count=31)
                cli("convert", src, dst)
                self.assertEqual(model.todict(), IntelHex(str(dst)).todict())
                for fill in [0xff, 0, 0xa5]:
                    model.padding = fill
                    binary = temp / f"{i}_{fill}.bin"
                    details = cli("convert", dst, binary, "--fill", fill)
                    flat = model.tobinstr()
                    self.assertEqual(flat, binary.read_bytes())
                    self.assertIn(hashlib.sha256(flat).hexdigest().upper(), details)


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]])
