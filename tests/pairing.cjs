const { chromium } = require('playwright'),
  assert = require('node:assert/strict')
;(async () => {
  const b = await chromium.launch({ channel: 'msedge' })
  try {
    for (const [width, height] of [
      [390, 810],
      [320, 590],
      [412, 880],
    ]) {
      const p = await b.newPage({
        isMobile: true,
        hasTouch: true,
        viewport: { width, height },
        reducedMotion: width === 320 ? 'reduce' : 'no-preference',
      })
      await p.addInitScript(() => {
        window.Pairing = {
          photo() {
            window.picked = true
          },
          scan() {
            window.testScan = true
          },
          message() {
            return ''
          },
          connect(link) {
            window.sent = link
            window.pairProgress(null)
          },
        }
      })
      await p.route('https://synk.test/**', (route) =>
        route.fulfill({
          path:
            'build/runtime/web/' + (new URL(route.request().url()).pathname.slice(1) || 'index.html'),
        }),
      )
      await p.goto('https://synk.test/')
      await p.locator('.scan-action').first().waitFor({ timeout: 5000 })
      await p.waitForTimeout(900)
      assert.equal(
        await p
          .locator('.pair-shell')
          .evaluate(
            (el) => el.scrollWidth <= el.clientWidth + 1 && el.scrollHeight <= el.clientHeight + 1,
          ),
        true,
      )
      assert.equal(
        await p.locator('.pulse-wire').evaluate((el) => getComputedStyle(el).animationName),
        width === 320 ? 'none' : 'light-up',
      )
      await p.screenshot({ path: 'build/pair' + width + '.png' })
      await p.getByText('Scan QR code').tap()
      assert.ok(await p.evaluate(() => window.testScan))
      await p.getByText('Use pairing link', { exact: true }).first().tap()
      await p.waitForTimeout(410)
      await p.screenshot({ path: 'build/manual' + width + '.png' })
      await p.locator('input').fill('test')
      await p.getByText('Connect', { exact: true }).tap()
      await p.getByText('Connecting…', { exact: true }).waitFor({ timeout: 3000 })
      assert.equal(await p.evaluate(() => window.sent), 'test')
      await p.evaluate(() => window.pairProgress('Invalid code.'))
      await p.getByRole('alert').waitFor()
      await p.getByRole('alert').getByText('Open QR image').tap()
      assert.ok(await p.evaluate(() => window.picked))
      await p.close()
      console.log('PASS', width)
    }
  } finally {
    await b.close()
  }
})()
