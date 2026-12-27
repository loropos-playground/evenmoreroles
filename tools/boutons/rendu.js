// Transforme build/pages.json en PNG transparents : 256 px pour assets/buttons/, 128 px pour assets/icons/. Demande Playwright.
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const pages = JSON.parse(fs.readFileSync(path.join(__dirname, 'build/pages.json'), 'utf8'));
const out = path.join(__dirname, '../../assets');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage();
  for (const [name, svg] of Object.entries(pages)) {
    const size = name.startsWith('icons/') ? 128 : 256;
    await page.setViewportSize({ width: size, height: size });
    await page.setContent(`<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@700&display=swap"><body style="margin:0">${svg}</body>`);
    await page.evaluate(() => document.fonts.ready);
    fs.mkdirSync(path.dirname(`${out}/${name}`), { recursive: true });
    await page.screenshot({ path: `${out}/${name}.png`, omitBackground: true });
  }
  await browser.close();
})();
