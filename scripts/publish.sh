#!/usr/bin/env bash
# 串行发布单个 RID，避免多个 publish 同时覆盖 obj/project.assets.json。
# 用法：scripts/publish.sh <rid> [configuration] [output-root] [variant]
#   variant: framework（默认，框架依赖版，输出 <output-root>/<rid>）
#            portable （自带运行时便携版，输出 <output-root>/<rid>-portable）
set -euo pipefail

RID="${1:?usage: publish.sh <rid> [configuration] [output-root] [variant]}"
CONFIG="${2:-Beta}"
OUT_ROOT="${3:-dist}"
VARIANT="${4:-framework}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"

case "$VARIANT" in
  framework) OUT_NAME="$RID"; SELF_FLAG="--no-self-contained" ;;
  portable) OUT_NAME="$RID-portable"; SELF_FLAG="--self-contained true" ;;
  *) echo "unsupported variant: $VARIANT (expected framework or portable)" >&2; exit 2 ;;
esac

case "$RID" in
  win-x64|win-arm64) PLATFORM=$([ "$RID" = win-arm64 ] && echo ARM64 || echo x64) ;;
  linux-x64|linux-arm64) PLATFORM=$([ "$RID" = linux-arm64 ] && echo ARM64 || echo x64) ;;
  osx-x64|osx-arm64) PLATFORM=$([ "$RID" = osx-arm64 ] && echo ARM64 || echo x64) ;;
  *) echo "unsupported RID: $RID" >&2; exit 2 ;;
esac

if [ "${OUT_ROOT#/}" != "$OUT_ROOT" ]; then
  OUT="$OUT_ROOT/$OUT_NAME"
else
  OUT="$ROOT/$OUT_ROOT/$OUT_NAME"
fi
rm -rf "$OUT"
mkdir -p "$OUT"

"$DOTNET" publish "$ROOT/PCL.Launcher/PCL.Launcher.csproj" \
  -c "$CONFIG" -r "$RID" -p:Platform="$PLATFORM" \
  $SELF_FLAG -o "$OUT"

find "$OUT" -name '*.pdb' -delete
"$ROOT/scripts/verify-artifact.sh" "$RID" "$OUT"
echo "published: $OUT ($VARIANT)"
