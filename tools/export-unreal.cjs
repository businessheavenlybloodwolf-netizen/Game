// Exportiert alle Level für das Unreal-Projekt (unreal/LumiUE/Import):
//   pro Level  W<welt>_<level>.glb  (Szenerie mit Texturen) und  W<welt>_<level>.json  (Spieldaten)
// Level: -1 = Reich (offene Welt), 0–4 = Herausforderungs-Sublevel, 5 = Boss, 6 = Bonus
// Aufruf: node tools/export-unreal.cjs [welt,welt,...] [level,level,...]
// Benötigt: npm install (esbuild, playwright) und  npx playwright install chromium
const { build } = require('esbuild');
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
const root = path.join(__dirname, '..');
const outDir = path.join(root, 'unreal', 'LumiUE', 'Import');          // .glb → werden im Editor importiert
const dataDir = path.join(root, 'unreal', 'LumiUE', 'Content', 'Lumi', 'Data'); // .json → liest das Spiel zur Laufzeit
const tmp = path.join(__dirname, 'unreal-export', 'dist');

(async () => {
  const worlds = process.argv[2] && !process.argv[2].startsWith('--') ? process.argv[2].split(',').map(Number) : [0, 1, 2, 3, 4, 5, 6, 7];
  const levels = process.argv[3] ? process.argv[3].split(',').map(Number) : [-1, 0, 1, 2, 3, 4, 5, 6];
  fs.mkdirSync(path.join(outDir, 'Models'), { recursive: true }); fs.mkdirSync(dataDir, { recursive: true }); fs.mkdirSync(tmp, { recursive: true });
  await build({ entryPoints: [path.join(__dirname, 'unreal-export', 'entry.js')], bundle: true, format: 'iife', outfile: path.join(tmp, 'export.js'), logLevel: 'error', nodePaths: [path.join(root, 'node_modules')] });
  const tpl = fs.readFileSync(path.join(root, 'src', 'index.template.html'), 'utf8').replace('/*CSS*/', () => fs.readFileSync(path.join(root, 'src', 'style.css'), 'utf8'));
  fs.writeFileSync(path.join(tmp, 'export.html'), tpl.replace('<!--SCRIPT-->', '<script src="export.js"></script>'));
  const browser = await chromium.launch({ args: process.env.LUMI_SWIFTSHADER ? ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] : [] });
  const page = await browser.newPage({ viewport: { width: 640, height: 360 } });
  page.setDefaultTimeout(900000);
  page.on('pageerror', (e) => console.error('Fehler im Spiel:', e.message));
  await page.goto('file://' + path.join(tmp, 'export.html'));
  await page.evaluate(() => { localStorage.clear(); localStorage.setItem('lumi_gfx', 'high'); localStorage.setItem('lumi_lang', 'de'); });
  await page.goto('file://' + path.join(tmp, 'export.html'));
  await page.waitForFunction(() => window.__lumi && window.__lumi.level && window.__lumiExport);
  const index = [];
  if (!process.argv[2] || process.argv.includes('--models') || process.argv.includes('--only-models')) {
    const mods = await page.evaluate(() => window.__lumiExportModels());
    for (const [n, b] of Object.entries(mods)) if (b) fs.writeFileSync(path.join(outDir, 'Models', n + '.glb'), Buffer.from(b, 'base64'));
    console.log('✓ Modelle:', Object.keys(mods).join(', '));
  }
  // node tools/export-unreal.cjs --only-models  → nur die allgemeinen Modelle (Lumi, Sammelobjekte …), keine Level
  if (process.argv.includes('--only-models')) { await browser.close(); return; }
  // Audio: Effekte + Musik als WAV (unreal/LumiUE/Content/Lumi/Audio/{Sfx,Music}) – beim vollen Export und mit --only-audio
  if (!process.argv[2] || process.argv.includes('--only-audio')) {
    const audioDir = path.join(root, 'unreal', 'LumiUE', 'Content', 'Lumi', 'Audio');
    fs.mkdirSync(path.join(audioDir, 'Sfx'), { recursive: true }); fs.mkdirSync(path.join(audioDir, 'Music'), { recursive: true });
    const au = await page.evaluate(() => window.__lumiExportAudio());
    for (const [n, b] of Object.entries(au.sfx)) fs.writeFileSync(path.join(audioDir, 'Sfx', n + '.wav'), Buffer.from(b, 'base64'));
    for (const [n, b] of Object.entries(au.music)) fs.writeFileSync(path.join(audioDir, 'Music', n + '.wav'), Buffer.from(b, 'base64'));
    console.log('✓ Audio:', Object.keys(au.sfx).length, 'Effekte,', Object.keys(au.music).length, 'Musikstücke');
    if (process.argv.includes('--only-audio')) { await browser.close(); return; }
  }
  for (const w of worlds) for (const i of levels) {
    const t0 = Date.now();
    const r = await page.evaluate(([w, i]) => window.__lumiExport(w, i), [w, i]);
    const name = `W${w}_${i < 0 ? 'Reich' : i}`;
    fs.writeFileSync(path.join(outDir, name + '.glb'), Buffer.from(r.glb, 'base64'));
    fs.writeFileSync(path.join(dataDir, name + '.json'), r.json);
    for (const [n, b] of Object.entries(r.models)) if (b) fs.writeFileSync(path.join(outDir, name + '_' + n + '.glb'), Buffer.from(b, 'base64'));
    const kb = Math.round(fs.statSync(path.join(outDir, name + '.glb')).size / 1024);
    index.push({ name, world: w, level: i });
    console.log(`✓ ${name}: ${r.meshes} Teile, ${r.materials} Materialien, ${kb} KB, ${Date.now() - t0} ms`);
  }
  if (!process.argv[2]) fs.writeFileSync(path.join(dataDir, 'index.json'), JSON.stringify(index, null, 1));
  await browser.close();
})();
