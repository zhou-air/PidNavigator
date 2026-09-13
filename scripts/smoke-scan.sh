#!/usr/bin/env bash
# Tier B 无头冒烟测试（bash 版，供开发机上直接跑）
# 用 accoreconsole.exe 打开一份 DWG 副本 → NETLOAD 插件 → 执行 PIDNAV_SCAN_TO_JSON → 校验源文件哈希未变。
#
# 用法：scripts/smoke-scan.sh "<dwg 路径>" [输出目录]
set -uo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
CORE_CONSOLE="D:/AutoCAD 2021/accoreconsole.exe"
# 注意：必须加载 PidNavigator.Cad.dll（无 WPF）。
# PidNavigator.dll 引用 WPF，accoreconsole 加载它会让进程直接崩。
PLUGIN_DLL="$PROJECT_ROOT/src/PidNavigator.Cad/bin/Release/net48/PidNavigator.Cad.dll"

INPUT_DWG="${1:-}"
OUTPUT_DIR="${2:-$PROJECT_ROOT/artifacts/smoke}"

if [ -z "$INPUT_DWG" ]; then
  echo "用法: scripts/smoke-scan.sh \"<dwg 路径>\" [输出目录]" >&2
  exit 2
fi
if [ ! -f "$INPUT_DWG" ]; then
  echo "找不到 DWG: $INPUT_DWG" >&2
  exit 2
fi
if [ ! -f "$PLUGIN_DLL" ]; then
  echo "找不到插件 DLL，请先 dotnet build -c Release: $PLUGIN_DLL" >&2
  exit 2
fi
if [ ! -f "$CORE_CONSOLE" ]; then
  echo "找不到 accoreconsole: $CORE_CONSOLE" >&2
  exit 2
fi

mkdir -p "$OUTPUT_DIR"
NAME="$(basename "$INPUT_DWG")"
RUN_DIR="$(mktemp -d)"
cleanup() { rm -rf "$RUN_DIR"; }
trap cleanup EXIT

cp "$INPUT_DWG" "$RUN_DIR/$NAME"
STAGED_DWG="$RUN_DIR/$NAME"
SCR="$RUN_DIR/scan.scr"
PLUGIN_DIR_UNIX="$(dirname "$PLUGIN_DLL")"
JSON_OUT="$OUTPUT_DIR/${NAME%.*}.scan.json"
LOG_OUT="$OUTPUT_DIR/${NAME%.*}.console.log"

# accoreconsole 只认 Windows 路径与会话变量，这里统一成 C:/ 形式
WIN_PLUGIN_DLL="$(cygpath -m "$PLUGIN_DLL" 2>/dev/null || echo "$PLUGIN_DLL")"
WIN_PLUGIN_DIR="$(dirname "$WIN_PLUGIN_DLL")"
WIN_STAGED="$(cygpath -m "$STAGED_DWG" 2>/dev/null || echo "$STAGED_DWG")"
WIN_SCR="$(cygpath -m "$SCR" 2>/dev/null || echo "$SCR")"
WIN_JSON="$(cygpath -m "$JSON_OUT" 2>/dev/null || echo "$JSON_OUT")"

{
  printf '(setq pidnavOldTrusted (getvar "TRUSTEDPATHS"))\r\n'
  printf '(setq pidnavOldFileDia (getvar "FILEDIA"))\r\n'
  printf '(setvar "TRUSTEDPATHS" (strcat pidnavOldTrusted ";%s"))\r\n' "$WIN_PLUGIN_DIR"
  printf '(setvar "FILEDIA" 0)\r\n'
  printf 'NETLOAD\r\n'
  printf '%s\r\n' "$WIN_PLUGIN_DLL"
  printf 'PIDNAV_SCAN_TO_JSON\r\n'
  printf '(setvar "FILEDIA" pidnavOldFileDia)\r\n'
  printf '(setvar "TRUSTEDPATHS" pidnavOldTrusted)\r\n'
  printf 'QUIT\r\n'
} > "$SCR"

BEFORE="$(sha256sum "$INPUT_DWG" | cut -d' ' -f1)"

PIDNAV_OUTPUT="$(cygpath -w "$JSON_OUT" 2>/dev/null || echo "$JSON_OUT")" \
  "$CORE_CONSOLE" /i "$WIN_STAGED" /s "$WIN_SCR" /l en-US /product ACAD > "$LOG_OUT" 2>&1
EXIT_CODE=$?

AFTER="$(sha256sum "$INPUT_DWG" | cut -d' ' -f1)"

echo "---- $NAME ----"
grep -E "PIDNAV_SCAN_OK|PIDNAV_SCAN|error|Exception" "$LOG_OUT" | tail -5
echo "exit=$EXIT_CODE"
if [ "$BEFORE" != "$AFTER" ]; then
  echo "HASH_CHANGED 源文件被改动，判定失败"
  exit 1
fi
echo "hash_unchanged=True"
if [ ! -f "$JSON_OUT" ]; then
  echo "JSON_NOT_GENERATED"
  exit 1
fi
echo "json=$JSON_OUT"
echo "log=$LOG_OUT"
