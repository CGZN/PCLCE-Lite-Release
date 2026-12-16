#!/usr/bin/env bash
# 依赖漏洞巡检：对解决方案（含传递依赖）执行 NuGet 漏洞审计。
# 用法：scripts/audit-packages.sh [solution-or-project]
# 退出码：0 未发现已知漏洞；1 发现漏洞；2 审计无法执行。
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TARGET="${1:-$ROOT/PCL Community Edition.slnx}"
DOTNET="${DOTNET:-dotnet}"
REPORT="$(mktemp "${TMPDIR:-/tmp}/pcl-nuget-audit.XXXXXX.json")"
trap 'rm -f "$REPORT"' EXIT

if [ ! -e "$TARGET" ]; then
  echo "[audit] 找不到项目或解决方案：$TARGET" >&2
  exit 2
fi

if ! "$DOTNET" list "$TARGET" package --vulnerable --include-transitive --format json > "$REPORT"; then
  echo "[audit] dotnet list 执行失败" >&2
  exit 2
fi

if grep -q '"advisoryurl"' "$REPORT"; then
  echo "[audit] 发现存在已知漏洞的依赖：" >&2
  cat "$REPORT" >&2
  echo "[audit] 请升级直接依赖，或用显式 PackageReference 引用补丁版本覆盖传递依赖后重新审计。" >&2
  exit 1
fi

echo "[audit] 未发现已知漏洞的 NuGet 依赖（含传递依赖）：$TARGET"
