#!/usr/bin/env bash
# 脳の DLL（luaubrain）を zig のコンパイラで組む。使い方: build.sh <Luau のソース> <zig.exe> [ターゲット 既定 x86_64-windows-gnu] [出力]
# 浮動小数の決まり: -ffp-contract=off（FMA にまとめない）・fast-math なし。プラットフォームで判断の数を揃えるため（§1.6）。
set -euo pipefail
src=$1; zig=$2; target=${3:-x86_64-windows-gnu}; out=${4:-luaubrain.dll}
here=$(cd "$(dirname "$0")" && pwd)
files=$(ls "$src"/VM/src/*.cpp "$src"/Compiler/src/*.cpp "$src"/Ast/src/*.cpp "$src"/Common/src/StringUtils.cpp)
"$zig" c++ -target "$target" -shared -O2 -std=c++17 -ffp-contract=off -fno-fast-math -DLUA_USE_LONGJMP=1 \
  -I"$src"/VM/include -I"$src"/Compiler/include -I"$src"/Ast/include -I"$src"/Common/include -I"$src"/VM/src \
  "$here"/luaubrain.cpp $files -o "$out"
