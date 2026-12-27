#include "zeroembed.h"

uint16_t ze_crc16_modbus(const uint8_t *data, size_t length) {
    uint16_t crc = 0xffff;
    while (length--) {
        unsigned i;
        crc ^= *data++;
        for (i = 0; i < 8; ++i)
            crc = (uint16_t)((crc >> 1) ^ ((crc & 1u) ? 0xa001u : 0u));
    }
    return crc;
}

uint16_t ze_crc16_ccitt_false(const uint8_t *data, size_t length) {
    uint16_t crc = 0xffff;
    while (length--) {
        unsigned i;
        crc ^= (uint16_t)((uint16_t)*data++ << 8);
        for (i = 0; i < 8; ++i)
            crc = (uint16_t)((crc << 1) ^ ((crc & 0x8000u) ? 0x1021u : 0u));
    }
    return crc;
}

uint32_t ze_crc32(const uint8_t *data, size_t length) {
    uint32_t crc = UINT32_MAX;
    while (length--) {
        unsigned i;
        crc ^= *data++;
        for (i = 0; i < 8; ++i)
            crc = (crc >> 1) ^ ((crc & 1u) ? UINT32_C(0xedb88320) : 0u);
    }
    return crc ^ UINT32_MAX;
}

static uint16_t read_be16(const uint8_t *p) {
    return (uint16_t)(((uint16_t)p[0] << 8) | p[1]);
}

size_t ze_rtu_read(uint8_t unit, const uint16_t *regs, size_t count,
                   const uint8_t *request, size_t n, uint8_t *out, size_t capacity) {
    uint16_t start, qty, crc;
    uint8_t function, error = 0;
    size_t i, bytes;
    if (!request || !out || !regs || n != 8 || !unit || unit > 247 ||
        request[0] != unit || capacity < 5 || ze_crc16_modbus(request, n)) return 0;
    function = request[1];
    start = read_be16(request + 2);
    qty = read_be16(request + 4);
    if (function < 1 || function > 4) error = 1;
    else if (!qty || qty > (function < 3 ? 2000 : 125)) error = 3;
    else if ((uint32_t)start + qty > UINT32_C(65536) ||
             start >= count || qty > count - start) error = 2;

    bytes = error ? 0 : (function < 3 ? (qty + 7u) / 8u : qty * 2u);
    if (capacity < bytes + 5) return 0;
    out[0] = unit;
    out[1] = error ? (uint8_t)(function | 0x80u) : function;
    out[2] = error ? error : (uint8_t)bytes;
    if (!error) {
        if (function < 3) {
            for (i = 0; i < bytes; ++i) out[3 + i] = 0;
            for (i = 0; i < qty; ++i)
                if (regs[start + i]) out[3 + i / 8] |= (uint8_t)(1u << (i % 8));
        } else {
            for (i = 0; i < qty; ++i) {
                const uint16_t value = regs[start + i];
                out[3 + i * 2] = (uint8_t)(value >> 8);
                out[4 + i * 2] = (uint8_t)value;
            }
        }
    }
    crc = ze_crc16_modbus(out, bytes + 3);
    out[3 + bytes] = (uint8_t)crc;
    out[4 + bytes] = (uint8_t)(crc >> 8);
    return bytes + 5;
}
