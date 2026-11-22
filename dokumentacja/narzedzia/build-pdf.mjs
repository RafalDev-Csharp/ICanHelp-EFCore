// Dokumentacja ogólna → jeden PDF.
// Skleja rozdziały dokumentacja/ogolna/NN-*.md (w kolejności numerów), zamienia Markdown na HTML (prosty konwerter
// niżej – tylko składnia, której używają rozdziały), wkleja diagramy SVG i drukuje do PDF Chromium z Playwrighta
// (zależność frontendu – wystarczy `npm ci` w ICanHelp.Web). Uruchomienie: dokumentacja\zbuduj-pdf.cmd
//
//   node dokumentacja/narzedzia/build-pdf.mjs [--html]   # --html: zapisuje też podgląd HTML obok PDF-a
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const docDir = join(here, '..', 'ogolna');
const outPdf = join(docDir, 'ICanHelp-dokumentacja-ogolna.pdf');
const outHtml = join(here, 'podglad-ogolna.html');
const TITLE = 'ICanHelp – dokumentacja ogólna';

const chapters = readdirSync(docDir)
  .filter((f) => /^\d{2}-.+\.md$/.test(f))
  .sort()
  .map((file) => ({ file, id: file.replace(/\.md$/, ''), text: readFileSync(join(docDir, file), 'utf8') }));

if (chapters.length === 0) {
  throw new Error(`Brak rozdziałów w ${docDir}`);
}

// ---------------- Markdown → HTML ----------------

const escapeHtml = (s) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

function slug(text) {
  return text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/ł/g, 'l')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '');
}

