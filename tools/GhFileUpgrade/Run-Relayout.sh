#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-or-later
# 使用者 GH 檔重新排版的完整流程（只寫到 artifacts/gh-relayout/<tag>，不改原檔）：
# 準備（移除／重放碎形與 Cluster、改接）→ 版面資料 → 排版計畫 → 套用 → 檢查 → 俯視圖
set -euo pipefail
SRC="$1"; TAG="$2"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"; A="$ROOT/artifacts/gh-relayout/$TAG"; EXE="$ROOT/tools/GhFileUpgrade/bin/Debug/net8.0-windows/GhFileUpgrade.exe"
rm -rf "$A"; mkdir -p "$A"
"$EXE" --relayout-prepare "$SRC" --out "$A/prepared.gh" < /dev/null
"$EXE" --dump-layout "$A/prepared.gh" --out "$A/prepared.json" < /dev/null | tail -1
PYTHONIOENCODING=utf-8 python "$ROOT/tools/GhFileUpgrade/relayout_plan.py" "$A/prepared.json" "$A/plan.json"
"$EXE" --relayout-apply "$A/prepared.gh" --plan "$A/plan.json" --out "$A/relayout.gh" < /dev/null
"$EXE" --dump-layout "$A/relayout.gh" --out "$A/relayout.json" < /dev/null | tail -1
PYTHONIOENCODING=utf-8 python "$ROOT/tools/GhFileUpgrade/relayout_preview.py" "$A/relayout.json" "$A/overview.png" 0.09
