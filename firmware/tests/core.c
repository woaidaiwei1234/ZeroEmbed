#include "zeroembed.h"
#include <stdio.h>
#include <string.h>

static unsigned failures, checks;
#define CHECK(expr) do { \
    ++checks; \
    if (!(expr)) { \
        fprintf(stderr, "%s:%d FAIL %s\n", __FILE__, __LINE__, #expr); ++failures; \
    } \
} while (0)

static void fifo(void) {
    ze_ring r;
    uint8_t buffer[3], v = 123;
    CHECK(!ze_ring_init(&r, buffer, 0));
    CHECK(!ze_ring_init(&r, NULL, 4));
    CHECK(ze_ring_init(&r, buffer, 3));
    CHECK(!ze_ring_pop(&r, &v) && v == 123);
    CHECK(ze_ring_push(&r, 0));
    CHECK(ze_ring_push(&r, 99));
    CHECK(ze_ring_push(&r, 255));
    CHECK(!ze_ring_push(&r, 88));
    CHECK(ze_ring_pop(&r, &v) && v == 0);
    CHECK(ze_ring_push(&r, 44));
    CHECK(ze_ring_pop(&r, &v) && v == 99);
    CHECK(ze_ring_pop(&r, &v) && v == 255);
    CHECK(ze_ring_pop(&r, &v) && v == 44);
    CHECK(!ze_ring_pop(&r, &v));
    CHECK(ze_ring_init(&r, buffer, 1));
    CHECK(ze_ring_push(&r, 42) && ze_ring_pop(&r, &v) && v == 42);
}

static void timing(void) {
    uint32_t base = UINT32_MAX - 4u;
    ze_button key = {0};
    CHECK(!ze_periodic(&base, 4, 10));
    CHECK(ze_periodic(&base, 5, 10) && base == 5);
    CHECK(ze_periodic(&base, 48, 10) && base == 45);
    CHECK(!ze_periodic(&base, 48, 0) && base == 45);
    CHECK(!ze_button_poll(&key, 1, 4, 10, 60));
    CHECK(!ze_button_poll(&key, 0, 6, 10, 60));
    CHECK(!ze_button_poll(&key, 1, 9, 10, 60));
    CHECK(!ze_button_poll(&key, 1, 18, 10, 60));
    CHECK(ze_button_poll(&key, 1, 19, 10, 60) == ZE_PRESS);
    CHECK(!ze_button_poll(&key, 1, 78, 10, 60));
    CHECK(ze_button_poll(&key, 1, 79, 10, 60) == ZE_HOLD);
    CHECK(!ze_button_poll(&key, 1, 800, 10, 60));
    CHECK(!ze_button_poll(&key, 0, 810, 10, 60));
    CHECK(ze_button_poll(&key, 0, 820, 10, 60) == ZE_RELEASE);
    CHECK(ze_button_poll(&key, 1, UINT32_MAX - 5, 0, 12) == ZE_PRESS);
    CHECK(ze_button_poll(&key, 1, 6, 0, 12) == ZE_HOLD);
}

static void filter(void) {
    ze_average avg;
    int16_t samples[3] = {1234, 1234, 1234};
    CHECK(!ze_average_init(&avg, samples, 0));
    CHECK(ze_average_init(&avg, samples, 3));
    if (!avg.size) return;
    CHECK(ze_average_push(&avg, -5) == -5);
    CHECK(ze_average_push(&avg, -2) == -3);
    CHECK(ze_average_push(&avg, 1) == -2);
    CHECK(ze_average_push(&avg, 13) == 4);
    CHECK(ze_average_push(&avg, 16) == 10);
    CHECK(ze_average_push(&avg, INT16_MIN) == -10913);
}

static void lines(void) {
    ze_line parser = {0};
    int16_t values[] = {-32768, 0, 32767};
    char out[20];
    size_t i;
    CHECK(ze_line_feed(&parser, '\n') == 0);
    CHECK(ze_line_feed(&parser, 'O') == 0);
    CHECK(ze_line_feed(&parser, 'K') == 0);
    CHECK(ze_line_feed(&parser, '\r') == 1 && !strcmp(parser.text, "OK"));
    CHECK(ze_line_feed(&parser, '\n') == 0);
    for (i = 0; i < sizeof(parser.text) + 5; ++i)
        (void)ze_line_feed(&parser, 'A');
    CHECK(ze_line_feed(&parser, '\n') == -1);
    (void)ze_line_feed(&parser, 'A');
    (void)ze_line_feed(&parser, 0);
    (void)ze_line_feed(&parser, 'B');
    CHECK(ze_line_feed(&parser, '\n') == -1);
    (void)ze_line_feed(&parser, 'C');
    CHECK(ze_line_feed(&parser, '\n') == 1 && !strcmp(parser.text, "C"));
    CHECK(ze_csv(out, sizeof out, values, 3) == 15 && !strcmp(out, "-32768,0,32767\n"));
    CHECK(ze_csv(out, 15, values, 3) == 0);
    CHECK(ze_csv(out, 16, values, 3) == 15);
    CHECK(ze_csv(out, sizeof out, NULL, 0) == 0);
}

