const { createHub } = require('../src/server.cjs'),
  { chromium } = require('playwright')
const fs = require('fs'),
  path = require('path')
async function start() {
  const { server, pcKey } = createHub(
    fs.mkdtempSync(path.join(process.env.TEMP, 'AutomationTest-')),
    'build/runtime/web',
    0,
  )
  const browser = await chromium.launch({ channel: 'msedge' })
  try {
    const base = 'http://127.0.0.1:' + server.address().port
    const p = await browser.newPage()
    p.on('pageerror', (e) => console.error(e))
    p.on('console', (m) => console.log(m.text().slice(0, 200)))
    await p.goto(base + '/#pc=' + pcKey)
    for (const [width, height] of [
      [1366, 768],
      [390, 844],
      [1024, 720],
      [360, 700],
    ]) {
      await p.setViewportSize({ width, height })
      await p.waitForTimeout(850)
      await p.screenshot({ path: 'build/preview' + width + '.png' })
    }
  } finally {
    await browser.close()
    server.close()
  }
}
start().catch((e) => {
  console.error(e)
  process.exit(1)
})
