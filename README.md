# ZeroEmbed

**Windows 便携嵌入式调试台 + 可移植 C99 库**　[English](README.en.md) · [使用指南](docs/GUIDE.md) · [板端移植](firmware/README.md) · [验证说明](docs/VALIDATION.md)

从串口里一行 `24.5,300,0.83` 开始，把三条曲线画出来。遇到异常，保存收发记录，逐条回放，双击原始数据检查字节序、CRC 和寄存器位。手边没有开发板时，内置模拟设备和独立 C 节点都能跑起来。

**[下载 Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/ZeroEmbed-1.3.0-win-x64.zip)**　·　[仅下载 C99 库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/ZeroEmbed-1.3.0-C99.zip)　·　[SHA-256](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/SHA256SUMS.txt)　·　[所有版本](https://github.com/woaidaiwei1234/ZeroEmbed/releases)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/media/workbench-night.png">
  <img src="docs/media/workbench.png" alt="ZeroEmbed 串口与波形，内置模拟设备输出三路实时数据">
</picture>

## 1.3 新功能

- **阶跃对比**　在两份记录里选择指令、反馈和跳变点。对齐风扇响应，看哪组超调小、哪组到达目标快。附[模拟原始响应](samples/fan-step.csv)与[带设备时钟的对照记录](samples/fan-timed.csv)。
- **采样时序**　C99 库加入 `ze_timed_csv`，同时保留序号、板端采样时间和主机收包时间。用间隔曲线区分批量收包与采样抖动。
- **Modbus 点表**　[CSV 点表](samples/points.csv)同时支持 RTU 和标准 Modbus TCP。只读 01 到 04，顺序轮询、换算工程量、显示上次有效时间，可随设备配置保存。

| [对齐两组阶跃](docs/media/steps.png) | [核对采样时刻](docs/media/timing.png) |
| --- | --- |
| ![阶跃 A/B 对比](docs/media/steps.png) | ![采样和接收时间间隔](docs/media/timing.png) |

## 设备与协议

- **设备与协议**　按 Ctrl+9 保存连接参数和指令。配置帧头、定长或变长、字节序与校验，点字段查看原始字节。应用 [传感器配置](samples/sensor.zeprofile) 再回放 [分包示例](samples/sensor.zcap)，直接画出温度与转速。
- **自动测试**　先用「示例记录」验证回复和寄存器，再选择在线运行。每一步都有发送前预览，出错会停止后续步骤，可导出报告。
- **事件日志**　打开 [过温样本](samples/events.zcap)，筛选 ERROR，选择故障行即可查看附近采样，保存故障前后的原始收发。

| [二进制协议](docs/media/frames.png) | [事件日志](docs/media/events.png) |
| --- | --- |
| ![解帧与字节定位](docs/media/frames.png) | ![过温日志和关联波形](docs/media/events.png) |

## 记录与分析

- **长时录制**　按 Ctrl+R 从此刻开始写盘。收发数据自动分卷，冻结画面、清空缓存或切换页面都能继续录制。回放页可以切换分卷、合并导出 CSV。
- **波形分析**　滚轮缩放，拖动平移，双击查看全部。闪电按钮设置上升沿或下降沿单次触发。「统计」查看当前区间各通道的最小值、最大值、平均值、峰峰值和有效值。
- **Modbus 连续读取**　按设备响应节奏轮询。点击寄存器查看趋势，可切换 Int16、UInt32、Float32 等格式和四种字节顺序。监视最近 100 帧，导出最近 120 次成功读数。
- **Material Design 3**　工具页统一使用卡片、主题色和图标。右上角切换深浅色，小窗口自动折叠导航。完整解压后可离线使用，三个 DLL 需要与主程序放在一起。

## 先试一次

完整解压便携包，打开 **`ZeroEmbed.exe`**。面向 Windows 10/11 x64，需 .NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。首次启动使用模拟数据，连接设备和发送指令均由你发起。

1. **看往返**　点「发送」，将预填的 `PING` 发给模拟设备。按 Ctrl+F 筛选 `PONG`。
2. **读寄存器**　按 Ctrl+3，点「连续读取」，选中一行查看趋势，再点「停止读取」。地址 0 到 2 是三路读数，地址 3 是上报周期，地址 4 是上报开关。
3. **留现场**　按 Ctrl+S 保存 `.zcap`。在 Ctrl+2 对应的回放页打开它，或直接试试 [bench.zcap](samples/bench.zcap)。回放不会向设备发送数据。
4. **测一次超调**　把 [fan-step.csv](samples/fan-step.csv) 拖入回放页，双击曲线看全程。这份模拟数据在 2 s 时将转速设定从 25% 调到 75%，反馈在 2.65 s 达到 88.72%。
5. **换成独立进程**　启动同目录的 `ZeroNode.exe`，在调试台按 F2，选 TCP 客户端，连接 `127.0.0.1` 的 `37121` 端口。发送 `RATE 100`，再读地址 3，应该看到 100。

## 调试台里有什么

| 入口 | 用途 |
| --- | --- |
| [串口与波形](docs/media/workbench.png) | 串口 / 原始 TCP，文本与 HEX 收发，常用指令、有限次定时发送，1 到 8 路曲线、触发与区间统计、CSV 和 PNG |
| [设备与协议](docs/media/project.png) | 保存或导入设备配置、USB 序列号辅助匹配、二进制协议和解码预览 |
| [自动测试](docs/media/checks.png) | 在线发送前确认，离线匹配、超时与数值范围检查、报告 |
| [事件日志](docs/media/events.png) | 模块和级别筛选、错误行定位、波形与片段导出 |
| [阶跃与时序](docs/media/steps.png) | 上升与下降、超调与调节时间、稳态误差、设备序号、回绕与疑似漏样 |
| [Modbus 点表](docs/media/points.png) | CSV 点位定义、多区间只读轮询、RTU 或 MBAP、趋势和历史导出 |
| [捕获回放](docs/media/replay.png) | 拖入 `.zcap` 或 [波形 CSV](docs/media/fan-step.png)，逐条或变速播放，按卷查看与合并导出 |
| [Modbus RTU](docs/media/rtu.png) | 01 到 04 单次或连续读取，总线监视、变化标记、选中行趋势和异常解析 |
| [字节与校验](docs/media/bytes.png) | HEX、UTF-8、Base64、C 数组，九种校验，四种字节序和 float32 |
| [寄存器位](docs/media/bits.png) | 8 / 16 / 32 位，位域掩码、修改预览、C 函数和大小端字节 |
| [固件转换](docs/media/firmware.png) | BIN、Intel HEX、C 数组导出，稀疏地址图、空洞填充、CRC-32 和 SHA-256 |
| [电子计算](docs/media/calc.png) | PWM、UART、ADC、[分压](docs/media/divider.png)、LED、RC、I²C 和 NTC |
| [板端接入](docs/media/guide.png) | 串口上报代码、示例命令和寄存器表，按 F1 随时查看 |

| [连续读寄存器](docs/media/rtu.png) | [分析阶跃响应](docs/media/fan-step.png) |
| --- | --- |
| ![RTU 读寄存器](docs/media/rtu.png) | ![模拟风扇响应](docs/media/fan-step.png) |
| [修改位域](docs/media/bits.png) | [估算分压](docs/media/divider.png) |
| ![位编辑与代码](docs/media/bits.png) | ![电阻分压图](docs/media/divider.png) |

## 接入自己的板子

板子能输出带换行的数字就可以直接接入。也可把 [firmware/src](firmware/src) 加到工程，按 [telemetry.c](firmware/examples/telemetry.c) 实现串口发送。C99 库提供固定缓冲队列、周期计时、按键消抖、滑动均值、行解析、CSV 编码、CRC 和只读 RTU 应答，不依赖动态内存或指定 HAL。

```c
/* Outputs temp_C:24.60,bat_V:3.300,rpm:1200 followed by LF. */
const ze_channel samples[] = {
    {"temp_C", 2460, 2}, {"bat_V", 3300, 3}, {"rpm", 1200, 0}
};
char line[64];
size_t n = ze_named_csv(line, sizeof line, samples, 3);
if (n) uart_write((const uint8_t *)line, n);
```

`ze_named_csv` 使用定点整数输出命名通道，无需浮点格式化。只上报整数时也可继续用 `ze_csv`。

[Arduino Uno 示例](firmware/examples/SerialNode/SerialNode.ino) 使用 115200、8N1。F2 选串口，点「常用」可导入 [node.zecmd](samples/node.zecmd)。移植时先读[接口约定和示例协议](firmware/README.md)。

## 在脚本里用

便携包内的 `ze.exe` 只做离线计算。以下命令可在包目录的 PowerShell 运行。

```powershell
.\ze.exe crc --text "123456789"
.\ze.exe rtu 1 3 0 2
.\ze.exe inspect .\samples\layout.hex
.\ze.exe convert .\samples\layout.hex .\image.bin --fill 0xFF
.\ze.exe csv .\samples\bench.zcap .\wave.csv
.\ze.exe series .\samples\bench.zcap .\all.csv
```

## 从源码构建

Windows x64 上用 `.\build.cmd quick` 编译 GUI 和 CLI，产物在 `build\`。首次构建 GUI 从 NuGet 官方源自动下载固定版本，并验证包和 DLL 的摘要。后续可复用本地副本。CLI 和 C99 无需 UI 依赖。运行 `.\build.cmd` 会追加核心、WPF 和成品测试。构建独立 C 节点用 CMake。完整打包和跨平台测试见[验证说明](docs/VALIDATION.md)及 [GitHub Actions](https://github.com/woaidaiwei1234/ZeroEmbed/actions/workflows/check.yml)。

```sh
cmake -S firmware -B build/native
cmake --build build/native --config Release
ctest --test-dir build/native -C Release --output-on-failure
```

## 使用边界

- 收发缓存最多 12000 条或 4 MiB，波形保留最近 30000 行。需要保存更长的会话时请在采集前按 Ctrl+R。单次上限为 1 GiB 原始字节，实际文件还包含时间戳、方向和 Base64 编码。日志里的每条记录对应一次 I/O，协议帧可能跨记录。
- 两个 Modbus 面板仅提供读取。连接透明串口桥时选择 RTU，直连标准 Modbus TCP 服务器时在点表页选择 MBAP。原始发送区可以写任意字节，发往实机前请确认含义。固件工具只转换本地文件。
- 已做本地 TCP 联调、Cortex-M3 与 Arduino Uno 指令模拟。**尚未在实体开发板、USB 转串口或 RS-485 总线上验收。**

## 项目参考与许可

阶跃、时间和点表的设计参考 [python-control](https://github.com/python-control/python-control)、[Teleplot](https://github.com/nesnes/teleplot)、[ModbusScope](https://github.com/ModbusScope/ModbusScope) 和 [PyModbus](https://github.com/pymodbus-dev/pymodbus)。计算口径见使用指南。

设备配置、帧定义、应答匹配和日志过滤分别参考 [tio](https://github.com/tio/tio)、[QAmigo](https://github.com/QAmigo/QAmigo)、[TinyFrame](https://github.com/MightyPork/TinyFrame)、[pytest-embedded](https://github.com/espressif/pytest-embedded) 和 [EasyLogger](https://github.com/armink/EasyLogger) 的工作流程，在 ZeroEmbed 内独立实现。

界面直接使用 [Material Design in XAML Toolkit 5.4.0](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit/releases/tag/v5.4.0) 的主题、按钮、图标、卡片和消息条。随包组件的版本、署名和许可见 [第三方说明](THIRD-PARTY-NOTICES.txt)。

工作流程参考了 [Serial Studio 的 CSV 导出与回放](https://github.com/Serial-Studio/Serial-Studio/blob/master/doc/help/CSV-Export-Playback.md)、[PlotJuggler 的时间序列浏览](https://github.com/PlotJuggler/PlotJuggler) 和 [QModMaster 的轮询与总线监视](https://github.com/elbarbas/QModMaster)。这三部分均在 ZeroEmbed 内独立实现。`.zcap` 与波形 CSV 的格式见[使用指南](docs/GUIDE.md)。

[MIT](LICENSE) · Copyright (c) 2026 woaidaiwei1234
