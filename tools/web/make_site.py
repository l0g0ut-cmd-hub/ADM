#!/usr/bin/env python3
"""Готовит сайт WebGL для хостинга с лимитом размера файла: данные (*.data.unityweb) режутся на части,
index.html собирает их в браузере в один Blob и подаёт загрузчику Unity. Окно — на всю страницу, подписи по-русски.
Запуск: make_site.py <папка сборки WebGL> <выходная папка> [размер части, МБ]"""
import os, shutil, sys, glob

src, out = sys.argv[1], sys.argv[2]
part_mb = int(sys.argv[3]) if len(sys.argv) > 3 else 24
shutil.rmtree(out, ignore_errors=True)
os.makedirs(os.path.join(out, "Build"))
b = os.path.join(src, "Build")
data = glob.glob(os.path.join(b, "*.data*"))[0]
loader = glob.glob(os.path.join(b, "*.loader.js"))[0]
fw = glob.glob(os.path.join(b, "*.framework.js*"))[0]
wasm = glob.glob(os.path.join(b, "*.wasm*"))[0]
for f in (loader, fw, wasm):
    shutil.copy(f, os.path.join(out, "Build", os.path.basename(f)))
parts = []
with open(data, "rb") as fh:
    i = 0
    while True:
        chunk = fh.read(part_mb * 1024 * 1024)
        if not chunk:
            break
        name = f"data.part{i}.bin"
        open(os.path.join(out, "Build", name), "wb").write(chunk)
        parts.append(name); i += 1
total = os.path.getsize(data)
html = """<!DOCTYPE html>
<html lang="ru"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, height=device-height, initial-scale=1.0, user-scalable=no">
<title>Тренажёр АДМ MONIRON 6</title>
<meta name="claude:search" content="Браузерная версия 3D-тренажёра инженера по обслуживанию депозитной машины АДМ. Машина в офисной комнате: можно открывать зоны, снимать детали, работать с меню и сервисным режимом, разбирать неисправности по заявкам. Unity WebGL.">
<style>
html,body{margin:0;height:100%;background:#1b1d22;overflow:hidden;font-family:system-ui,-apple-system,Segoe UI,Roboto,sans-serif;color:#e8eaee}
#c{width:100%;height:100%;display:block;outline:none}
#load{position:fixed;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:14px;background:#1b1d22}
#bar{width:min(420px,80vw);height:6px;background:#33363d;border-radius:3px;overflow:hidden}
#fill{height:100%;width:0;background:#4f7fd0;transition:width .2s}
#msg{font-size:14px;color:#aab0bb}
#err{color:#ff8a80;max-width:80vw;text-align:center;font-size:14px}
</style></head><body>
<canvas id="c" tabindex="-1"></canvas>
<div id="load"><div style="font-size:18px">Тренажёр АДМ MONIRON 6</div><div id="bar"><div id="fill"></div></div><div id="msg">Загрузка…</div><div id="err"></div></div>
<script>
const PARTS = %PARTS%, TOTAL = %TOTAL%;
const fill = document.getElementById('fill'), msg = document.getElementById('msg');
function setP(p, t){ fill.style.width = (p*100).toFixed(1)+'%'; if(t) msg.textContent = t; }
async function fetchData(){
  const bufs = []; let got = 0;
  for (const p of PARTS){
    const r = await fetch('Build/'+p); if(!r.ok) throw new Error('не загрузить '+p+' ('+r.status+')');
    const reader = r.body.getReader();
    while(true){ const {done, value} = await reader.read(); if(done) break; bufs.push(value); got += value.length;
      setP(0.8*got/TOTAL, 'Загрузка данных: '+(got/1048576).toFixed(0)+' из '+(TOTAL/1048576).toFixed(0)+' МБ'); }
  }
  return new Blob(bufs);
}
(async () => {
  try {
    const blob = await fetchData();
    // загрузчик Unity берёт данные через fetch — отдаём ему уже собранные части без лишних запросов
    const DATA = 'Build/data.unityweb', nativeFetch = window.fetch.bind(window);
    window.fetch = (u, o) => (String(u && u.url || u).endsWith('data.unityweb'))
      ? Promise.resolve(new Response(blob, { status: 200, headers: { 'Content-Length': String(blob.size), 'Content-Type': 'application/octet-stream' } }))
      : nativeFetch(u, o);
    const dataUrl = DATA;
    await new Promise((ok, bad) => { const s = document.createElement('script'); s.src = 'Build/%LOADER%'; s.onload = ok; s.onerror = () => bad(new Error('загрузчик не найден')); document.body.appendChild(s); });
    setP(0.8, 'Запуск…');
    const canvas = document.getElementById('c');
    await createUnityInstance(canvas, {
      dataUrl, frameworkUrl: 'Build/%FW%', codeUrl: 'Build/%WASM%',
      companyName: 'l0g0ut', productName: 'ADM Trainer', productVersion: 'web',
      showBanner: (m, t) => { if (t === 'error') document.getElementById('err').textContent = m; }
    }, p => setP(0.8 + 0.2*p, 'Запуск… '+Math.round(p*100)+'%'));
    document.getElementById('load').style.display = 'none';
    canvas.focus();
  } catch (e) {
    document.getElementById('err').textContent = 'Ошибка: ' + (e && e.message ? e.message : e);
  }
})();
</script></body></html>
"""
html = (html.replace("%PARTS%", repr(parts).replace("'", '"')).replace("%TOTAL%", str(total))
        .replace("%LOADER%", os.path.basename(loader)).replace("%FW%", os.path.basename(fw)).replace("%WASM%", os.path.basename(wasm)))
open(os.path.join(out, "index.html"), "w", encoding="utf-8").write(html)
for f in sorted(os.listdir(os.path.join(out, "Build"))):
    print(os.path.getsize(os.path.join(out, "Build", f)), f)
