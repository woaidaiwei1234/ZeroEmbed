## ZeroEmbed 1.0.0

第一版把 Windows 调试台、便携命令行和板端 C99 库放在一起。解压 Windows 包，直接打开 `ZeroEmbed.exe`。启动时显示三路模拟信号，点「发送」就能试一次 `PING` 和 `PONG`。

| 下载 | 内容 |
| --- | --- |
| [Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-win-x64.zip) | 中文调试台、`ze.exe`、本机 C 节点、板端源码、示例文件与离线指南 |
| [C99 库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-C99.zip) | 可独立集成的源码、Arduino Uno 草图、CMake 和测试 |
| [SHA-256](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/SHA256SUMS.txt) | 上述两个 ZIP 的校验和 |

### 可以试什么

- 按 F2 连接串口或原始 TCP，观察最多八路曲线。按 Ctrl+S 保存收发记录，Ctrl+2 回放。
- 按 Ctrl+3 读 Modbus RTU 寄存器。双击日志可继续检查字节序和 CRC。
- 查看寄存器位、生成 C 位域修改函数、转换 BIN 和 Intel HEX，计算 PWM、波特率和分压等参数。
- 打开 `ZeroNode.exe`，通过 `127.0.0.1:37121` 联调，或按 F1 接入自己的板子。

面向 Windows 10/11 x64，需 .NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。已验证本机 TCP、Cortex-M3 和 Arduino Uno 指令模拟。尚未在实体串口或 RS-485 总线上验收。RTU 面板仅支持 01 到 04 读取，固件工具不烧录。

[使用指南](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.0.0/docs/GUIDE.md) · [板端移植](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.0.0/firmware/README.md) · [验证方法](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.0.0/docs/VALIDATION.md) · [English](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.0.0/README.en.md) · [MIT](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.0.0/LICENSE)
