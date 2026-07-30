# WinSlim 单文件发布脚本（self-contained，用户无需安装 .NET 运行时）
# 用法: powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "publish"

dotnet publish (Join-Path $root "WinSlim.App") `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $out

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "发布完成: $out"
Write-Host "  WinSlim.exe        主程序（需要管理员权限运行）"
Write-Host "  Rules\rules.json   规则库（可独立更新，无需重新编译）"
