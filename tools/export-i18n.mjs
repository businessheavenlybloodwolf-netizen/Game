// Exportiert die Texte des Web-Spiels (src/i18n/*.js) als JSON für die Unity-Fassung:
//   unreal/LumiUE/Content/Lumi/Lang/<sprache>.json   (Lumi > Level importieren kopiert sie nach Resources/Lang)
// Aufruf: node tools/export-i18n.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const out = join(root, 'unreal', 'LumiUE', 'Content', 'Lumi', 'Lang');
mkdirSync(out, { recursive: true });
const { LANGS } = await import(pathToFileURL(join(root, 'src', 'i18n', 'index.js')).href);
const list = [];
for (const [code, dict] of Object.entries(LANGS)) {
  writeFileSync(join(out, code + '.json'), JSON.stringify(dict));
  list.push({ code, name: dict.name });
}
writeFileSync(join(out, 'index.json'), JSON.stringify(list));
console.log('✓ Sprachen:', list.map((l) => l.code).join(', '), '→', out);