static void timed_csv(void) {
    const ze_channel values[] = {{"rpm",1200,0},{"temp_C",-5,2}};
    const char expected[] = "@4294967295,4294967280|rpm:1200,temp_C:-0.05\n";
    char out[80];
    size_t i;
    for (i = 0; i < sizeof expected; ++i) {
        memset(out, 0x55, sizeof out);
        CHECK(ze_timed_csv(out, i, UINT32_MAX, UINT32_MAX-15, values, 2) == 0);
        CHECK(out[i] == 0x55);
    }
    CHECK(ze_timed_csv(out, sizeof expected, UINT32_MAX, UINT32_MAX-15, values, 2) == sizeof expected - 1);
    CHECK(!strcmp(out, expected));
    CHECK(ze_timed_csv(out, sizeof out, 0, 0, values, 1) == sizeof "@0,0|rpm:1200\n" - 1);
    CHECK(!strcmp(out, "@0,0|rpm:1200\n"));
    CHECK(!ze_timed_csv(NULL, sizeof out, 1, 2, values, 1));
    CHECK(!ze_timed_csv(out, sizeof out, 1, 2, NULL, 1));
}

static void named_csv(void) {
    ze_channel values[] = {{"temp_C", -5, 2}, {"bat_V", 3300, 3},
                           {"rpm", 1200, 0}, {"offset", INT32_MIN, 9}};
    char out[112];
    const char expected[] = "temp_C:-0.05,bat_V:3.300,rpm:1200,offset:-2.147483648\n";
    size_t n, i;
    n = ze_named_csv(out, sizeof out, values, 4);
    CHECK(n == sizeof expected - 1 && !strcmp(out, expected));
    for (i = 0; i < sizeof expected; ++i) {
        memset(out, 0x55, sizeof out);
        CHECK(ze_named_csv(out, i, values, 4) == 0 && out[i] == 0x55);
    }
    CHECK(ze_named_csv(out, sizeof expected, values, 4) == n);
    CHECK(!ze_named_csv(out, sizeof out, values, 9));
    CHECK(!ze_named_csv(out, sizeof out, NULL, 1));
    CHECK(!ze_named_csv(NULL, sizeof out, values, 1));
    values[1].name = values[0].name;
    CHECK(!ze_named_csv(out, sizeof out, values, 2));
    values[0].name = "1234567890123456789012345";
    CHECK(!ze_named_csv(out, sizeof out, values, 1));
    values[0].name = "bad,name";
    CHECK(!ze_named_csv(out, sizeof out, values, 1));
    values[0].name = "-bad";
    CHECK(!ze_named_csv(out, sizeof out, values, 1));
    values[0].name = NULL;
    CHECK(!ze_named_csv(out, sizeof out, values, 1));
    values[0].name = "X";
    values[0].decimals = 10;
    CHECK(!ze_named_csv(out, sizeof out, values, 1));
    values[0].decimals = 0;
    values[0].value = INT32_MIN;
    CHECK(ze_named_csv(out, sizeof out, values, 1) == 14 && !strcmp(out, "X:-2147483648\n"));
    values[0].decimals = 9;
    values[0].value = 0;
    CHECK(ze_named_csv(out, sizeof out, values, 1) == 14 && !strcmp(out, "X:0.000000000\n"));
}

static void rtu(void) {
    const uint8_t *s = (const uint8_t *)"123456789";
    uint8_t req[] = {1, 3, 0, 0, 0, 2, 0xc4, 0x0b};
    const uint16_t regs[] = {0x1234, 0xabcd, 0};
    uint8_t out[256] = {0};
    const uint8_t expected[] = {1,3,4,0x12,0x34,0xab,0xcd};
    size_t n;
    CHECK(ze_crc16_modbus(s, 9) == 0x4b37);
    CHECK(ze_crc16_ccitt_false(s, 9) == 0x29b1);
    CHECK(ze_crc32(s, 9) == 0xcbf43926UL);
    CHECK(ze_crc16_modbus(NULL, 0) == 0xffff);
    CHECK(ze_crc32(NULL, 0) == 0);
    CHECK(!ze_rtu_read(2, regs, 3, req, 8, out, sizeof out));
    CHECK(!ze_rtu_read(1, regs, 3, req, 7, out, sizeof out));
    CHECK(!ze_rtu_read(1, regs, 3, req, 8, out, 8));
    n = ze_rtu_read(1, regs, 3, req, 8, out, sizeof out);
    CHECK(n == 9 && !memcmp(out, expected, 7) && !ze_crc16_modbus(out, n));
    req[7] ^= 1;
    CHECK(!ze_rtu_read(1, regs, 3, req, 8, out, sizeof out));
    req[7] ^= 1;
    n = ze_rtu_read(1, regs, 1, req, 8, out, sizeof out);
    CHECK(n == 5 && out[1] == 0x83 && out[2] == 2 && !ze_crc16_modbus(out, n));
    {
        uint8_t inputs[] = {1, 4, 0, 0, 0, 1, 0x31, 0xca};
        n = ze_rtu_read(1, regs, 3, inputs, 8, out, sizeof out);
        CHECK(n == 7 && out[1] == 4 && out[3] == 0x12 && out[4] == 0x34);
    }
    {
        uint8_t bits[] = {1, 1, 0, 0, 0, 3, 0x7c, 0x0b};
        n = ze_rtu_read(1, regs, 3, bits, 8, out, sizeof out);
        CHECK(n == 6 && out[2] == 1 && out[3] == 3);
    }
}

int main(void) {
    fifo(); timing(); filter(); lines(); named_csv(); timed_csv(); rtu();
    printf("C core: %u checks, %u failures\n", checks, failures);
    return failures != 0;
}
