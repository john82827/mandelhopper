# SPDX-License-Identifier: GPL-3.0-or-later
# 建置 Mandelhopper.OfficialCore.Native.dll（原版公式與前處理，無 Qt）。輸出到 artifacts/official-core/。
# 需要 MSYS2 UCRT64 的 g++；上游原始碼放在 vendor/mandelbulber2（或 upstream/mandelbulber2）。
# 2026-12-06 工作區整理時被移除，1.0.0 由 git 歷史（29a08eb^）取回，只改了上游路徑與加上檔頭。
param([string]$Compiler = 'C:\msys64\ucrt64\bin\g++.exe')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & python tools/Generate-OfficialCore.py
    if ($LASTEXITCODE -ne 0) { throw 'Official source generation failed. / 原版原始碼產生失敗。' }
    if (-not (Test-Path -LiteralPath $Compiler)) { throw "Compiler missing / 找不到編譯器: $Compiler" }
    $vendor = if (Test-Path -LiteralPath 'upstream/mandelbulber2') { 'upstream/mandelbulber2' } else { 'vendor/mandelbulber2/mandelbulber2' }
    & $Compiler -std=c++17 -O2 -shared -static '-Iartifacts/official-core/generated' '-Isrc/Mandelhopper.OfficialCore/Native' ("-I" + $vendor) artifacts/official-core/generated/unity.cpp -o artifacts/official-core/Mandelhopper.OfficialCore.Native.dll 2> artifacts/official-core/native-build.txt
    if ($LASTEXITCODE -ne 0) { throw 'Native build failed; inspect artifacts/official-core/native-build.txt. / 原生建置失敗，請看 artifacts/official-core/native-build.txt。' }
    Get-FileHash artifacts/official-core/Mandelhopper.OfficialCore.Native.dll -Algorithm SHA256
} finally { Pop-Location }
