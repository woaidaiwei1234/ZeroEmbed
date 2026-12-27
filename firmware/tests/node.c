#include "ze_node.h"
#include <stdio.h>
#include <string.h>
static unsigned checks, failures;
#define CHECK(expr) do { ++checks; if (!(expr)) { \
    fprintf(stderr, "%d FAIL %s\n", __LINE__, #expr); ++failures; \
} } while (0)
static ze_node node;
static uint8_t out[96];
static int exchange(const char *text, const char *expected) {
    size_t n = 0;
    while (*text)
        n += ze_node_feed(&node, (uint8_t)*text++, out + n, sizeof(out) - n);
    return n == strlen(expected) && !memcmp(out, expected, n);
}
int main(void) {
    size_t i, n = 0;
    const uint8_t request[] = {1, 3, 0, 0, 0, 3, 5, 0xcb};
    const int16_t values[] = {123, -5, 7};
    ze_node_init(&node, 100);
    CHECK(exchange("PING\r\n", "PONG\n"));
    CHECK(exchange("INFO\n", "ZeroEmbed 1.0\n"));
    CHECK(exchange("RATE 9\n", "ERR RATE\n"));
    CHECK(exchange("RATE 5001\n", "ERR RATE\n"));
    CHECK(exchange("RATE 30b\n", "ERR RATE\n"));
    CHECK(exchange("RATE 4294967350\n", "ERR RATE\n"));
    CHECK(exchange("RATE 20\n", "OK RATE\n"));
    CHECK(!ze_node_sample(&node, 119, values, out, sizeof out));
    n = ze_node_sample(&node, 120, values, out, sizeof out);
    CHECK(n == 9 && !memcmp(out, "123,-5,7\n", 9));
    CHECK(exchange("STOP\n", "OK STOP\n"));
    CHECK(!ze_node_sample(&node, 160, values, out, sizeof out));
    for (i = 0; i < sizeof request; ++i) {
        n = ze_node_feed(&node, request[i], out, sizeof out);
        if (i < 7) CHECK(!n);
    }
    CHECK(n == 11 && !ze_crc16_modbus(out, n));
    CHECK(!memcmp(out, "\x01\x03\x06\x00\x7b\xff\xfb\x00\x07", 9));
    CHECK(exchange("START\n", "OK START\n"));
    CHECK(ze_node_sample(&node, 180, values, out, sizeof out) == 9);
    CHECK(exchange("unknown\n", "ERR CMD\n"));
    CHECK(!ze_node_feed(&node, 1, out, sizeof out));
    ze_node_abort_frame(&node);
    CHECK(exchange("PING\n", "PONG\n"));
    CHECK(exchange("RATE 10\n", "OK RATE\n") && node.period == 10);
    CHECK(exchange("RATE 5000\n", "OK RATE\n") && node.period == 5000);
    printf("C node: %u checks, %u failures\n", checks, failures);
    return failures != 0;
}
