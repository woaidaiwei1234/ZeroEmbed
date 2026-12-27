#ifndef ZEROEMBED_H
#define ZEROEMBED_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/* No allocation or global state. Own the buffers for the entire object's lifetime.
 * Calls that share mutable state must be serialized by the caller. */
typedef struct {
    uint8_t *bytes;
    size_t capacity, head, tail, used;
} ze_ring;
int ze_ring_init(ze_ring *r, uint8_t *storage, size_t size);
int ze_ring_push(ze_ring *r, uint8_t byte); /* 0 if full; never overwrites */
int ze_ring_pop(ze_ring *r, uint8_t *byte); /* 0 if empty */

/* Advance a fixed-phase clock, skip missed ticks. Poll at least once per wrap. */
int ze_periodic(uint32_t *anchor, uint32_t now, uint32_t period);
enum { ZE_PRESS = 1, ZE_RELEASE = 2, ZE_HOLD = 3 };
typedef struct {
    uint32_t changed, pressed;
    uint8_t raw, stable, held;
} ze_button; /* zero-initialize before first use */
/* Active high. One event per call. Hold starts after debounce, 0 disables hold. */
int ze_button_poll(ze_button *key, int down, uint32_t now,
                   uint32_t debounce, uint32_t hold);

typedef struct {
    int16_t *samples;
    uint16_t size, count, next;
    int32_t sum;
} ze_average;
int ze_average_init(ze_average *avg, int16_t *storage, uint16_t size);
int16_t ze_average_push(ze_average *avg, int16_t sample); /* rounds toward zero */

typedef struct {
    char text[64];
    uint8_t length, invalid;
} ze_line; /* zero-initialize before first use */
/* CR, LF or CRLF. 1 complete printable ASCII line, 0 pending/empty,
 * -1 discarded overlong or invalid line. Read text before feeding more. */
int ze_line_feed(ze_line *line, uint8_t byte);
/* Write comma-separated decimals and LF. Return length excluding trailing NUL.
 * On failure returns 0; do not transmit the partial output. */
size_t ze_csv(char *out, size_t capacity, const int16_t *values, size_t count);

/* Named fixed-point telemetry for the desktop scope. 1..8 unique names,
 * Names: 1..24 ASCII letters/digits or _-./%, beginning with a letter or digit.
 * value = 3300 and decimals = 3 prints 3.300. Up to 9 decimals.
 * Same return convention as ze_csv. A capacity of 38 * count + 1 is sufficient. */
typedef struct {
    const char *name;
    int32_t value;
    uint8_t decimals;
} ze_channel;
size_t ze_named_csv(char *out, size_t capacity, const ze_channel *channels, size_t count);

/* Prefix the named line with "@sequence,sampled_ms|". Both counters are
 * unsigned and wrap at 2^32. Record sampled_ms at acquisition, not at TX.
 * Returns byte count excluding NUL, or 0 on error. Never transmit on error. */
size_t ze_timed_csv(char *out, size_t capacity, uint32_t sequence, uint32_t sampled_ms,
                    const ze_channel *channels, size_t count);

uint16_t ze_crc16_modbus(const uint8_t *data, size_t length);
uint16_t ze_crc16_ccitt_false(const uint8_t *data, size_t length);
uint32_t ze_crc32(const uint8_t *data, size_t length); /* ISO-HDLC */

/* Single complete RTU request. FC 03/04 share the register table. FC 01/02
 * expose a nonzero test per element. Input and output must not overlap.
 * Returns response length or 0 to stay silent. Framing/timing belongs to port. */
size_t ze_rtu_read(uint8_t unit, const uint16_t *regs, size_t count,
                   const uint8_t *request, size_t n, uint8_t *out, size_t capacity);

#ifdef __cplusplus
}
#endif
#endif
