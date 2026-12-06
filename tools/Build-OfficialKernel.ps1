# SPDX-License-Identifier: GPL-3.0-or-later
# Builds artifacts/official-kernel/Mandelhopper.OfficialKernel.Native.dll from
# src/Mandelhopper.OfficialKernel.Native (pinned upstream Mandelbulber 2.34 host C++,
# static Qt 6). Requires MSYS2 ucrt64 with GCC 16.x and mingw-w64-ucrt-x86_64-qt6-static.
# Plan: docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md (phase 1).
param(
    [string]$Msys = 'C:\msys64',
    [int]$Jobs = [Environment]::ProcessorCount,
    [switch]$Clean
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root 'src\Mandelhopper.OfficialKernel.Native'
$out = Join-Path $root 'artifacts\official-kernel'
$ucrt = Join-Path $Msys 'ucrt64'

# GCC 16 needs its runtime DLLs (zlib, zstd, gmp, isl, ...) from ucrt64\bin on PATH;
# without it cc1plus exits silently with STATUS_ENTRYPOINT_NOT_FOUND.
$env:PATH = (Join-Path $ucrt 'bin') + ';' + $env:PATH
$gcc = Join-Path $ucrt 'bin\g++.exe'
$make = Join-Path $ucrt 'bin\mingw32-make.exe'
$qt = Join-Path $ucrt 'qt6-static'
foreach ($required in @($gcc, $make, (Join-Path $qt 'lib\libQt6Core.a'), (Join-Path $qt 'share\qt6\bin\moc.exe'))) {
    if (-not (Test-Path -LiteralPath $required)) { throw "缺少建置需要的檔案：$required" }
}
$gccVersion = (& $gcc -dumpfullversion).Trim()
if (-not $gccVersion.StartsWith('16.')) { throw "需要 GCC 16.x（靜態 Qt 是用它編譯的），目前是 $gccVersion" }
$qtVersion = (Get-ChildItem -LiteralPath (Join-Path $qt 'lib\cmake\Qt6Core') -Filter '*.cmake' |
    Select-String -Pattern 'set\(PACKAGE_VERSION "([0-9.]+)"\)' | Select-Object -First 1).Matches[0].Groups[1].Value

if ($Clean -and (Test-Path -LiteralPath $out)) { Remove-Item -LiteralPath $out -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $out 'obj'), (Join-Path $out 'generated') | Out-Null

Push-Location $source
try {
    $vendorRelative = '../../vendor/mandelbulber2/mandelbulber2'
    if (Test-Path -LiteralPath (Join-Path $root 'upstream\mandelbulber2')) { $vendorRelative = '../../upstream/mandelbulber2' }
    & python generate.py $vendorRelative '../../artifacts/official-kernel'
    if ($LASTEXITCODE -ne 0) { throw 'generate.py 執行失敗' }
    $log = Join-Path $out 'build-log.txt'
    $timer = [Diagnostics.Stopwatch]::StartNew()
    # Windows PowerShell turns compiler warnings on stderr into errors under 'Stop'; the exit code decides.
    $ErrorActionPreference = 'Continue'
    & $make "-j$Jobs" "VENDOR=$vendorRelative" 'OUT=../../artifacts/official-kernel' "QT=$($qt -replace '\\','/')" 2>&1 |
        ForEach-Object { "$_" } | Set-Content -LiteralPath $log -Encoding utf8
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($code -ne 0) { Get-Content -LiteralPath $log -Tail 30; throw "原生建置失敗，請看 $log" }
    $timer.Stop()
} finally { Pop-Location }

$dll = Join-Path $out 'Mandelhopper.OfficialKernel.Native.dll'
$hash = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
$contract = (Get-Content -LiteralPath (Join-Path $out 'generated\contract.inc') -Raw).Trim().Trim('"')
$record = [ordered]@{
    built = (Get-Date).ToString('o'); gcc = $gccVersion; qt = $qtVersion; contract = $contract
    dll = 'Mandelhopper.OfficialKernel.Native.dll'; sha256 = $hash; bytes = (Get-Item -LiteralPath $dll).Length
    seconds = [math]::Round($timer.Elapsed.TotalSeconds, 1)
}
$record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out 'build-record.json') -Encoding utf8
Write-Output ("建置完成：{0}（{1:N1} MB，{2} 秒）GCC {3}、Qt {4}" -f $dll, ($record.bytes / 1MB), $record.seconds, $gccVersion, $qtVersion)
Write-Output ("SHA256 {0}" -f $hash)
Write-Output ("合約 {0}" -f $contract)
