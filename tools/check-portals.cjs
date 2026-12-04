// Prüft in allen Welten/Leveln, ob Bäume oder andere Deko Röhren/Tore versperren.
// Aufruf: node tools/check-portals.cjs      (nutzt dieselbe Export-Seite wie export-unreal.cjs)
const { build } = require('esbuild');
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
const root = path.join(__dirname, '..');
const tmp = path.join(__dirname, 'unreal-export', 'dist');

(async () => {
  fs.mkdirSync(tmp, { recursive: true });
  await build({ entryPoints: [path.join(__dirname, 'unreal-export', 'entry.js')], bundle: true, format: 'iife', outfile: path.join(tmp, 'export.js'), logLevel: 'error', nodePaths: [path.join(root, 'node_modules')] });
  const tpl = fs.readFileSync(path.join(root, 'src', 'index.template.html'), 'utf8').replace('/*CSS*/', () => fs.readFileSync(path.join(root, 'src', 'style.css'), 'utf8'));
  fs.writeFileSync(path.join(tmp, 'export.html'), tpl.replace('<!--SCRIPT-->', '<script src="export.js"></script>'));
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 640, height: 360 } });
  page.setDefaultTimeout(900000);
  page.on('pageerror', (e) => console.error('Fehler im Spiel:', e.message));
  await page.goto('file://' + path.join(tmp, 'export.html'));
  await page.evaluate(() => { localStorage.clear(); localStorage.setItem('lumi_gfx', 'high'); localStorage.setItem('lumi_lang', 'de'); });
  await page.goto('file://' + path.join(tmp, 'export.html'));
  await page.waitForFunction(() => window.__lumi && window.__lumi.level && window.__lumiPortalBlockers);
  let total = 0;
  for (let w = 0; w < 8; w++) for (const i of [-1, 0, 1, 2, 3, 4, 5, 6]) {
    const r = await page.evaluate(([w, i]) => window.__lumiPortalBlockers(w, i), [w, i]);
    for (const p of r) {
      total += p.hits.length;
      console.log(`W${w}_${i < 0 ? 'Reich' : i}  ${p.pipe ? 'Röhre' : 'Tor'} ${p.portal} @(${p.x}, ${p.z}) oben ${p.top}:`);
      for (const h of p.hits) console.log(`    ${h.name} bei (${h.x}, ${h.z}) ab y=${h.y}, ${h.w} m breit, ${h.h} m hoch`);
    }
  }
  console.log(total ? `${total} versperrende Objekte gefunden.` : 'Keine Röhre/kein Tor versperrt.');
  await browser.close();
})();
