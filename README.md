# ZeroEmbed

**Windows 便携嵌入式调试台 + 可移植 C99 库**　[English](README.en.md) · [使用指南](docs/GUIDE.md) · [板端移植](firmware/README.md) · [验证说明](docs/VALIDATION.md)

从串口里一行 `24.5,300,0.83` 开始，把三条曲线画出来。遇到异常，保存收发记录，逐条回放，双击原始数据检查字节序、CRC 和寄存器位。手边没有开发板时，内置模拟设备和独立 C 节点都能跑起来。

**[下载 Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-win-x64.zip)**　·　[仅下载 C99 库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-C99.zip)　·　[SHA-256](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/SHA256SUMS.txt)　·　[所有版本](https://github.com/woaidaiwei1234/ZeroEmbed/releases)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/media/workbench-night.png">
  <img src="docs/media/workbench.png" alt="ZeroEmbed 串口与波形，内置模拟设备输出三路实时数据">
</picture>

## 先试一次

完整解压便携包，打开 **`ZeroEmbed.exe`**。面向 Windows 10/11 x64，需 .NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。首次启动使用模拟数据，连接设备和发送指令均由你发起。

1. **看往返**　点「发送」，将预填的 `PING` 发给模拟设备。按 Ctrl+F 筛选 `PONG`。
2. **读寄存器**　按 Ctrl+3，点「读取一次」。地址 0 到 2 是三路读数，地址 3 是上报周期，地址 4 是上报开关。
3. **留现场**　按 Ctrl+S 保存 `.zcap`。在 Ctrl+2 对应的回放页打开它，或直接试试 [bench.zcap](samples/bench.zcap)。回放不会向设备发送数据。
4. **换成真实链路**　启动同目录的 `ZeroNode.exe`，在调试台按 F2，选 TCP 客户端，连接 `127.0.0.1` 的 `37121` 端口。发送 `RATE 100`，再读地址 3，应该看到 100。

## 调试台里有什么

| 入口 | 用途 |
| --- | --- |
| [串口与波形](docs/media/workbench.png) | 串口 / 原始 TCP，文本与 HEX 收发，常用指令、有限次定时发送，1 到 8 路曲线、时间差测量、CSV 和 PNG |
| [捕获回放](docs/media/replay.png) | 保留时刻和方向，逐条或变速播放，导出 RX、TX 原始字节或带时间戳的 HEX |
| [Modbus RTU](docs/media/rtu.png) | 01 到 04 单次读取，离线组帧、CRC 校验与异常响应解析 |
| [字节与校验](docs/media/bytes.png) | HEX、UTF-8、Base64、C 数组，九种校验，四种字节序和 float32 |
| [寄存器位](docs/media/bits.png) | 8 / 16 / 32 位，位域掩码、修改预览、C 函数和大小端字节 |
| [固件转换](docs/media/firmware.png) | BIN、Intel HEX、C 数组导出，稀疏地址图、空洞填充、CRC-32 和 SHA-256 |
| [电子计算](docs/media/calc.png) | PWM、UART、ADC、[分压](docs/media/divider.png)、LED、RC、I²C 和 NTC |
| [板端接入](docs/media/guide.png) | 串口上报代码、示例命令和寄存器表，按 F1 随时查看 |

| [读取五个寄存器](docs/media/rtu.png) | [定位固件空洞](docs/media/firmware.png) |
| --- | --- |
| ![RTU 读寄存器](docs/media/rtu.png) | ![稀疏 HEX 预览](docs/media/firmware.png) |
| [修改位域](docs/media/bits.png) | [估算分压](docs/media/divider.png) |
| ![位编辑与代码](docs/media/bits.png) | ![电阻分压图](docs/media/divider.png) |

## 接入自己的板子

板子能输出带换行的数字就可以直接接入。也可把 [firmware/src](firmware/src) 加到工程，按 [telemetry.c](firmware/examples/telemetry.c) 实现串口发送。C99 库提供固定缓冲队列、周期计时、按键消抖、滑动均值、行解析、CSV 编码、CRC 和只读 RTU 应答，不依赖动态内存或指定 HAL。

```c
int16_t samples[] = {25, -3, 120};
char line[32];
size_t n = ze_csv(line, sizeof line, samples, 3);
if (n) uart_write((const uint8_t *)line, n);
```

[Arduino Uno 示例](firmware/examples/SerialNode/SerialNode.ino) 使用 115200、8N1。F2 选串口，点「常用」可导入 [node.zecmd](samples/node.zecmd)。移植时先读[接口约定和示例协议](firmware/README.md)。

## 在脚本里用

便携包内的 `ze.exe` 只做离线计算。以下命令可在包目录的 PowerShell 运行。

```powershell
.\ze.exe crc --text "123456789"
.\ze.exe rtu 1 3 0 2
.\ze.exe inspect .\samples\layout.hex
.\ze.exe convert .\samples\layout.hex .\image.bin --fill 0xFF
.\ze.exe csv .\samples\bench.zcap .\wave.csv
```

## 从源码构建

Windows x64 上用 `.\build.cmd quick` 编译 GUI 和 CLI，产物在 `build\`。运行 `.\build.cmd` 会追加核心、WPF 和成品测试。构建独立 C 节点用 CMake。完整打包和跨平台测试见[验证说明](docs/VALIDATION.md)及 [GitHub Actions](https://github.com/woaidaiwei1234/ZeroEmbed/actions/workflows/check.yml)。

```sh
cmake -S firmware -B build/native
cmake --build build/native --config Release
ctest --test-dir build/native -C Release --output-on-failure
```

## 使用边界

- 收发缓存最多 12000 条或 4 MiB，波形保留最近 30000 行。旧数据会移出，请及时保存。日志里的每条记录对应一次 I/O，协议帧可能跨记录。
- RTU 面板仅提供读取。TCP 连接传输原始字节，不支持带 MBAP 报头的 Modbus TCP。原始发送区可以写任意字节，发往实机前请确认含义。固件工具只转换本地文件。
- 已做本地 TCP 联调、Cortex-M3 与 Arduino Uno 指令模拟。**尚未在实体开发板、USB 转串口或 RS-485 总线上验收。**

[MIT](LICENSE) · Copyright (c) 2026 woaidaiwei1234
