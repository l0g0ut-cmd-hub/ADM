// Закрывает веб-версию паролем: шифрует файлы Build (AES-256-GCM, ключ из пароля через PBKDF2) и кладёт рядом страницу входа.
// Без пароля файлы не открыть и по прямой ссылке. Запуск: WEB_PASSWORD=... node tools/web/protect.mjs <сайт Unity> <куда>
// Вместо сайта можно указать «form»: выйдет одна страница входа, без тренажёра за ней. «stub» — страница входа, за которой только надпись «тест» (gate.html).
import { webcrypto as wc } from "node:crypto";
import fs from "node:fs";
import zlib from "node:zlib";
import path from "node:path";

const [src, dst] = process.argv.slice(2), pass = (process.env.WEB_PASSWORD || "").trim();
if (!src || !dst) throw new Error("нужны две папки: сайт и результат");
if (pass.length < 12) throw new Error("пароль короче 12 символов");
const ITER = 600000, CHUNK = 4 * 1024 * 1024, enc = new TextEncoder(), b64 = (u) => Buffer.from(u).toString("base64");
const salt = wc.getRandomValues(new Uint8Array(16));
const base = await wc.subtle.importKey("raw", enc.encode(pass), "PBKDF2", false, ["deriveKey"]);
const key = await wc.subtle.deriveKey({ name: "PBKDF2", salt, iterations: ITER, hash: "SHA-256" }, base, { name: "AES-GCM", length: 256 }, false, ["encrypt"]);

/** Кусок i файла name: номер куска в одноразовом числе, имя и число кусков — в проверяемых данных, чтобы куски нельзя было переставить. */
const seal = (prefix, name, i, n, data) => {
  const iv = new Uint8Array(12); iv.set(prefix); new DataView(iv.buffer).setUint32(8, i);
  return wc.subtle.encrypt({ name: "AES-GCM", iv, additionalData: enc.encode(`${name}|${i}|${n}`) }, key, data);
};

const stub = src === "stub", formOnly = stub || src === "form", html = formOnly ? "" : fs.readFileSync(path.join(src, "index.html"), "utf8");
const pick = (k) => { const m = html.match(new RegExp(`${k}:\\s*(?:buildUrl \\+ )?"([^"]*)"`)); if (!m) throw new Error("в index.html нет " + k); return m[1].replace(/^\//, ""); };
const loader = formOnly ? "" : html.match(/loaderUrl = buildUrl \+ "\/([^"]+)"/)[1];
const files = formOnly ? {} : { loader, data: pick("dataUrl"), framework: pick("frameworkUrl"), code: pick("codeUrl") };

fs.rmSync(dst, { recursive: true, force: true }); fs.mkdirSync(path.join(dst, formOnly ? "" : "Build"), { recursive: true });
const man = { salt: b64(salt), iter: ITER, chunk: CHUNK };
if (!formOnly) Object.assign(man, { files: {}, productName: pick("productName"), companyName: pick("companyName"), productVersion: pick("productVersion") });
{ const p = wc.getRandomValues(new Uint8Array(8)); man.check = { iv: b64(p), data: b64(new Uint8Array(await seal(p, "check", 0, 1, enc.encode(stub ? "тест" : "adm")))) }; }
const stamp = Buffer.from(wc.getRandomValues(new Uint8Array(6))).toString("hex");   // метка в адресе: браузер не возьмёт старый файл из кеша, а на сервере файл просто заменится
for (const [role, name] of Object.entries(files)) {
  let buf = fs.readFileSync(path.join(src, "Build", name));
  if (role === "loader") {   // сервер открывает страницу в закрытом режиме, кеш браузера в нём недоступен: пусть загрузчик Unity качает файлы без него
    const js = buf.toString("utf8"), cut = js.replace(/(\w+)\.companyName&&\1\.productName\?\1\.cachedFetch:(\1\.fetchWithProgress)/, "$2");
    if (cut === js) throw new Error("в загрузчике Unity не нашлось место с кешем: проверь protect.mjs");
    buf = Buffer.from(cut, "utf8");
  }
  // Unity сжимает файлы Brotli и распаковывает их своим скриптом: на телефоне это долго и съедает память. Перекладываем в gzip, его браузер распаковывает сам и по частям
  const raw = buf.length, br = buf.subarray(0, 64).includes("UnityWeb Compressed Content (brotli)");
  if (name.endsWith(".unityweb") && !br) throw new Error(name + ": неизвестное сжатие");
  buf = zlib.gzipSync(br ? zlib.brotliDecompressSync(buf, { maxOutputLength: 2 ** 31 - 1 }) : buf, { level: 9 });
  const n = Math.max(1, Math.ceil(buf.length / CHUNK)), p = wc.getRandomValues(new Uint8Array(8)), out = [];
  for (let i = 0; i < n; i++) out.push(Buffer.from(await seal(p, role, i, n, buf.subarray(i * CHUNK, (i + 1) * CHUNK))));
  const f = `Build/${role}.bin`; fs.writeFileSync(path.join(dst, f), Buffer.concat(out));
  man.files[role] = { url: `${f}?v=${stamp}`, iv: b64(p), n, size: buf.length };
  console.log(role, (raw / 1048576).toFixed(1) + " → " + (buf.length / 1048576).toFixed(1) + " МБ", "кусков " + n);
}
const page = fs.readFileSync(new URL(stub ? "./gate.html" : "./login.html", import.meta.url), "utf8");
if (!page.includes("/*MANIFEST*/null")) throw new Error("в login.html нет места под описание файлов");
fs.writeFileSync(path.join(dst, "index.html"), page.replace("/*MANIFEST*/null", () => JSON.stringify(man)));
if (!formOnly) fs.copyFileSync(path.join(src, "TemplateData/favicon.ico"), path.join(dst, "favicon.ico"));
