## ZeroEmbed 1.1.0

在电脑上持续记录串口数据，冻结波形查一次异常，或者连续读取寄存器观察趋势。新版采用 [Material Design in XAML 5.4.0](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit/releases/tag/v5.4.0)，保留中文界面、深浅色与免安装用法。

| 下载 | 内容 |
| --- | --- |
| [Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.1.0/ZeroEmbed-1.1.0-win-x64.zip) | 调试台、三个 UI 运行库、CLI、本机 C 节点、C99 源码和示例 |
| [C99 板端库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.1.0/ZeroEmbed-1.1.0-C99.zip) | 头文件、实现、移植示例和测试，可导入 Arduino IDE |
| [SHA256SUMS.txt](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.1.0/SHA256SUMS.txt) | 两个 ZIP 的 SHA-256 |

### 上手试试

1. 完整解压，保留三个 DLL 在 `ZeroEmbed.exe` 旁，运行主程序。默认使用模拟设备，无需接板。建议解压到新目录，旧版可继续独立运行。
2. 点波形上方的闪电，设置 CH1 上升沿、阈值 60。触发后用滚轮缩放，拖动平移，点「统计」查看峰峰值、均值和有效值，或导出可见区间。
3. 按 Ctrl+R 录制，再按一次结束。每卷最多 12,000 条或 4 MiB 原始字节，单次上限 1 GiB。按 Ctrl+2 切卷回放，或从首卷合并导出 CSV。命令行也可使用 `ze series first.zcap all.csv`。
4. 在回放页拖入 `samples/fan-step.csv`，双击看全程。这份模拟数据可以用来测量设定变化到转速峰值的时间。
5. 按 Ctrl+3 点「连续读取」，选一行查看趋势。可用 UInt16、Int16、UInt32、Int32 或 Float32 解码，查看最近 100 帧并导出最近 120 次成功读数。

C99 新增 `ze_named_csv`，使用整数和小数位数输出命名通道。示例见 [telemetry.c](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/firmware/examples/telemetry.c)。旧版 `.zcap`、`.zecmd` 与示例线协议保持兼容。

### 运行条件与验证边界

- Windows 10/11 x64，.NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。CLI 和板端库无需 Material 运行库。
- 录制包含原始收发字节，分享前请检查敏感内容。磁盘占用会大于原始字节量。当前 CSV 回放上限为 30,000 行，合并导出可超过此上限。
- RTU 工具仅提供功能 01 至 04 的读取。TCP 使用原始透传，不支持 MBAP 格式。连续读等待上一帧完成，超时、异常或切页后停止。
- 已用本机 TCP、独立 C 节点和加速的 24 小时时间轴测试。尚未在实体开发板、USB 串口或 RS-485 总线上验收。

[使用指南](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/docs/GUIDE.md) · [验证方法](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/docs/VALIDATION.md) · [English](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/README.en.md) · [MIT](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/LICENSE) · [第三方组件](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.1.0/THIRD-PARTY-NOTICES.txt)
