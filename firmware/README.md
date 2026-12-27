# ZeroEmbed C99

[Windows 调试台和源码](https://github.com/woaidaiwei1234/ZeroEmbed) · [下载](https://github.com/woaidaiwei1234/ZeroEmbed/releases) · [接入说明](https://github.com/woaidaiwei1234/ZeroEmbed/blob/main/docs/GUIDE.md)

给裸机或 RTOS 工程用的 C99 小库。`src/` 只依赖 `stdint.h` 和 `stddef.h`，无需动态分配、全局单例、浮点格式化或指定芯片的 HAL。C++ 可直接包含头文件。示例中的桌面节点另需系统套接字库和数学库。

## 把三条曲线送到电脑

1. 把 [src/zeroembed.c](src/zeroembed.c) 加入工程，把 `src/` 加到头文件目录。
2. 加入 [examples/telemetry.c](examples/telemetry.c)，用平台的 UART 发送函数实现 `uart_write`。若使用异步 DMA，应在返回前复制到由驱动持有的缓冲区。示例的 `line` 位于栈上。
3. 在主循环里按固定周期调用 `report(a, b, c)`。PC 端按 F2 选串口，双方串口参数保持一致。收到 `-10,42,305` 加换行后，调试台会按 CH1、CH2、CH3 绘图。

```c
#include "zeroembed.h"
extern void report(int16_t a, int16_t b, int16_t c);

void app_poll(uint32_t now_ms, int16_t x, int16_t y, int16_t z) {
    static uint32_t anchor;
    if (ze_periodic(&anchor, now_ms, 40)) report(x, y, z);
}
```

`ze_csv` 接受有符号 16 位整数，末尾写入 LF 和 NUL，返回值包含 LF，不含 NUL。为 N 路预留至少 `7 * N + 1` 字节可以覆盖每个值为 `-32768` 的情况。返回 0 时丢弃此次输出。调试台另可直接接收带小数点或 UTF-8 名称的文本行。

## 命名通道和小数

1.1 新增 `ze_named_csv`。数值用带符号 32 位整数保存，`decimals` 表示从右边数的小数位数，范围为 0 到 9。无需浮点格式化。下面的调用产生 `temp_C:-0.05,bat_V:3.300,rpm:1200`，末尾带 LF。

```c
const ze_channel channels[] = {
    {"temp_C", -5, 2},
    {"bat_V", 3300, 3},
    {"rpm", 1200, 0}
};
char line[64];
size_t n = ze_named_csv(line, sizeof line, channels, 3);
if (n != 0) uart_write((const uint8_t *)line, n);
```

可用 [telemetry.c](examples/telemetry.c) 中的 `report_named` 直接发送。每行 1 到 8 个通道，名称唯一，1 到 24 个 ASCII 字母、数字或 `_-./%`，首字符须为字母或数字。通道名字符串需以 NUL 结尾。一般情形预留 `38 * N + 1` 字节可覆盖最长名称和负数。输出缓冲区与输入分开。返回值含 LF、不含 NUL，返回 0 表示输入非法或空间不足，丢弃部分结果。

### 采样时间与序号

1.3 新增 `ze_timed_csv`。使用 `uint32_t` 序号、采样时刻（毫秒），其余规则与 `ze_named_csv` 一致。前缀最长 23 字节，包含分隔符。每次采样时就读取时钟并递增序号，即使发送失败也不回收序号。多字节计数器在 8 位 MCU 上读取时应由调用方保证一致性。

```c
const ze_channel data[] = {{"cmd", 50, 0}, {"rpm", 486, 0}};
char text[64];
size_t bytes = ze_timed_csv(text, sizeof text, 7, 240, data, 2);
if (bytes) uart_write((const uint8_t *)text, bytes);
```

输出 `@7,240|cmd:50,rpm:486` 加 LF。计数器自然回绕，主机按无符号差分处理。测量时将采样时间随采样值一同送入队列，避免把发送时刻写成采样时刻。可直接改用 [report_timed](examples/telemetry.c)。

电脑端可按名称选触发源。为了保留同一组曲线，请在一段采集内使用相同的通道名称与顺序。`INFO` 仍返回示例线协议的版本 `ZeroEmbed 1.0`。

## 直接跑一个节点

**Arduino Uno**　C99 发布包内的 `ZeroEmbed/` 就是库根目录。可用 Arduino IDE 的「添加 .ZIP 库」导入，或把解压后的整个文件夹放到草图簿的 `libraries/`。打开 [SerialNode.ino](examples/SerialNode/SerialNode.ino)，三路输入来自计时器，可换成自己的采样函数。串口参数是 115200、8N1。无需接入外部传感器。

如果使用 [Arduino CLI](https://docs.arduino.cc/arduino-cli/getting-started/)，在库根目录执行以下命令可只编译，保留板子上的原程序。

```sh
arduino-cli core update-index
arduino-cli core install arduino:avr@1.8.8
arduino-cli compile --fqbn arduino:avr:uno --library . examples/SerialNode
```

**电脑本地**　便携包带有 `ZeroNode.exe`。也可以在本目录用 CMake 3.16+ 自行构建 [examples/host.c](examples/host.c)。Python 3 可用时会追加一次 TCP 往返测试。

```sh
cmake -S . -B build
cmake --build build --config Release
cd build
ctest -C Release --output-on-failure
```

运行生成的 `ZeroNode`，多配置构建通常位于 `Release/`。在调试台按 F2，选 TCP 客户端，连 `127.0.0.1` 的 `37121` 端口。程序只监听本机回环地址，逐个处理连接。可以传入新端口，参数 `0` 会让操作系统分配端口并打印出来。Ctrl+C 退出。传输内容是串口原始字节，没有 Modbus TCP 的 MBAP 报头。

## 参考节点协议

内置模拟设备、独立的 C 节点和 Arduino 示例都接受下列大写文本，以 LF、CR 或 CRLF 结尾。波形各自生成，数值不要求相同。默认每 40 ms 发送一行三路数据。

| 发送 | 回复 | 行为 |
| --- | --- | --- |
| `PING` | `PONG` | 检查双向链路 |
| `INFO` | `ZeroEmbed 1.0` | 读取协议示例的版本 |
| `STOP` | `OK STOP` | 暂停主动上报，仍更新采样寄存器 |
| `START` | `OK START` | 恢复上报 |
| `RATE 100` | `OK RATE` | 改为 100 ms，接受十进制 10 到 5000 ms |

在示例中，先发 `STOP` 便于观察二进制帧。站号 1，地址 0、1、2 分别是三路通道最近一次读数的 16 位表示，地址 3 是周期毫秒数，地址 4 是上报开关。功能 03 和 04 共用这个表。01 和 02 逐个判断各元素是否非零，按低位在前打包。读取 0 到 4 的请求是 `01 03 00 00 00 05 85 C9`。恢复上报用 `START`。

[ze_node.c](src/ze_node.c) 仅演示文本与二进制共用一条链路。行首 `0x01` 触发 8 字节请求接收，两个示例在二进制帧中断超过 500 ms 时调用 `ze_node_abort_frame`。这个超时只用于演示恢复。接入真实 RTU 总线时，使用独立的 RTU 链路，由串口驱动处理静默间隔、完整帧和收发方向，再调用 `ze_rtu_read`。避免主动推送文本和 CSV。时序见 [Modbus 串行规范 V1.02](https://www.modbus.org/file/secure/modbusoverserial.pdf)。

## 按需选择模块

| 所在文件 | 调用方式与约束 |
| --- | --- |
| [zeroembed.c](src/zeroembed.c) | `ze_ring_init` 传入字节区和实际容量。队满时 `ze_ring_push` 返回 0，旧数据保留。`ze_ring_pop` 返回 0 表示无数据或输出指针无效。 |
| 同上 | `ze_periodic` 使用无符号 32 位时间差。延迟时跳过漏掉的周期并保留相位。周期为 0 时停用。必须在计数器回绕一圈前检查，保证与基准的真实间隔小于一个周期计数空间。 |
| 同上 | 对 `ze_button` 清零后调用 `ze_button_poll`，传入非零表示按下。返回 `ZE_PRESS`、`ZE_RELEASE`、`ZE_HOLD` 或 0。消抖后开始计算长按，一次按下只产生一次长按，阈值 0 停用长按。 |
| 同上 | `ze_average_init` 传入 `int16_t` 数组和元素个数。`ze_average_push` 返回已有样本的滑动均值，32 位求和，向零取整。 |
| 同上 | 对 `ze_line` 清零后逐字节调用 `ze_line_feed`。返回 1 时立即读取 `text`。最多 63 个可打印 ASCII 字符，过长或非法的整行在行尾返回 -1。 |
| [ze_protocol.c](src/ze_protocol.c) | `ze_crc16_modbus`、`ze_crc16_ccitt_false`、`ze_crc32` 对 ASCII `123456789` 的结果分别为 `4B37`、`29B1`、`CBF43926`。 |
| 同上 | `ze_rtu_read` 接收独立的输入和输出缓冲区及完整的 8 字节请求。返回回复长度，0 表示保持静默。读 125 个寄存器或 2000 位时需 255 字节输出空间。 |
| [ze_node.c](src/ze_node.c) | 与前两个文件一起编译。先 `ze_node_init`，再对每个接收字节调用 `ze_node_feed`，在主循环调用 `ze_node_sample`。以各函数的返回长度发送。示例使用独立的 64 字节输出区。 |

所有权与并发策略由调用方管理。始终使用有效指针，保持缓冲区和状态对象存活。多个任务或中断同时访问同一可变对象时请在平台层串行化访问。环形队列使用共享计数器，没有内置原子操作。

CMake 工程可用 `add_subdirectory(路径/ZeroEmbed)` 和 `target_link_libraries(app PRIVATE zeroembed)`。作为子项目或交叉编译时只生成静态库。更细的接口约定见 [zeroembed.h](src/zeroembed.h) 和 [ze_node.h](src/ze_node.h)。

## 验证边界

提供原生测试、Cortex-M3 指令模拟、Arduino Uno 编译和 AVR USART 模拟，运行方式见[验证手册](https://github.com/woaidaiwei1234/ZeroEmbed/blob/main/docs/VALIDATION.md)。未验证实体板的电平、驱动、串口时序、方向切换和硬件复位行为。

MIT · Copyright (c) 2026 woaidaiwei1234 · [许可证](https://github.com/woaidaiwei1234/ZeroEmbed/blob/main/LICENSE)
