"""Cross-link bare Cortex-M3 code and call it through the ARM procedure-call ABI.
Optional test only. Run with Python 3.10+, Clang + LLD and the modules listed below.
"""
from pathlib import Path
from random import Random
from struct import pack
from subprocess import run
from tempfile import TemporaryDirectory
from binascii import crc32, crc_hqx

from crccheck.crc import Crc16Modbus
from elftools.elf.elffile import ELFFile
from unicorn import Uc, UC_ARCH_ARM, UC_MODE_THUMB, UC_MODE_MCLASS
from unicorn.arm_const import (UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2,
                               UC_ARM_REG_R3, UC_ARM_REG_SP, UC_ARM_REG_LR, UC_ARM_REG_PC)


src = Path(__file__).resolve().parents[1] / 'src'
flash, ram = 0x08000000, 0x20000000
cpu = Uc(UC_ARCH_ARM, UC_MODE_THUMB | UC_MODE_MCLASS)
cpu.mem_map(flash, 0x40000)
cpu.mem_map(ram, 0x10000)
with TemporaryDirectory() as tmp:
    target = Path(tmp) / 'ze.elf'
    run(['clang', '--target=arm-none-eabi', '-mcpu=cortex-m3', '-mthumb',
         '-Os', '-ffreestanding', '-fno-builtin', '-fuse-ld=lld', '-nostdlib',
         '-Wl,-Ttext=0x08000000', '-Wl,--entry=ze_crc32', str(src / 'zeroembed.c'),
         str(src / 'ze_protocol.c'), '-o', str(target)], check=True)
    with target.open('rb') as elf:
        code = ELFFile(elf)
        symbols = {s.name: s['st_value'] for s in code.get_section_by_name('.symtab').iter_symbols()}
        for segment in code.iter_segments():
            if segment['p_type'] == 'PT_LOAD' and segment['p_vaddr'] >= flash:
                cpu.mem_write(segment['p_vaddr'], segment.data())

calls = 0


def invoke(name, *args):
    global calls
    sp, done = ram + 0xf000, flash + 0x3fff0
    regs = (UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3)
    for reg, value in zip(regs, args):
        cpu.reg_write(reg, value & 0xffffffff)
    for i, value in enumerate(args[4:]):
        cpu.mem_write(sp + 4 * i, pack('<I', value))
    cpu.reg_write(UC_ARM_REG_SP, sp)
    cpu.reg_write(UC_ARM_REG_LR, done | 1)
    cpu.emu_start(symbols[name] | 1, done, count=2_000_000)
    assert cpu.reg_read(UC_ARM_REG_PC) == done
    assert cpu.reg_read(UC_ARM_REG_SP) == sp
    calls += 1
    return cpu.reg_read(UC_ARM_REG_R0)


rng = Random(2304)
for size in [0, 1, 2, 4, 7, 8, 64, 255, 256, 512, 1024, 2048]:
    payload = rng.randbytes(size)
    cpu.mem_write(ram, payload)
    assert invoke('ze_crc16_modbus', ram, size) == Crc16Modbus.calc(payload)
    assert invoke('ze_crc16_ccitt_false', ram, size) == crc_hqx(payload, 0xffff)
    assert invoke('ze_crc32', ram, size) == crc32(payload)

obj, storage, dest = ram + 0x1000, ram + 0x2000, ram + 0x4000
assert invoke('ze_ring_init', obj, storage, 3)
for x in range(39):
    assert invoke('ze_ring_push', obj, x)
    if x % 3 == 2:
        assert not invoke('ze_ring_push', obj, 99)
        for y in range(x - 2, x + 1):
            assert invoke('ze_ring_pop', obj, dest)
            assert cpu.mem_read(dest, 1)[0] == y
assert not invoke('ze_ring_pop', obj, dest)
cpu.mem_write(obj, pack('<I', 0xfffffff0))
assert invoke('ze_periodic', obj, 0x12, 10)
assert cpu.mem_read(obj, 4) == pack('<I', 14)
cpu.mem_write(obj, bytes(100))
assert not invoke('ze_button_poll', obj, 1, 0xfffffff0, 20, 100)
assert invoke('ze_button_poll', obj, 1, 4, 20, 100) == 1
assert invoke('ze_button_poll', obj, 1, 104, 20, 100) == 3
assert not invoke('ze_button_poll', obj, 1, 108, 20, 100)
assert invoke('ze_button_poll', obj, 0, 129, 0, 100) == 2
assert invoke('ze_average_init', obj, storage, 5)
history = []
for x in [32767, 32767, -32768, -32768, -123, 80, 521]:
    history = (history + [x])[-5:]
    assert invoke('ze_average_push', obj, x) == int(sum(history) / len(history)) & 0xffffffff

cpu.mem_write(obj, bytes(100))
for byte in b'RATE 40':
    assert not invoke('ze_line_feed', obj, byte)
assert invoke('ze_line_feed', obj, 10) == 1
assert cpu.mem_read(obj, 8) == b'RATE 40\0'
cpu.mem_write(storage, pack('<hhh', -32768, 0, 32767))
assert invoke('ze_csv', dest, 16, storage, 3) == 15
assert cpu.mem_read(dest, 16) == b'-32768,0,32767\n\0'
cpu.mem_write(ram, b"temp_C\0bat_V\0rpm\0")
for i, (offset, value, places) in enumerate([(0, -5, 2), (7, 3300, 3), (13, -2147483648, 0)]):
    cpu.mem_write(storage + 12 * i, pack("<IiB3x", ram + offset, value, places))
expected = b"temp_C:-0.05,bat_V:3.300,rpm:-2147483648\n"
assert invoke("ze_named_csv", dest, len(expected), storage, 3) == 0
assert invoke("ze_named_csv", dest, len(expected) + 1, storage, 3) == len(expected)
assert cpu.mem_read(dest, len(expected) + 1) == expected + b"\0"
expected = b"@4294967295,7|" + expected
assert invoke("ze_timed_csv", dest, len(expected), 0xffffffff, 7, storage, 3) == 0
assert invoke("ze_timed_csv", dest, len(expected) + 1, 0xffffffff, 7, storage, 3) == len(expected)
assert cpu.mem_read(dest, len(expected) + 1) == expected + b"\0"

def frame(body):
    return body + Crc16Modbus.calcbytes(body, byteorder='little')


table = [rng.randrange(0, 65536) if i % 3 else 0 for i in range(2000)]
cpu.mem_write(storage, pack('<2000H', *table))
for fc, start, qty, err in [(1, 1, 9, 0), (2, 0, 2000, 0), (3, 7, 125, 0),
                            (4, 1999, 1, 0), (3, 1999, 2, 2), (3, 65535, 2, 2),
                            (4, 0, 126, 3), (3, 0, 0, 3), (6, 0, 0, 1)]:
    cpu.mem_write(ram, frame(pack('>BBHH', 1, fc, start, qty)))
    n = invoke('ze_rtu_read', 1, storage, 2000, ram, 8, dest, 256)
    vals = table[start:start + qty]
    if err:
        want = frame(bytes([1, fc | 128, err]))
    else:
        data = (pack(f'>{qty}H', *vals) if fc >= 3 else
                sum(bool(v) << i for i, v in enumerate(vals)).to_bytes((qty + 7) // 8, 'little'))
        want = frame(bytes([1, fc, len(data)]) + data)
    assert bytes(cpu.mem_read(dest, n)) == want
    assert not invoke('ze_rtu_read', 1, storage, 2000, ram, 8, dest, n - 1)
print(f'Cortex-M3 emulation: {calls} calls passed')
