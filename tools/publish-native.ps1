# Builds the fight as a native library for Unreal: build/native/CherryForgeNative.dll plus cherryforge.h.
#
#   powershell -ExecutionPolicy Bypass -File tools/publish-native.ps1
#
# Native AOT needs Visual Studio's "Desktop development with C++" tools (for the linker). The Unreal project
# picks the DLL up from build/native.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "build/native"

dotnet publish (Join-Path $root "src/CherryForge.Native/CherryForge.Native.csproj") -c Release -r win-x64 -o $out
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dll = Join-Path $out "CherryForgeNative.dll"
if (-not (Test-Path $dll)) { throw "The build finished but $dll isn't there" }
Write-Host ""
Write-Host "Built $dll"
Write-Host "Header: $(Join-Path $out 'include/cherryforge.h')"
