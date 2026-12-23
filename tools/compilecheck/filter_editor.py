"""Отсев ошибок компиляции Editor-скриптов, вызванных только отсутствием сборки UnityEditor.
Вход — вывод dotnet build EditorCheck.csproj (stdin), аргумент — корень репозитория.
Ошибка отсеивается, если это «не найден тип/имя/пространство» (CS0246, CS0103, CS0234) и имя не объявлено
в наших исходниках (значит, оно из UnityEditor). Остальные ошибки печатаются; код выхода 1, если они есть."""
import re, sys, glob, os
root = sys.argv[1]
src = ''
for f in glob.glob(os.path.join(root, 'Assets', '**', '*.cs'), recursive=True):
    src += open(f, encoding='utf-8', errors='ignore').read() + '\n'
declared_types = set(re.findall(r'\b(?:class|struct|enum|interface|delegate\s+\w+)\s+(\w+)', src))
declared_names = declared_types | set(re.findall(r'\b(?:const|static|readonly)\s+[\w<>\[\],. ]+?\s+(\w+)\s*[=;(]', src))
EDITOR_NAME = re.compile(r'^(Asset|Build[A-Z]|Editor|PlayerSettings|Scripting|WebGL|Serialized|GameObjectUtility|Static|TextureImporter|UIOrientation|NamedBuild|Managed|Android|NewScene|OpenScene|KbImporter|MiniJson|LogOption|Menu|Selection|Undo|Prefab|Animation|Model|Mesh[A-Z])')
line_re = re.compile(r'^(.*?)\((\d+),(\d+)\): error (CS\d+): (.*?)(?: \[.*\])?$')
keep, dropped, canary = [], 0, False
seen = set()
for raw in sys.stdin:
    m = line_re.match(raw.strip())
    if not m: continue
    path, ln, col, code, msg = m.groups()
    key = (os.path.basename(path), ln, col, code)
    if key in seen: continue
    seen.add(key)
    if os.path.basename(path) == 'Canary.cs':
        canary = canary or code == 'CS0136'; continue
    q = re.findall(r"'([^']+)'", msg)
    name = q[0] if q else ''
    base = name.split('<')[0].split('.')[-1]
    external = False
    if code == 'CS0246' and base not in declared_types: external = True
    # CS0103 отсеиваем только для имён, похожих на UnityEditor: иначе пропадала опечатка в своей константе (сборка 123: 'CB')
    elif code == 'CS0103' and EDITOR_NAME.match(base) and base not in declared_names: external = True
    elif code == 'CS0234' and len(q) > 1 and q[1].startswith('UnityEditor'): external = True
    elif 'UnityEditor' in msg: external = True
    if external:
        dropped += 1; continue
    keep.append(f'{os.path.relpath(path, root) if os.path.isabs(path) else path}({ln},{col}): error {code}: {msg}')
for k in keep: print(k)
if not canary:
    print('Editor: тела методов не проверены (контрольная ошибка Canary.cs не найдена) — вероятно, новая ошибка объявлений '
          'из-за UnityEditor: добавьте заглушку в tools/compilecheck/editor/UnityEditorStubs.cs')
    keep.append('canary')
print(f'Editor: {len(keep)} Error(s) (отсеяно как «нет UnityEditor»: {dropped})')
sys.exit(1 if keep else 0)
