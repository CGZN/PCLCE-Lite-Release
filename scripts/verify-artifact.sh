#!/usr/bin/env bash
# 校验 Windows x64 发布产物的原生库隔离与 PDB 清理。
# 用法：scripts/verify-artifact.sh <rid> <dir>
set -euo pipefail

RID="${1:?usage: verify-artifact.sh <rid> <dir>}"
DIR="${2:?usage: verify-artifact.sh <rid> <dir>}"
fail() { echo "[artifact] $*" >&2; exit 1; }
[ "$RID" = "win-x64" ] || fail "unsupported rid (only win-x64 is supported): $RID"
[ -d "$DIR" ] || fail "missing directory: $DIR"

if [ -n "$(find "$DIR" -maxdepth 1 -name '*.pdb' -print -quit)" ]; then
  fail "PDB files found in Beta/Release artifact"
fi

win_native=(av_libglesv2.dll e_sqlite3.dll libSkiaSharp.dll libHarfBuzzSharp.dll miniaudioex.dll)
if [ -n "$(find "$DIR" -maxdepth 1 \( -name '*.so' -o -name '*.dylib' \) -print -quit)" ]; then
  fail "Linux/macOS native files found in Windows artifact"
fi
for name in "${win_native[@]}"; do
  [ -e "$DIR/$name" ] || fail "missing Windows native library: $name"
done

echo "[artifact] $RID OK ($DIR)"
