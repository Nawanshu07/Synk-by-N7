const { chromium } = require('playwright')
const fs = require('fs')
const { pathToFileURL } = require('url')
const assert = require('assert/strict')
async function run() {
  const chrome = process.env.LOCALAPPDATA + '/ms-playwright/chromium-1223/chrome-win64/chrome.exe'
  const browser = await chromium.launch(
    fs.existsSync(chrome) ? { executablePath: chrome } : { channel: 'msedge' },
  )
  try {
    const page = await browser.newPage({ viewport: { width: 1040, height: 830 } })
    await page.goto(pathToFileURL('brand/Synk Logo.html').href)
    for (const width of [1040, 360]) {
      await page.setViewportSize({ width, height: 830 })
      assert(
        await page.evaluate(
          () =>
            document.documentElement.scrollWidth <= innerWidth &&
            Array.from(document.images).every((i) => i.naturalWidth > 0),
        ),
      )
      if (width === 1040) await page.screenshot({ path: 'brand/Preview.png', fullPage: true })
    }
    const ico = fs.readFileSync('brand/Synk.ico')
    assert.equal(ico.readUInt16LE(4), 10)
    for (let i = 0; i < 10; i++) {
      const p = 6 + i * 16,
        w = ico[p] || 256,
        start = ico.readUInt32LE(p + 12)
      assert.equal(ico.readUInt32BE(start + 16), w)
      assert.equal(ico.readUInt32BE(start + 20), w)
    }
    console.log('Desktop and mobile logo previews, all 10 ICO sizes passed')
  } finally {
    await browser.close()
  }
}
run().catch((e) => {
  console.error(e)
  process.exit(1)
})
