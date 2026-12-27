## ZeroEmbed 1.3.0

对比两组 PID 阶跃，检查板端采样节奏，让同一张点表读取 RTU 或标准 Modbus TCP 设备。

| 下载 | 内容 |
| --- | --- |
| [Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/ZeroEmbed-1.3.0-win-x64.zip) | 中文调试台、三个运行库、命令行工具、C 模拟节点、板端源码与示例 |
| [C99 板端库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/ZeroEmbed-1.3.0-C99.zip) | 头文件、实现、移植示例和测试，可导入 Arduino IDE |
| [SHA256 校验和](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.3.0/SHA256SUMS.txt) | 两个 ZIP 的 SHA-256 |

### 上手试试

1. **阶跃与时序**　点「示例」看两条模拟风扇曲线。A 和 B 的超调分别为 27.44% 和 4.28%。切换 ±2% 和 ±5% 误差带，或对齐第二段下降阶跃，导出测量值。
2. **采样时序**　切到记录 B，筛出一次缺号、一次重复、两次回绕和两处间隔异常。C99 的 `ze_timed_csv` 支持序号与采样毫秒，原有上报方式仍然可用。两端时钟未经同步，不能从中推断单向延迟。
3. **Modbus 点表**　用模拟设备读一轮，核对同一周期的 40 ms 和 0.04 s。对接标准 TCP 服务器时，按 F2 连接目标后在点表页选 MBAP。RTU 透传和 ZeroNode 继续使用 RTU 模式。点表只提供功能 01 至 04 的读取。

新增离线命令 `ze step`、`ze timing`、`ze points`。使用 CSV 点表和设备工程保存地址、类型、换算系数与单位。示例和说明随包附带。

通过模拟数据、本机 RTU 和 MBAP 回环、C99 及 Cortex-M3 模拟测试。尚未接实体电机、PLC、串口或 RS-485 总线验收。

完整解压到新目录，保留三个 DLL 与 ZeroEmbed.exe 在一起。适用 Windows 10/11 x64 和 .NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。

[源码](https://github.com/woaidaiwei1234/ZeroEmbed/tree/v1.3.0) · [使用指南](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.3.0/docs/GUIDE.md) · [验证方法](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.3.0/docs/VALIDATION.md) · [English](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.3.0/README.en.md) · [MIT](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.3.0/LICENSE) · [第三方组件](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.3.0/THIRD-PARTY-NOTICES.txt)
