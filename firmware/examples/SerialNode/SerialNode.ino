// ZeroEmbed reference stream. Replace only the three sample expressions
// with your sensor readings. No GPIOs are driven by this sketch.
#include <ze_node.h>

static ze_node node;
static uint32_t lastRx;
static uint8_t output[64];

void setup() {
  Serial.begin(115200);
  ze_node_init(&node, millis());
}

void loop() {
  uint32_t now = millis();
  if (node.received && (uint32_t)(now - lastRx) > 500U) ze_node_abort_frame(&node);
  for (int i = 0; i < 64 && Serial.available() > 0; ++i) {
    int byteIn = Serial.read();
    if (byteIn < 0) break;
    lastRx = now;
    size_t n = ze_node_feed(&node, (uint8_t)byteIn, output, sizeof output);
    if (n) Serial.write(output, n);
  }
  int16_t samples[3] = {
    (int16_t)(now / 20U % 100U),
    (int16_t)(now / 1000U % 2U ? 75 : 25),
    (int16_t)(now / 75U % 30U)
  };
  size_t n = ze_node_sample(&node, now, samples, output, sizeof output);
  if (n) Serial.write(output, n);
}
