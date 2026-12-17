// Сайт WebGL для хостинга, который отдаёт только «текстовые» типы файлов: распаковывает Brotli-сборку,
// framework → .js, код → .wasm, данные → gzip → base64-части .txt; index.html собирает их в браузере.
// Запуск: node make_artifact_site.js <папка сборки WebGL> <выходная папка> [размер части base64, МБ]
const z = require('zlib'), fs = require('fs'), path = require('path');
const [src, out, mb = '24'] = process.argv.slice(2);
const B = path.join(src, 'Build'), f = n => fs.readdirSync(B).find(x => x.includes(n));
fs.rmSync(out, { recursive: true, force: true }); fs.mkdirSync(path.join(out, 'Build'), { recursive: true });
const un = n => { const b = fs.readFileSync(path.join(B, f(n))); try { return z.brotliDecompressSync(b); } catch { return b; } };
fs.writeFileSync(path.join(out, 'Build/framework.js'), un('.framework.js'));
fs.writeFileSync(path.join(out, 'Build/code.wasm'), un('.wasm'));
fs.copyFileSync(path.join(B, f('.loader.js')), path.join(out, 'Build/loader.js'));
// загрузчик Unity 6 всегда запрашивает workerUrl; в однопоточной сборке файла нет — кладём пустой
const wk = f('.worker'); fs.writeFileSync(path.join(out, 'Build/worker.js'), wk ? un('.worker') : '// worker не используется в однопоточной сборке\n');
const raw = un('.data'), gz = z.gzipSync(raw, { level: 9 }), b64 = gz.toString('base64');
const step = Math.floor(parseFloat(mb) * 1048576 / 4) * 4, parts = [];
for (let i = 0, k = 0; i < b64.length; i += step, k++) { const n = `data${k}.txt`; fs.writeFileSync(path.join(out, 'Build', n), b64.slice(i, i + step)); parts.push(n); }
const html = fs.readFileSync(path.join(__dirname, 'artifact_index.html'), 'utf8')
  .replace('%PARTS%', JSON.stringify(parts)).replace('%GZ%', String(gz.length)).replace('%RAW%', String(raw.length)).replace('%FWSIZE%', String(fs.statSync(path.join(out, 'Build/framework.js')).size));
fs.writeFileSync(path.join(out, 'index.html'), html);
for (const n of fs.readdirSync(path.join(out, 'Build'))) console.log(fs.statSync(path.join(out, 'Build', n)).size, n);
