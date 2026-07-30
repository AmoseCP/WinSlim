# WinSlim 一键构建：产出免安装版(zip) + 安装版(Setup.exe) 到 dist\
# 用法: powershell -ExecutionPolicy Bypass -File scripts\build.ps1
# 依赖: .NET 8 SDK；安装版另需 Inno Setup 6 (winget install -e --id JRSoftware.InnoSetup --scope user)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root "dist"
$version = "1.0.0"

# ---- 1. 单文件自包含发布（两种版本共用） ----
& (Join-Path $PSScriptRoot "publish.ps1")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

New-Item -ItemType Directory -Force $dist | Out-Null

# ---- 2. 免安装版: publish 目录打包为 zip ----
$portableZip = Join-Path $dist "WinSlim-$version-portable.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Compress-Archive -Path (Join-Path $root "publish\WinSlim.exe"), (Join-Path $root "publish\Rules") `
                 -DestinationPath $portableZip
Write-Host "免安装版: $portableZip"

# ---- 3. 安装版: Inno Setup 编译 ----
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    & $iscc /Q (Join-Path $root "installer\WinSlim.iss") "/O$dist"
    if ($LASTEXITCODE -ne 0) { Write-Error "Inno Setup 编译失败"; exit 1 }
    Write-Host "安装版:   $(Join-Path $dist "WinSlim-Setup-$version.exe")"
}
else {
    Write-Warning "未找到 Inno Setup 6，已跳过安装版。安装命令: winget install -e --id JRSoftware.InnoSetup --scope user"
}

Write-Host ""
Write-Host "构建完成，产物在 dist\ 目录。"
