#!/usr/bin/env bash
# 扫描解决方案中的未使用代码：第三方工具 DotnetUnused（Roslyn 静态分析）。
# 用法：scripts/deadcode-scan.sh [output-dir]
#   output-dir: 报告输出目录，默认 build/deadcode
# 报告为 JSON（unusedSymbols / unusedUsings），供人工复核；工具本身不做删除。
# 注意：源生成器产物（配置分组、生命周期方法）与 [RelayCommand] 生成命令的源方法会被误报，
#       复核时需按 §5.2 的 M-18 说明排除。
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT_DIR="${1:-$ROOT/build/deadcode}"
REPORT="$OUT_DIR/report.json"

if [[ -n "${DOTNET:-}" ]]; then
  DOTNET_BIN="$DOTNET"
elif command -v dotnet >/dev/null 2>&1; then
  DOTNET_BIN="$(command -v dotnet)"
elif [[ -x "/c/Program Files/dotnet/dotnet.exe" ]]; then
  DOTNET_BIN="/c/Program Files/dotnet/dotnet.exe"
else
  echo "[deadcode] 未找到 dotnet，请设置 DOTNET 环境变量" >&2
  exit 2
fi

# MSBuildLocator 需要显式指向具体版本目录（…/sdk/<版本>），否则报 “No instances of MSBuild could be detected”
SDK_LINE="$("$DOTNET_BIN" --list-sdks | tail -n 1)"
SDK_VERSION="${SDK_LINE%% *}"
SDK_ROOT="$(printf '%s' "$SDK_LINE" | sed -E 's/^[^[]*\[//; s/\][[:space:]]*$//' | tr '\\' '/')"
SDK_DIR="$SDK_ROOT/$SDK_VERSION"
if [[ -z "$SDK_VERSION" || ! -d "$SDK_DIR" ]]; then
  echo "[deadcode] 未找到 .NET SDK" >&2
  exit 2
fi

mkdir -p "$OUT_DIR"

echo "[deadcode] 使用 SDK：$SDK_DIR"
"$DOTNET_BIN" tool restore

"$DOTNET_BIN" tool run dotnet-unused \
  "$ROOT/PCL Community Edition.slnx" \
  --msbuild-path "$SDK_DIR" \
  --format json \
  --output "$REPORT"

if [[ -f "$REPORT" ]]; then
  echo "[deadcode] 报告：$REPORT"
  echo "[deadcode] 未使用符号：$(grep -c '"kind":' "$REPORT" || true) 条"
  echo "[deadcode] 未使用 using：$(grep -c '"namespace":' "$REPORT" || true) 条"
else
  echo "[deadcode] 未生成报告" >&2
  exit 1
fi
