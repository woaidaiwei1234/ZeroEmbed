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
"%CSC%" %OPT% /target:exe /out:build\CoreTests.exe test\Core*.cs desktop\Core\*.cs || goto fail
build\CoreTests.exe || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
