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

/* Fixed-point alternative: report_named(2460, 3300, 1200) sends
 * temp_C:24.60,bat_V:3.300,rpm:1200 and a newline. */
void report_named(int32_t temp_centi, int32_t millivolts, int32_t rpm) {
    const ze_channel channels[] = {
        {"temp_C", temp_centi, 2}, {"bat_V", millivolts, 3}, {"rpm", rpm, 0}
    };
    char line[64];
    size_t n = ze_named_csv(line, sizeof line, channels, 3);
    if (n) uart_write((const uint8_t *)line, n);
}

/* Increment sequence at sampling, even when the TX queue is full.
 * Example: report_timed(7, 240, 50, 486) sends @7,240|cmd:50,rpm:486. */
void report_timed(uint32_t sequence, uint32_t sampled_ms, int16_t cmd, int16_t rpm) {
    const ze_channel channels[] = {{"cmd", cmd, 0}, {"rpm", rpm, 0}};
    char line[64];
    size_t n = ze_timed_csv(line, sizeof line, sequence, sampled_ms, channels, 2);
    if (n) uart_write((const uint8_t *)line, n);
}
