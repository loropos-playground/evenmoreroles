// Transforme build/pages.json en images JPEG de 784 x 500 dans assets/roles/. Demande Playwright.
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const pages = JSON.parse(fs.readFileSync(path.join(__dirname, 'build/pages.json'), 'utf8'));
const out = path.join(__dirname, '../../assets/roles');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 784, height: 500 } });
  for (const [id, svg] of Object.entries(pages)) {
    await page.setContent(`<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@700&display=swap"><body style="margin:0">${svg}</body>`);
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: `${out}/${id}.jpg`, type: 'jpeg', quality: 90 });
  }
  await browser.close();
})();
