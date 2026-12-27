#ifndef ZE_NODE_H
#define ZE_NODE_H
#include "zeroembed.h"
#ifdef __cplusplus
extern "C" {
#endif

/* Reference node used by the examples. Three signed samples, station 1.
 * The simple multiplexing of ASCII and 8-byte read requests is demo-only. */
typedef struct {
    ze_line command;
    uint32_t last, period;
    uint16_t regs[5];
    uint8_t raw[8], received, streaming;
} ze_node;
void ze_node_init(ze_node *node, uint32_t now_ms);
void ze_node_abort_frame(ze_node *node);
/* Use a separate output buffer of at least 32 bytes. Send exactly the return count. */
size_t ze_node_feed(ze_node *node, uint8_t byte, uint8_t *out, size_t capacity);
size_t ze_node_sample(ze_node *node, uint32_t now_ms, const int16_t values[3],
                      uint8_t *out, size_t capacity);

#ifdef __cplusplus
}
#endif
#endif
