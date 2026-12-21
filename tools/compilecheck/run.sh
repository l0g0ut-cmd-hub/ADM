#!/bin/sh
# Проверка компиляции без Unity (нужен dotnet-sdk-8.0):
#  1) скрипты игры (без Editor/) против UnityEngine.*Module;
#  2) все скрипты вместе с Editor/ — ошибки «нет UnityEditor» отсеиваются (filter_editor.py), остальные валят проверку.
# Последняя строка: COMPILECHECK OK или COMPILECHECK FAIL.
cd "$(dirname "$0")"
[ -d .unity-refs ] || GIT_LFS_SKIP_SMUDGE=1 git clone -q --depth 1 https://github.com/rmifka/unity-ref-sdk .unity-refs
ok=1
rt=$(dotnet build -nologo -v q CompileCheck.csproj 2>&1)
echo "$rt" | grep -E " error |Error\(s\)" | sed 's| \[/.*||' | sort -u
echo "$rt" | grep -q " 0 Error(s)" || ok=0
dotnet build -nologo -v q editor/EditorCheck.csproj 2>&1 | python3 -I filter_editor.py "$(cd ../.. && pwd)" || ok=0
[ $ok = 1 ] && echo "COMPILECHECK OK" || echo "COMPILECHECK FAIL"
