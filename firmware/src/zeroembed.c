#include "zeroembed.h"

int ze_ring_init(ze_ring *r, uint8_t *storage, size_t size) {
    if (!r || !storage || !size) return 0;
    r->bytes = storage;
    r->capacity = size;
    r->head = r->tail = r->used = 0;
    return 1;
}

int ze_ring_push(ze_ring *r, uint8_t byte) {
    if (r->used == r->capacity) return 0;
    r->bytes[r->head] = byte;
    if (++r->head == r->capacity) r->head = 0;
    ++r->used;
    return 1;
}

int ze_ring_pop(ze_ring *r, uint8_t *byte) {
    if (!r->used || !byte) return 0;
    *byte = r->bytes[r->tail];
    if (++r->tail == r->capacity) r->tail = 0;
    --r->used;
    return 1;
}

int ze_periodic(uint32_t *anchor, uint32_t now, uint32_t period) {
    const uint32_t elapsed = now - *anchor;
    if (!period || elapsed < period) return 0;
    *anchor = now - (elapsed % period);
    return 1;
}

int ze_button_poll(ze_button *key, int down, uint32_t now,
                   uint32_t debounce, uint32_t hold) {
    if (key->raw != !!down) {
        key->raw = (uint8_t)!!down;
        key->changed = now;
    }
    if (key->stable != key->raw && (uint32_t)(now - key->changed) >= debounce) {
        key->stable = key->raw;
        key->pressed = now;
        key->held = 0;
        return key->stable ? ZE_PRESS : ZE_RELEASE;
    }
    if (hold && key->stable && key->raw && !key->held &&
        (uint32_t)(now - key->pressed) >= hold) {
        key->held = 1;
        return ZE_HOLD;
    }
    return 0;
}

int ze_average_init(ze_average *avg, int16_t *storage, uint16_t size) {
    if (!avg || !storage || !size) return 0;
    avg->samples = storage;
    avg->size = size;
    avg->count = avg->next = 0;
    avg->sum = 0;
    return 1;
}

int16_t ze_average_push(ze_average *avg, int16_t sample) {
    if (avg->count == avg->size) avg->sum -= avg->samples[avg->next];
    else ++avg->count;
    avg->sum += sample;
    avg->samples[avg->next] = sample;
    if (++avg->next == avg->size) avg->next = 0;
    return (int16_t)(avg->sum / (int32_t)avg->count);
}

int ze_line_feed(ze_line *line, uint8_t byte) {
    if (byte == '\n' || byte == '\r') {
        const int result = line->invalid ? -1 : (line->length != 0);
        line->text[line->length] = '\0';
        line->length = line->invalid = 0;
        return result;
    }
    if (byte < 32 || byte > 126 || line->length >= sizeof(line->text) - 1)
        line->invalid = 1;
    if (!line->invalid) line->text[line->length++] = (char)byte;
    return 0;
}

size_t ze_csv(char *out, size_t capacity, const int16_t *values, size_t count) {
    size_t i, pos = 0;
    if (!out || !values || !count) return 0;
    for (i = 0; i < count; ++i) {
        char digits[5];
        int n = 0;
        int32_t v = values[i];
        if (v < 0) {
            if (pos == capacity) return 0;
            out[pos++] = '-';
            v = -v;
        }
        do {
            digits[n++] = (char)('0' + (v % 10));
            v /= 10;
        } while (v);
        if (capacity - pos < (size_t)n + 2) return 0;
        while (n) out[pos++] = digits[--n];
        out[pos++] = i + 1 == count ? '\n' : ',';
    }
    out[pos] = '\0';
    return pos;
}

static int label_char(char c, size_t offset) {
    if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
        return 1;
    return offset && (c == '_' || c == '-' || c == '.' || c == '/' || c == '%');
}

size_t ze_named_csv(char *out, size_t capacity, const ze_channel *channels, size_t count) {
    size_t i, j, pos = 0;
    if (!out || !channels || !count || count > 8) return 0;
    for (i = 0; i < count; ++i) {
        const char *label = channels[i].name;
        const int32_t value = channels[i].value;
        const uint8_t precision = channels[i].decimals;
        uint32_t magnitude = value < 0 ? 0u - (uint32_t)value : (uint32_t)value;
        char digits[10];
        size_t n = 0;
        if (!label || !*label || precision > 9) return 0;
        for (j = 0; label[j]; ++j) {
            if (j >= 24 || !label_char(label[j], j) || pos == capacity) return 0;
            out[pos++] = label[j];
        }
        for (j = 0; j < i; ++j) {
            const char *other = channels[j].name;
            size_t k = 0;
            while (label[k] && label[k] == other[k]) ++k;
            if (label[k] == other[k]) return 0;
        }
        do {
            digits[n++] = (char)('0' + magnitude % 10u);
            magnitude /= 10u;
        } while (magnitude || n <= precision);
        /* Colon, sign, decimal point, digits, separator and trailing NUL. */
        if (capacity - pos < n + 3u + (value < 0) + (precision != 0)) return 0;
        out[pos++] = ':';
        if (value < 0) out[pos++] = '-';
        while (n) {
            if (n == precision) out[pos++] = '.';
            out[pos++] = digits[--n];
        }
        out[pos++] = i + 1 == count ? '\n' : ',';
    }
    out[pos] = '\0';
    return pos;
}

size_t ze_timed_csv(char *out, size_t capacity, uint32_t sequence, uint32_t sampled_ms,
                    const ze_channel *channels, size_t count) {
    size_t pos = 1, i, payload;
    if (!out || !capacity) return 0;
    out[0] = '@';
    for (i = 0; i < 2; ++i) {
        char digits[10];
        size_t n = 0;
        uint32_t value = i ? sampled_ms : sequence;
        do {
            digits[n++] = (char)('0' + value % 10u);
            value /= 10u;
        } while (value);
        if (capacity - pos <= n) return 0;
        while (n) out[pos++] = digits[--n];
        out[pos++] = i ? '|' : ',';
    }
    payload = ze_named_csv(out + pos, capacity - pos, channels, count);
    return payload ? pos + payload : 0;
}