// Link do innego rozdziału (`05-droga….md` lub `05-droga….md#sekcja`) → kotwica rozdziału w PDF.
function resolveHref(href) {
  const md = href.match(/^(\d{2}-[^#)]+)\.md(#.*)?$/);
  if (md) {
    return `#${md[1]}`;
  }
  return href;
}

function inline(text) {
  // Najpierw wycinamy `kod`, żeby nic w nim nie było traktowane jak formatowanie.
  const codes = [];
  let s = text.replace(/`([^`]+)`/g, (_, code) => {
    codes.push(`<code>${escapeHtml(code)}</code>`);
    return `\u0000${codes.length - 1}\u0000`;
  });
  s = escapeHtml(s);
  s = s.replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (_, label, href) => {
    const target = resolveHref(href);
    const external = /^https?:/.test(target);
    return `<a href="${target}"${external ? ' class="ext"' : ''}>${label}</a>`;
  });
  s = s.replace(/(^|[\s(])(https?:\/\/[^\s<)]+[^\s<).,;:])/g, '$1<a class="ext" href="$2">$2</a>');
  s = s.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  s = s.replace(/(^|[^*\w])\*([^*\s][^*]*)\*(?!\w)/g, '$1<em>$2</em>');
  return s.replace(/\u0000(\d+)\u0000/g, (_, i) => codes[Number(i)]);
}

let figureCount = 0;

function figure(alt, src) {
  const path = join(docDir, src);
  if (!existsSync(path)) {
    throw new Error(`Brak pliku diagramu: ${src}`);
  }
  // Każdy diagram ma własne id (np. grot strzałki „a”) – w jednym HTML-u muszą być unikalne.
  const prefix = `fig${++figureCount}-`;
  const svg = readFileSync(path, 'utf8')
    .replace(/<\?xml[^>]*>/, '')
    .replace(/\bid="([^"]+)"/g, `id="${prefix}$1"`)
    .replace(/url\(#([^)]+)\)/g, `url(#${prefix}$1)`);
  return `<figure>${svg}<figcaption>${inline(alt)}</figcaption></figure>`;
}

function splitRow(line) {
  return line
    .trim()
    .replace(/^\||\|$/g, '')
    .split('|')
    .map((c) => c.trim());
}

function markdownToHtml(md, chapterId) {
  const lines = md.replace(/\r\n/g, '\n').split('\n');
  const out = [];
  let i = 0;
  let firstHeading = true;

  const isBlockStart = (l) =>
    /^(#{1,4}) /.test(l) ||
    /^```/.test(l) ||
    /^> ?/.test(l) ||
    /^\s*[-*] /.test(l) ||
    /^\s*\d+\. /.test(l) ||
    /^\|/.test(l) ||
    /^!\[/.test(l) ||
    /^---+\s*$/.test(l);

  while (i < lines.length) {
    const line = lines[i];

    if (/^\s*$/.test(line)) {
      i++;
      continue;
    }

    const h = line.match(/^(#{1,4}) (.*)$/);
    if (h) {
      const level = h[1].length;
      const id = firstHeading && level === 1 ? chapterId : `${chapterId}--${slug(h[2])}`;
      firstHeading = false;
      out.push(`<h${level} id="${id}">${inline(h[2])}</h${level}>`);
      i++;
      continue;
    }

    if (/^```/.test(line)) {
      const lang = line.slice(3).trim();
      const body = [];
      i++;
      while (i < lines.length && !/^```/.test(lines[i])) {
        body.push(lines[i]);
        i++;
      }
      i++;
      // Krótki blok zostaje w całości na jednej stronie; długi może się podzielić (bez pustej pół strony).
      const size = body.length > 16 ? ' long' : '';
      out.push(`<pre class="lang-${lang || 'text'}${size}"><code>${escapeHtml(body.join('\n'))}</code></pre>`);
      continue;
    }

    if (/^> ?/.test(line)) {
      const body = [];
      while (i < lines.length && /^> ?/.test(lines[i])) {
        body.push(lines[i].replace(/^> ?/, ''));
        i++;
      }
      const inner = markdownToHtml(body.join('\n'), `${chapterId}-q`).replace(/ id="[^"]*"/g, '');
      const why = /^\s*\*\*Dlaczego/.test(body[0]);
      out.push(`<aside class="${why ? 'why' : 'note'}">${inner}</aside>`);
      continue;
    }

    const img = line.match(/^!\[([^\]]*)\]\(([^)]+)\)\s*$/);
    if (img) {
      out.push(figure(img[1], img[2]));
      i++;
      continue;
    }

    if (/^\|/.test(line)) {
      const header = splitRow(line);
      i += 2; // nagłówek + separator
      const rows = [];
      while (i < lines.length && /^\|/.test(lines[i])) {
        rows.push(splitRow(lines[i]));
        i++;
      }
      out.push(
        '<table><thead><tr>' +
          header.map((c) => `<th>${inline(c)}</th>`).join('') +
          '</tr></thead><tbody>' +
          rows.map((r) => '<tr>' + r.map((c) => `<td>${inline(c)}</td>`).join('') + '</tr>').join('') +
          '</tbody></table>',
      );
      continue;
    }

    const listMatch = line.match(/^\s*([-*]|\d+\.) /);
    if (listMatch) {
      const ordered = /\d/.test(listMatch[1]);
      const items = [];
      while (i < lines.length) {
        const l = lines[i];
        const item = l.match(/^\s*(?:[-*]|\d+\.) (.*)$/);
        if (item && (ordered ? /^\s*\d+\. /.test(l) : /^\s*[-*] /.test(l))) {
          items.push(item[1]);
          i++;
        } else if (items.length && /^\s{2,}\S/.test(l)) {
          items[items.length - 1] += ' ' + l.trim(); // kontynuacja punktu
          i++;
        } else {
          break;
        }
      }
      const tag = ordered ? 'ol' : 'ul';
      out.push(`<${tag}>${items.map((it) => `<li>${inline(it)}</li>`).join('')}</${tag}>`);
      continue;
    }

    if (/^---+\s*$/.test(line)) {
      out.push('<hr>');
      i++;
      continue;
    }

    const para = [line.trim()];
    i++;
    while (i < lines.length && !/^\s*$/.test(lines[i]) && !isBlockStart(lines[i])) {
      para.push(lines[i].trim());
      i++;
    }
    out.push(`<p>${inline(para.join(' '))}</p>`);
  }

  return out.join('\n');
}

// ---------------- dokument ----------------

const chapterTitle = (text) => (text.match(/^# (.*)$/m)?.[1] ?? '').trim();
const today = new Date().toLocaleDateString('pl-PL', { day: 'numeric', month: 'long', year: 'numeric' });

const toc = chapters
  .map((c) => {
    const t = chapterTitle(c.text);
    const m = t.match(/^(\d+)\.\s*(.*)$/);
    return `<li><a href="#${c.id}"><span class="num">${m ? m[1] : ''}</span>${inline(m ? m[2] : t)}</a></li>`;
  })
  .join('');

const body = chapters.map((c) => `<section class="chapter">${markdownToHtml(c.text, c.id)}</section>`).join('\n');

const css = `
@page { size: A4; margin: 18mm 16mm 18mm 16mm; }
* { box-sizing: border-box; }
html { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
body { font-family: 'Segoe UI', 'Noto Sans', Arial, sans-serif; font-size: 10.5pt; line-height: 1.5; color: #1d1d1f; margin: 0; }
.cover { height: 255mm; display: flex; flex-direction: column; justify-content: center; page-break-after: always; }
.cover .brand { color: #e8892c; font-weight: 700; letter-spacing: .08em; text-transform: uppercase; font-size: 11pt; }
.cover h1 { font-size: 34pt; line-height: 1.15; margin: 8mm 0 4mm; border: 0; }
.cover .sub { font-size: 14pt; color: #444; max-width: 140mm; }
.cover .meta { margin-top: 18mm; color: #666; font-size: 10pt; border-top: 3px solid #e8892c; padding-top: 4mm; width: 120mm; }
.toc { page-break-after: always; }
.toc h2 { font-size: 20pt; margin-top: 0; border: 0; }
.toc ol { list-style: none; padding: 0; margin: 0; }
.toc li { border-bottom: 1px solid #eee; }
.toc li a { display: flex; gap: 6mm; padding: 2.6mm 0; color: #1d1d1f; text-decoration: none; font-size: 12pt; }
.toc .num { color: #e8892c; font-weight: 700; width: 8mm; text-align: right; }
.chapter { page-break-before: always; }
.chapter:first-of-type { page-break-before: auto; }
h1 { font-size: 22pt; margin: 0 0 5mm; padding-bottom: 2mm; border-bottom: 3px solid #e8892c; }
h2 { font-size: 15pt; margin: 7mm 0 2.5mm; color: #24479a; page-break-after: avoid; }
h3 { font-size: 12pt; margin: 5mm 0 2mm; page-break-after: avoid; }
h4 { font-size: 11pt; margin: 4mm 0 1.5mm; page-break-after: avoid; }
p { margin: 0 0 2.6mm; }
ul, ol { margin: 0 0 3mm; padding-left: 6mm; }
li { margin: 0 0 1.2mm; }
a { color: #24479a; text-decoration: none; }
code { font-family: 'Cascadia Mono', Consolas, 'Courier New', monospace; font-size: 8.8pt; background: #f2f4f8; padding: 0.2mm 1mm; border-radius: 1mm; }
pre { background: #f6f8fb; border: 1px solid #e1e6ef; border-left: 3px solid #3b6fd8; border-radius: 2mm; padding: 3mm 4mm; font-size: 7.9pt; line-height: 1.42; white-space: pre-wrap; word-break: break-word; page-break-inside: avoid; margin: 0 0 3.5mm; }
pre.long { page-break-inside: auto; orphans: 8; widows: 8; }
pre code { background: none; padding: 0; font-size: inherit; }
table { width: 100%; border-collapse: collapse; margin: 1mm 0 4mm; font-size: 9.4pt; page-break-inside: auto; }
tr { page-break-inside: avoid; }
th { background: #f3f5f9; text-align: left; font-weight: 600; }
th, td { border: 1px solid #dfe3ea; padding: 1.6mm 2.2mm; vertical-align: top; }
aside { border-radius: 2mm; padding: 3mm 4mm 1mm; margin: 2mm 0 4mm; page-break-inside: avoid; }
aside.why { background: #fff6ec; border-left: 4px solid #e8892c; }
aside.note { background: #f3f6fc; border-left: 4px solid #3b6fd8; }
figure { margin: 3mm 0 5mm; text-align: center; page-break-inside: avoid; }
figure svg { width: 100%; height: auto; max-height: 200mm; border: 1px solid #eee; border-radius: 2mm; }
figcaption { font-size: 9pt; color: #666; margin-top: 1.5mm; font-style: italic; }
hr { border: 0; border-top: 1px solid #ddd; margin: 5mm 0; }
`;

const html = `<!doctype html>
<html lang="pl"><head><meta charset="utf-8"><title>${TITLE}</title><style>${css}</style></head>
<body>
<div class="cover">
  <div class="brand">ICanHelp</div>
  <h1>Dokumentacja ogólna</h1>
  <div class="sub">Jak działa aplikacja, jak płyną requesty i dlaczego jest zbudowana właśnie tak – bez wchodzenia w każdy szczegół.</div>
  <div class="meta">Marketplace drobnej pomocy sąsiedzkiej · .NET 9 + Angular / Ionic (PWA)<br>Stan na ${today}</div>
</div>
<nav class="toc"><h2>Spis treści</h2><ol>${toc}</ol></nav>
${body}
</body></html>`;

// ---------------- druk ----------------

const require = createRequire(join(root, 'ICanHelp.Web', 'package.json'));
let chromium;
try {
  ({ chromium } = require('@playwright/test'));
} catch {
  throw new Error('Brak Playwrighta – uruchom najpierw `npm ci` w folderze ICanHelp.Web.');
}

if (process.argv.includes('--html')) {
  writeFileSync(outHtml, html, 'utf8');
  console.log(`Podgląd HTML: ${outHtml}`);
}

let browser;
try {
  browser = await chromium.launch();
} catch {
  // Bez pobranej przeglądarki Playwrighta – zainstalowany Chrome.
  browser = await chromium.launch({ channel: 'chrome' });
}

try {
  const page = await browser.newPage();
  await page.setContent(html, { waitUntil: 'load' });
  await page.pdf({
    path: outPdf,
    format: 'A4',
    printBackground: true,
    displayHeaderFooter: true,
    headerTemplate: '<div></div>',
    footerTemplate: `<div style="width:100%;font-family:Segoe UI,Arial,sans-serif;font-size:8px;color:#888;padding:0 16mm;display:flex;justify-content:space-between;">
      <span>${TITLE}</span><span><span class="pageNumber"></span> / <span class="totalPages"></span></span></div>`,
    margin: { top: '16mm', bottom: '18mm', left: '16mm', right: '16mm' },
    outline: true,
    tagged: true,
  });
  console.log(`PDF: ${outPdf} (${chapters.length} rozdziałów)`);
} finally {
  await browser.close();
}
