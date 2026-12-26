// Transforme build/pages.json en images dans assets/home/. Demande Playwright et la police Amatic SC (licence OFL).
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const { scenes, textes } = JSON.parse(fs.readFileSync(path.join(__dirname, 'build/pages.json'), 'utf8'));
const out = path.join(__dirname, '../../assets/home');
const MARGE = 12; // autour de chaque texte ; HomeScreenArt.Margin doit être identique

(async () => {
  const browser = await chromium.launch();
  const bg = await browser.newPage({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 4 / 3 });
  for (const [name, svg] of Object.entries(scenes)) {
    await bg.setContent(`<body style="margin:0;background:#0c1d1a">${svg}</body>`);
    await bg.screenshot({ path: `${out}/scene-${name}.jpg`, type: 'jpeg', quality: 90 });
  }
  const page = await browser.newPage({ viewport: { width: 1400, height: 400 }, deviceScaleFactor: 2 });
  const chevron = d => `<svg id="x" width="64" height="64" viewBox="0 0 64 64" style="padding:${MARGE}px;display:block" fill="none" stroke="#fff" stroke-linecap="round" stroke-linejoin="round"><circle cx="32" cy="32" r="30.5" stroke-width="3" stroke-opacity=".55" fill="#040c0b" fill-opacity=".45"/><path d="${d}" stroke-width="4"/></svg>`;
  const shot = async (name, html) => {
    await page.setContent(`<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Amatic+SC:wght@700&display=swap"><body style="margin:0;background:transparent">${html}</body>`);
    if (!await page.evaluate(() => document.fonts.load('700 40px "Amatic SC"', 'aé').then(f => f.length))) throw new Error('police Amatic SC absente');
    await page.locator('#x').screenshot({ path: `${out}/${name}.png`, omitBackground: true });
  };
  for (const [name, text, size] of textes)
    await shot(name, `<span id="x" style="display:inline-block;padding:${MARGE}px;color:#fff;font:700 ${size}px/1 'Amatic SC';white-space:nowrap">${text}</span>`);
  await shot('previous', chevron('M36 21l-11 11 11 11'));
  await shot('next', chevron('M28 21l11 11-11 11'));
  await browser.close();
})();
