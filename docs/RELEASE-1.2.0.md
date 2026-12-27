## ZeroEmbed 1.2.0

保存设备配置，解析自己的二进制协议，用同一份记录做自动检查和故障回放。

| 下载 | 内容 |
| --- | --- |
| [Windows x64 便携包](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.2.0/ZeroEmbed-1.2.0-win-x64.zip) | 中文调试台、三个运行库、命令行工具、C 模拟节点、板端源码与示例 |
| [C99 板端库](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.2.0/ZeroEmbed-1.2.0-C99.zip) | 头文件、实现、移植示例和测试，可导入 Arduino IDE |
| [SHA256 校验和](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.2.0/SHA256SUMS.txt) | 两个 ZIP 的 SHA-256 |

### 四个新工具

1. **设备工程**　用 Ctrl+9 保存串口、TCP、常用指令、解码规则和测试步骤。载入工程不会自动连接或发包。USB 标识仅用于辅助选串口。
2. **二进制解码**　应用 `samples/sensor.zeprofile`，再打开 `samples/sensor.zcap`。从分片中还原温度和转速，支持固定帧长、长度字段、校验、字节序和线性换算。
3. **自动测试**　切回文本数字后，点「示例记录」离线检查 PING 和寄存器。在线运行会先展示实际字节，确认后依次发送，遇到错误停止。结果可导出。
4. **事件日志**　打开「示例」，筛选 motor 模块的 ERROR，查看温度峰值 85 和前后波形，导出局部收发片段。分享前请检查工程、日志和报告中的敏感信息。

命令行新增 `ze test`、`ze events` 和 `ze series ... --profile`。原有采集、波形、RTU 读取和板端示例保留。已经用模拟设备、C 节点与本机 TCP 回环验证，实体串口、USB 重插和 RS-485 总线尚待实测。

完整解压到新目录，保留三个 DLL 与 ZeroEmbed.exe 在一起。适用 Windows 10/11 x64 和 .NET Framework 4.8 或更高的 4.x 运行时。程序未做代码签名。

[源码](https://github.com/woaidaiwei1234/ZeroEmbed/tree/v1.2.0) · [使用指南](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.2.0/docs/GUIDE.md) · [验证方法](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.2.0/docs/VALIDATION.md) · [English](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.2.0/README.en.md) · [MIT](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.2.0/LICENSE) · [第三方组件](https://github.com/woaidaiwei1234/ZeroEmbed/blob/v1.2.0/THIRD-PARTY-NOTICES.txt)
