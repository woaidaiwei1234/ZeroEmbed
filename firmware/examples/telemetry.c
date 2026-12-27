#include "zeroembed.h"

/* Implement this blocking write in your board port.
 * For DMA, copy the bytes before returning. */
extern void uart_write(const uint8_t *p, size_t n);

void report(int16_t a, int16_t b, int16_t c) {
    const int16_t values[] = {a, b, c};
    char line[32];
    size_t n = ze_csv(line, sizeof line, values, 3);
    if (n) uart_write((const uint8_t *)line, n);
}
