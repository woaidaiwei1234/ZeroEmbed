# ZeroEmbed

[简体中文](README.md) · [Windows x64 ZIP](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-win-x64.zip) · [C99 library](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/ZeroEmbed-1.0.0-C99.zip) · [SHA-256](https://github.com/woaidaiwei1234/ZeroEmbed/releases/download/v1.0.0/SHA256SUMS.txt)

ZeroEmbed pairs a portable Windows serial workbench with a small C99 library. Stream sensor values, capture a conversation and inspect the bytes that produced an unexpected reading. The desktop interface is in Simplified Chinese. The CLI help and C headers are in English.

![The workbench running with three simulated channels](docs/media/workbench-night.png)

## Try it without a board

Extract the Windows ZIP and open `ZeroEmbed.exe` on Windows x64 with .NET Framework 4.8 or a later 4.x runtime. The binaries are unsigned. Startup uses a built-in simulated device. It opens no serial port or network connection.

1. Click **发送** to send the preset `PING` with LF. Press Ctrl+F and filter for `PONG`.
2. Press Ctrl+3, then **读取一次**. The five registers hold three samples, a report interval in milliseconds and an enabled flag.
3. Save the live session with Ctrl+S. Press Ctrl+2, then **打开记录** to load a capture such as [bench.zcap](samples/bench.zcap). Replay is local and never retransmits recorded commands.
4. Start `ZeroNode.exe` and keep its console open. Press F2 in the workbench, choose TCP and connect to `127.0.0.1` on port `37121`. Send `RATE 100` with LF and check register 3 again. Use Ctrl+C to stop the loopback server.

## Connect a board

Press F2 to select a COM port. The bundled [Arduino sketch](firmware/examples/SerialNode/SerialNode.ino) uses 115200 8N1 and synthetic inputs. Any device emitting lines such as `25,-3,120` or `T:24.5,RPM:300` works with the plotter. Use 1 to 8 channels and a CR, LF or CRLF terminator. Changing channel names or count resets the plot history.

The [C API](firmware/src/zeroembed.h) uses caller-owned buffers, fixed-width types and no heap. It includes a byte FIFO, debouncer, periodic timer, moving average, ASCII line reader, CSV writer, CRCs and an RTU read responder. Compile [zeroembed.c](firmware/src/zeroembed.c) for telemetry alone, add [ze_protocol.c](firmware/src/ze_protocol.c) for CRCs and RTU and [ze_node.c](firmware/src/ze_node.c) for the example commands. Implement `uart_write` for the [minimal port](firmware/examples/telemetry.c). Copy the data into a driver-owned buffer before returning if the transfer is asynchronous. Serialize access to shared mutable state.

The demos accept `PING`, `INFO`, `STOP`, `START` and `RATE 10` through `RATE 5000`, one uppercase command per line. Their station address is 1. For an actual RTU bus, keep text traffic separate and implement serial framing, direction and timing in the driver.

## Tools

Ctrl+1 through Ctrl+8 select live data, replay, RTU reads, byte conversion and checksums, bit fields, firmware images, electronics calculators and the integration guide. RTU supports functions 01 to 04 over serial or a raw TCP bridge. Modbus TCP with an MBAP header is unsupported. Manual raw transmissions can change device state.

The offline CLI never opens a port and only writes new files. Run it in the extracted folder.

```powershell
.\ze.exe --help
.\ze.exe crc --text "123456789"
.\ze.exe rtu 1 3 0 2
.\ze.exe inspect .\samples\layout.hex
.\ze.exe convert .\samples\layout.hex .\app.bin --fill 0xff
.\ze.exe csv .\samples\bench.zcap .\samples.csv
```

The live capture keeps up to 12,000 I/O chunks or 4 MiB, whichever comes first. The plot keeps the last 30,000 samples of the current layout. Save before closing. Image tools support BIN and Intel HEX with up to a 16 MiB address span. Hashes cover flattened bytes. No device flashing is implemented.

## Build and check

Run `.\build.cmd` for the Windows GUI, CLI and tests. To build and verify both ZIPs on Windows with Visual Studio 2022 C++ tools, CMake and Python 3, run `python tools/release.py --check`. To build and test the native library and TCP demo on Linux or Windows, run the following from the repository root.

```sh
cmake -S firmware -B build/native
cmake --build build/native --config Release
ctest --test-dir build/native -C Release --output-on-failure
```

[Checks](docs/VALIDATION.md) cover loopback TCP, desktop interactions, Cortex-M3 emulation and an emulated Uno. No physical UART, USB bridge or RS-485 bus has been validated.

[MIT](LICENSE) · Copyright (c) 2026 woaidaiwei1234
