#include "ze_node.h"

void ze_node_abort_frame(ze_node *node) {
    node->received = 0;
    node->command.length = node->command.invalid = 0;
}

void ze_node_init(ze_node *node, uint32_t now_ms) {
    ze_node_abort_frame(node);
    node->last = now_ms;
    node->regs[0] = node->regs[1] = node->regs[2] = 0;
    node->regs[3] = 40;
    node->period = 40;
    node->regs[4] = node->streaming = 1;
}

static int same(const char *s, const char *word) {
    while (*s && *s == *word) { ++s; ++word; }
    return *s == *word;
}

static const char *command(ze_node *node) {
    const char *s = node->command.text;
    if (same(s, "PING")) return "PONG\n";
    if (same(s, "INFO")) return "ZeroEmbed 1.0\n";
    if (same(s, "START") || same(s, "STOP")) {
        node->streaming = (uint8_t)same(s, "START");
        node->regs[4] = node->streaming;
        return node->streaming ? "OK START\n" : "OK STOP\n";
    }
    if (s[0] == 'R' && s[1] == 'A' && s[2] == 'T' && s[3] == 'E' && s[4] == ' ') {
        uint32_t value = 0;
        s += 5;
        while (*s >= '0' && *s <= '9') {
            value = value * 10u + (uint32_t)(*s++ - '0');
            if (value > 5000) return "ERR RATE\n";
        }
        if (*s || value < 10) return "ERR RATE\n";
        node->period = value;
        node->regs[3] = (uint16_t)value;
        return "OK RATE\n";
    }
    return "ERR CMD\n";
}

size_t ze_node_feed(ze_node *node, uint8_t byte, uint8_t *out, size_t capacity) {
    const char *reply;
    int result;
    size_t n = 0;
    if (node->received || (byte == 1 && !node->command.length && !node->command.invalid)) {
        node->raw[node->received++] = byte;
        if (node->received < sizeof node->raw) return 0;
        node->received = 0;
        return ze_rtu_read(1, node->regs, 5, node->raw, sizeof node->raw, out, capacity);
    }
    result = ze_line_feed(&node->command, byte);
    if (!result) return 0;
    reply = result < 0 ? "ERR LINE\n" : command(node);
    while (*reply && n < capacity) out[n++] = (uint8_t)*reply++;
    return *reply ? 0 : n;
}

size_t ze_node_sample(ze_node *node, uint32_t now_ms, const int16_t values[3],
                      uint8_t *out, size_t capacity) {
    unsigned i;
    if (!ze_periodic(&node->last, now_ms, node->period)) return 0;
    for (i = 0; i < 3; ++i) node->regs[i] = (uint16_t)values[i];
    return node->streaming ? ze_csv((char *)out, capacity, values, 3) : 0;
}
