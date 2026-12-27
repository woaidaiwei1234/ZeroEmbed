@echo off
setlocal EnableExtensions
pushd "%~dp0" || exit /b 1
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "CSC=%FX%\csc.exe"
if not exist "%CSC%" (
  echo Install .NET Framework 4.8 on Windows x64.
  popd
  exit /b 1
)
if not exist build mkdir build
set "OPT=/nologo /utf8output /codepage:65001 /warnaserror+ /optimize+ /langversion:5 /platform:x64"
set "WPF=/r:%FX%\WPF\PresentationCore.dll /r:%FX%\WPF\PresentationFramework.dll /r:%FX%\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Drawing.dll"
set "APP=desktop\Core\*.cs desktop\UI\*.cs /resource:desktop\UI\Theme.xaml,Theme /resource:samples\layout.hex,SampleImage /resource:firmware\examples\telemetry.c,Report /resource:samples\bench.zcap,BenchSample /resource:samples\events.zcap,EventSample /resource:samples\fan-step.csv,FanA /resource:samples\fan-timed.csv,FanB /resource:samples\points.csv,PointsSample"
if /i "%~1"=="ui" goto restore
if /i "%~1"=="core" goto core
"%CSC%" %OPT% /target:exe /out:build\ze.exe desktop\Core\*.cs desktop\CLI\*.cs || goto fail
if /i "%~1"=="cli" goto ok
:restore
"%CSC%" %OPT% /r:System.IO.Compression.dll /target:exe /out:build\Restore.exe tools\Restore.cs || goto fail
build\Restore.exe || goto fail
set "WPF=%WPF% /r:build\MaterialDesignThemes.Wpf.dll /r:build\MaterialDesignColors.dll /r:build\Microsoft.Xaml.Behaviors.dll"
if /i "%~1"=="ui" goto ui
"%CSC%" %OPT% /r:System.Drawing.dll /target:exe /out:build\Icon.exe tools\Icon.cs || goto fail
build\Icon.exe build\ZeroEmbed.ico || goto fail
"%CSC%" %OPT% %WPF% /target:winexe /out:build\ZeroEmbed.exe /win32icon:build\ZeroEmbed.ico /win32manifest:desktop\app.manifest %APP% || goto fail
if /i "%~1"=="quick" goto ok
:core
"%CSC%" %OPT% /target:exe /out:build\CoreTests.exe test\Core*.cs desktop\Core\*.cs || goto fail
build\CoreTests.exe || goto fail
if /i "%~1"=="core" goto ok
:ui
"%CSC%" %OPT% %WPF% /target:exe /main:ZeroEmbed.Tests.Tests /out:build\UiTests.exe %APP% test\Core.cs test\Ui*.cs || goto fail
build\UiTests.exe || goto fail
if /i "%~1"=="ui" goto ok
"%CSC%" %OPT% %WPF% /target:exe /out:build\Smoke.exe test\Smoke.cs || goto fail
build\Smoke.exe build\ZeroEmbed.exe || goto fail
:ok
popd
exit /b 0
:fail
popd
exit /b 1
