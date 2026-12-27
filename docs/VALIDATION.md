# 构建与验证

仓库的 [Check 工作流](../.github/workflows/check.yml) 为 Windows x64、Linux C99 / Cortex-M3、Arduino Uno 分别运行检查。每次提交的状态可在 [Actions](https://github.com/woaidaiwei1234/ZeroEmbed/actions/workflows/check.yml) 查看。以下均从仓库根目录执行。

## Windows 便携包

运行调试台只需 Windows x64 和 .NET Framework 4.8 或更高的 4.x 运行时。GUI 和 CLI 使用系统 Framework 编译器。首次构建 GUI 时，[Restore.cs](../tools/Restore.cs) 通过 HTTPS 下载 MaterialDesignThemes 5.4.0、MaterialDesignColors 5.4.0 和 Microsoft.Xaml.Behaviors.Wpf 1.1.142，无需另装 NuGet CLI。会核对每个包的 SHA-512 和 net462 DLL 的 SHA-256。后续优先使用 `build/` 中已验证的 DLL，其次使用 `build/nuget/` 中的包。`.\build.cmd cli` 和 `.\build.cmd core` 无需这些组件。完整打包还需 Visual Studio 2022 的 C++ 生成工具、Windows SDK、CMake 和 Python 3。1.3.0 的本地打包环境使用 Python 3.13。

```powershell
.\build.cmd quick
.\build.cmd
python tools/release.py --check
python tools/release.py --out dist/1.3.0
```

- `quick` 构建 `build\ZeroEmbed.exe`、`build\ze.exe` 及 GUI 运行库。无参数运行 `build.cmd` 会执行核心、WPF 和成品检查。单独运行时，若未设置 `ZE_NODE`，核心测试会略过外部 C 节点联调。
- `tools/release.py` 先用 MSVC 构建静态链接 C 运行库的 `ZeroNode.exe`，运行 CTest 并将 `ZE_NODE` 指向该文件，随后执行整套 Windows 测试。它会清除单个测试的筛选条件。加 `--screens` 可将 WPF 实际界面渲染到 `build/checks/`。
- 打包使用显式清单。`--check` 会临时创建并验证两个 ZIP。保留产物时选择空输出目录，包含便携目录、两个 ZIP 及 `SHA256SUMS.txt`。脚本不操作 Git、不上传文件。不同编译环境和构建时间可能产生不同摘要。
- `test/distribution.py` 将便携包解压到包含中文和空格的路径，检查三个 DLL 的摘要和许可，复制只用于验证的 `Smoke.exe` 到解压目录，用独立进程加载其中的 GUI 程序集，在其他工作目录检查运行库加载位置，执行 CLI、真实 TCP 往返及示例转换。另从解压后的 C99 包启动全新 CMake 构建。仅在信任待测程序时运行它。

### 核对发布文件

下载两个 ZIP 和 `SHA256SUMS.txt` 到同一个新目录，PowerShell 中可逐项比对。只下载其中一个时，直接运行 `Get-FileHash .\ZeroEmbed-1.3.0-win-x64.zip -Algorithm SHA256` 并对照对应行即可。校验和用于发现文件差异，本版本未做 Authenticode 签名。

```powershell
$files = "ZeroEmbed-1.3.0-win-x64.zip", "ZeroEmbed-1.3.0-C99.zip"
$sums = Get-Content -LiteralPath .\SHA256SUMS.txt
foreach ($file in $files) {
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($sums -cnotcontains "$hash  $file") { throw "Mismatch $file" }
    Write-Output "OK $file"
}
```

### 1.3.0 的测试范围

| 层次 | 覆盖内容 |
| --- | --- |
| Windows 核心 | 70 项测试，完整打包时启用外部 C 节点。包括协议边界、分片和错误帧、时间顺序、文本解码、数值、位域、文件读写、记录容量和导出。 |
| TCP 连续流 | 60000 行八通道数值，共 1968890 字节。比较原始收发内容与保存再读后的字节，验证最近 30000 个样本的保留顺序。该测试不测量硬件吞吐上限。 |
| 分卷录制 | 加速生成 24 小时的模拟时间戳，每秒一行，包含首尾两个端点。合并 8 卷后逐行核对 86,401 行。另测 4 MiB 换卷、同名冲突、缺卷、跨卷半行和数据预算。此项不代表连续运行 24 小时。 |
| 后台 I/O | 界面不消费队列时，通过 TCP 本机回环发送 1 MiB 随机数据和反向两字节，逐字节比较落盘结果。 |
| 端到端联调 | WPF 连接单独进程中的 ZeroNode，发 RATE 25，同时录制连续上报与至少 6 次 RTU 轮询。核对发出的每一帧、寄存器周期和重新打开的记录数。 |
| 设备与自动测试 | 工程往返、模拟的串口标识、多种字节序、二进制拆包与恢复、日志分片与片段回放。实际 TCP 回环验证分片回复、超时和停止后不再发送下一步。未接入 USB 设备实测。 |
| 采样时序和阶跃 | 两份风扇记录、上升和下降段、两种误差带、短窗口、分包、时钟与序号回绕、重复、漏样、逆序、疑似重启。核对 CSV 和原始收发两种导入。 |
| 点表 | 读取范围合并、站号与功能限制、有限数值和单位转换。TCP 回环验证 MBAP 分片、过期事务、异常响应、切页和超时。保留同一连接上的单请求约束。 |
| WPF | 38 项测试。覆盖 Material 组件和两种主题、串口配置、有限次发送、阈值触发、区间统计、分卷浏览、CSV 拖入逻辑、RTU 超时与异常、列对齐、异步固件读取与位域。覆盖 900 × 560、1140 × 665 和 1280 × 720 逻辑尺寸。 |
| 应用程序集 | [Smoke.cs](../test/Smoke.cs) 在独立 STA 进程中加载成品，进入 WPF 消息循环，操作所有工具页并验证图标。窗口由程序离屏创建。 |
| 独立参考 | 9 组 CLI 测试，另用 12 种长度校验 6 种 CRC，5 组稀疏 Intel HEX 以 3 种填充字节与其他实现比对。 |
| C 库 | 231 个基础检查点、27 个节点检查点和两次真实 TCP 连接。Windows 上使用 MSVC 与 MinGW GCC 交叉核对。 |
| 指令模拟 | Cortex-M3 上调用 174 次，含双计数器和定点命名通道的长度边界和逐字节比对，Arduino Uno 上执行示例的计时器和串口收发。 |

## C99 与独立参考

在 Linux 或安装了 GCC 的环境中运行。Windows 的多配置生成器可去掉 C 编译标志，并在构建与 CTest 时指定 Release。

```sh
cmake -S firmware -B build/native -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_STANDARD=99 -DCMAKE_C_EXTENSIONS=OFF -DCMAKE_C_FLAGS="-Wall -Wextra -Werror -pedantic"
cmake --build build/native --parallel 4
ctest --test-dir build/native --output-on-failure
```

下面的 Python 包只用于验证，建议装在独立虚拟环境中。`reference.py` 只在能运行 Windows CLI 的系统上使用。

```sh
python -m pip install crccheck==1.3.1 intelhex==2.3.0
python test/reference.py build/ze.exe
```

## Cortex-M3

安装 Clang 与 LLD，确保 `clang` 和 `ld.lld` 在 PATH 中。脚本将 `zeroembed.c` 和 `ze_protocol.c` 编译成无系统库的 Thumb 目标文件并链接，使用 Unicorn 执行，通过 ARM 调用约定传参，比较 CRC、FIFO、回绕计时、按键、均值、CSV 和 RTU。此项未接入具体芯片外设。

```sh
python -m pip install crccheck==1.3.1 pyelftools==0.33 unicorn==2.1.4
python firmware/tests/arm.py
```

## Arduino Uno

使用 [Arduino CLI](https://docs.arduino.cc/arduino-cli/getting-started/)、AVR 核心、Node.js 和 [avr8js](https://github.com/wokwi/avr8js)。不需要连接实际板卡。以下以 Windows 为例，使用新输出路径，避免和上一次导出的文件重名。

```powershell
arduino-cli core update-index
arduino-cli core install arduino:avr@1.8.8
arduino-cli compile -b arduino:avr:uno --library .\firmware --build-path .\build\uno .\firmware\examples\SerialNode
.\build\ze.exe convert .\build\uno\SerialNode.ino.hex .\build\uno\SerialNode.bin
npm install --prefix build/avr --ignore-scripts --no-save avr8js@0.21.2
$env:NODE_PATH = (Resolve-Path build/avr/node_modules).Path
node firmware/tests/uno.cjs build/uno/SerialNode.bin
```

1.0.0 本地验证使用 Arduino CLI 1.6.1 与 arduino:avr 1.8.8，示例占用 3560 B 程序空间和 446 B 全局变量空间。新版体积和模拟结果见对应提交的 Actions 日志。`ze.exe` 从不含 bootloader 的 HEX 展平得到的 BIN 与 `avr-objcopy -O binary -R .eeprom` 从 ELF 导出的文件逐字节相同。AVR 模拟执行 Timer0、USART、CSV、停止、开始、速率调整、回显、版本查询和 RTU 测试。文件包只带本项目的示例源码。

## 实板复测清单

**尚未做实板验收。** 若要在特定板卡上验证，记录硬件型号和修订、USB 转串口型号、驱动版本、串口参数、电平与连接方式。先按板卡手册核对接口。在受控设备上建议记录以下结果。

- 设备枚举、首次打开、复位、持续接收、断线提示、拔插后重新连接。
- 比较节点计数器和保存的原始字节，检查目标速率下是否丢样。PC 时间戳只表示接收时刻。
- 用已知采样值核对曲线与 CSV。对配套节点发 PING、STOP、RATE、START，并检查寄存器 3 和 4。
- 对真实 RTU 单独验证站号、帧间隔、方向控制、回显、超时和异常响应，不要把示例的混合文本流接入现场总线。

如需报告问题，请附版本、复现步骤和脱敏后的最小示例。采集文件可能包含设备数据，分享前请检查内容。
