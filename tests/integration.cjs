const { createHub } = require('../src/server.cjs'),
  { chromium } = require('playwright')
const fs = require('fs'),
  path = require('path'),
  assert = require('node:assert/strict')
const { once } = require('events')
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const button = (p, name) => p.getByRole('button', { name, exact: true })
const testDir = fs.mkdtempSync(path.resolve('build/Test hub-'))
async function start() {
  let powerCalls = 0
  let fired
  const { server, pcKey, desktopUpdate } = createHub(testDir, 'build/runtime/web', 0, async () => {
    powerCalls++
  }, (id, request) => { fired = id; desktopUpdate({ request, status: "Finished" }) })
  await once(server, 'listening')
  const chrome = process.env.LOCALAPPDATA + '/ms-playwright/chromium-1223/chrome-win64/chrome.exe'
  const browser = await chromium.launch(
    fs.existsSync(chrome) ? { executablePath: chrome } : { channel: 'msedge' },
  )
  const errors = []
  try {
    const base = 'http://127.0.0.1:' + server.address().port
    const req = async (auth, route, data = {}, status = 200) => {
      const res = await fetch(base + '/api/' + route, {
        method: 'POST',
        body: JSON.stringify(data),
        headers: { authorization: 'Bearer ' + auth, 'content-type': 'application/json' },
      })
      const json = await res.json()
      assert.equal(res.status, status, route + ': ' + (json.error || res.status))
      return json
    }
    const pc = (route, data, status) => req(pcKey, route, data, status)
    const p = await browser.newPage({ viewport: { width: 1366, height: 768 } })
    const phone = await browser.newPage({
      viewport: { width: 390, height: 844 },
      hasTouch: true,
      isMobile: true,
    })
    for (const page of [p, phone]) {
      page.setDefaultTimeout(15000)
      page.on('pageerror', (e) => errors.push(e.message))
    }
    await req('', 'state', {}, 401)
    await req('invalid', 'run', { flow: 'home', rev: 1 }, 401)
    await p.goto(base + '/#pc=' + pcKey)
    await p.locator('.node.start').waitFor()
    await button(p, 'Run workflow').click()
    await p.locator('footer').getByText('Completed').first().waitFor()
    await p
      .locator('footer')
      .getByText(/Windows Update/)
      .first()
      .waitFor()
    await p
      .locator('footer')
      .getByText(/Skipped/)
      .waitFor()
    await p.locator('.node.skipped').waitFor()
    await p.locator('.flow-trace.done').first().waitFor({ state: 'attached' })
    assert.equal(
      await p
        .locator('.flow-trace.done')
        .first()
        .evaluate((el) => getComputedStyle(el).animationName),
      'signal',
    )
    await p.emulateMedia({ reducedMotion: 'reduce' })
    assert.equal(
      await p
        .locator('.flow-trace.done')
        .first()
        .evaluate((el) => getComputedStyle(el).display),
      'none',
    )
    await p.emulateMedia({ reducedMotion: 'no-preference' })
    await p.locator('.foot').click()
    console.log('PC starter flow and unpaired state passed')
    await button(p, 'Devices').click()
    await p.getByText('Browser pairing over Tailscale').click()
    await p.getByLabel('Private HTTPS address').fill('https://hub.example.ts.net:8443')
    const response = p.waitForResponse((r) => r.url().endsWith('/invite'))
    await button(p, 'Create QR code').click()
    const invitation = await (await response).json()
    assert.match(invitation.image, /^data:image\/png;base64,/)
    const pair = new URL(invitation.link).hash
    await phone.goto(base + '/' + pair)
    await button(phone,'Run PC check-in').waitFor()
    await phone.locator('.flow-name').first().tap()
    await phone.locator('.flow-start').waitFor()
    await req('', 'pair', { code: pair.slice(6) }, 401)
    const token = await phone.evaluate(() => localStorage.getItem('phone'))
    const mobile = (route, data, status) => req(token, route, data, status)
    desktopUpdate({available:[{id:'sample', name:'System check'}]})
    await req('', 'mobile', {id:'sample'}, 401)
    await pc('mobile', {id:'sample'}, 403)
    await mobile('mobile', {id:'sample', command:'ver'}, 409)
    await mobile('mobile', {id:'unknown'}, 409)
    assert.equal(fired, undefined)
    await button(phone, 'Commands').tap()
    await button(phone, 'System check').tap()
    await button(phone, 'Run System check on PC').tap()
    await phone.getByText('System check · Finished').waitFor()
    assert.equal(fired, 'sample')
    await button(phone, 'Close').tap()
    desktopUpdate({available:[]})
    await mobile('mobile', {id:'sample'}, 409)
    console.log('Paired mobile trigger, refusal of extra command text and revocation passed')
    await mobile('desktop-notify', { text: 'spoof' }, 403)
    await pc('desktop-notify', { text: 'Desktop automation finished' })
    assert.equal((await mobile('state')).messages[0].text, 'Desktop automation finished')
    await mobile('permission', { enabled: true }, 403)
    await mobile('approve', { name: 'new' }, 403)
    await mobile('run', { action: 'power', rev: 1, confirmed: true }, 403)
    await pc('run', { action: 'power', rev: 1 }, 403)
    await mobile('run', { action: 'cmd', value: 'bad', rev: 1 }, 400)
    await button(p, 'Disconnect phone').waitFor()
    await button(p, 'Close').click()
    await button(phone, 'Run').tap()
    await phone.locator('footer').getByText('Completed').first().waitFor()
    await phone.locator('.foot').tap()
    assert.match((await mobile('state')).messages[0].text, /PC check complete/)
    assert.equal(await button(phone,'Inbox').count(),0)
    assert.equal(await button(phone,'Help').count(),0)
    await button(phone,'Devices').tap()
    await button(phone,'Commands').tap()
    await phone.locator('.terminal-entry').tap()
    await phone.getByText('Open Synk for Android').waitFor()
    await button(phone, 'Close').tap()
    await button(phone,'Workflows').tap()
    for (const page of [p,phone]) for (const name of ['Run history','Inbox'])
      assert.equal(await button(page,name).count(),0)
    await phone.locator('.flow-name').first().tap()
    await phone.locator('.phone-page').waitFor({state:'detached'})
    await req('', 'sshinfo', {}, 401)
    assert.ok(Array.isArray((await mobile('sshinfo')).keys))
    console.log('QR pairing, access checks and phone-initiated workflow passed')
    await phone.locator('.node.cmd .mobileedit').tap()
    await phone.getByLabel('CMD command').fill('echo hello')
    await button(phone, 'Save node').tap()
    await p.locator('.node.cmd').getByText('echo hello').waitFor()
    await p.locator('footer').getByText('Not run').waitFor()
    const review = await pc('state')
    const permission = {flow:'home',key:review.eventKeys.home,allow:true}
    await mobile('workflow-command',permission,403)
    await mobile('run',{flow:'home',rev:review.rev},403)
    await pc('workflow-command', permission)
    await mobile('run',{flow:'home',rev:review.rev})
    await phone.locator('footer').getByText('Completed').first().waitFor()
    await p.locator('.node.cmd').click()
    await p.getByLabel('CMD command').fill('echo updated')
    await button(p,'Save node').click()
    await p.locator('.node.cmd').getByText('echo updated').waitFor()
    await pc('workflow-command',permission,409)
    const current = await pc('state')
    await mobile('run',{flow:'home',rev:current.rev},403)
    current.flows[0].nodes[1].value='large'
    await pc('save',{flows:current.flows,rev:current.rev})
    await p.locator('.node.cmd').getByText('Find large downloads').waitFor()
    await p.locator('.node.phone').click()
    await p.locator('textarea').fill('Sent from PC')
    await button(p, 'Save node').click()
    await button(p, 'Run workflow').click()
    await phone.getByText('Sent from PC', { exact: true }).waitFor()
    await p.locator('.foot').click()
    await button(phone, 'Add node').tap()
    await button(phone, 'Notify PC').tap()
    await p.locator('.node.desktop').waitFor()
    await button(phone, 'Run').tap()
    await p
      .getByText(/Workflow update:/)
      .first()
      .waitFor()
    await phone.locator('.foot').tap()
    console.log('Two-way edits and message delivery passed')
    await button(phone, 'Workflows').tap()
    await button(phone, 'New workflow').tap()
    await phone.getByLabel('Workflow name').fill('Test flow')
    await button(phone, 'Create workflow').tap()
    await phone.locator('header').getByText('Test flow').waitFor()
    await button(phone, 'Add next node').tap()
    await button(phone, 'Delay').tap()
    await phone.locator('.node.wait').waitFor()
    await button(phone, 'Undo').tap()
    await phone.locator('.node.wait').waitFor({ state: 'detached' })
    await button(phone, 'Redo').tap()
    await phone.locator('.node.wait').waitFor()
    await button(p, 'Workflows').first().click()
    await p.getByText('Test flow', { exact: true }).click()
    await p.locator('.node.wait').waitFor()
    await button(p, 'Write to log').click()
    await p.locator('.node.log').waitFor()
    await phone.locator('.node.log').waitFor()
    await button(p, 'Phone script').click()
    await phone.locator('.node.browser').waitFor()
    await button(p, 'Run workflow').click()
    await p
      .locator('footer')
      .getByText(/Screen: 390/)
      .waitFor({ timeout: 9500 })
    console.log('PC-initiated phone script returned browser results')
    await button(phone,'Commands').tap()
    await button(phone,'Add shortcut').tap()
    await phone.getByLabel('Shortcut name').fill('Update reminder')
    await phone.getByLabel('When I tap it').selectOption('cmd:rebootcheck')
    await button(phone,'Save shortcut').tap()
    await button(phone,'Update reminder').tap()
    await button(phone,'Run Update reminder on PC').tap()
    // This shortcut ran a different workflow. Its result belongs only in that workflow.
    await phone.locator('footer').getByText(/Screen: 390/).waitFor()
    assert.equal(await phone.locator('footer').getByText(/Windows Update/).count(),0)
    await button(phone,'Workflows').tap()
    await button(phone,'Open Update reminder graph').tap()
    await phone.locator('.foot').tap()
    await phone.locator('footer').getByText(/Windows Update/).first().waitFor()
    console.log('Mobile trigger generated and run from CMD')
    const before = await pc('state')
    assert.deepEqual(await pc('state', { stamp: before.stamp }), { unchanged: true })
    await pc('save', { rev: 1, flows: before.flows }, 409)
    const invalid = structuredClone(before.flows)
    invalid[0].edges = [
      ['b', 'c'],
      ['c', 'b'],
    ]
    await pc('save', { rev: before.rev, flows: invalid }, 400)
    console.log('Workflow creation, undo, redo, invalid graph and stale save checks passed')
    const file = path.join(testDir, 'Test action.cmd')
    fs.writeFileSync(file, '@echo off\r\necho Automation test passed\r\n')
    await pc('approve', { name: 'Demo', path: file })
    await mobile('run', { action: 'script', value: 'Demo', rev: before.rev })
    async function waitForRun() {
      for (let i = 0; i < 40; i++) {
        let r = (await pc('state')).runs[0]
        if (r.status !== 'Running') return r
        await sleep(120)
      }
      throw Error('Timeout')
    }
    let result = await waitForRun()
    assert.equal(result.lines[0].text, 'Automation test passed')
    fs.appendFileSync(file, 'rem updated')
    await mobile('run', { action: 'script', value: 'Demo', rev: before.rev })
    result = await waitForRun()
    assert.equal(result.status, 'Failed')
    assert.match(result.lines[0].text, /Script changed/)
    await pc('forget', { name: 'Demo' })
    await pc('permission', { enabled: true })
    await mobile('run', { action: 'power', rev: before.rev }, 403)
    await mobile('run', { action: 'power', rev: before.rev, confirmed: true })
    assert.ok((await pc('state')).shutdown > Date.now())
    await button(p, 'Cancel shutdown').click()
    assert.equal((await mobile('state')).shutdown, 0)
    assert.equal(powerCalls, 0)
    console.log('Simulated shutdown permission, countdown and cancellation passed')
    await pc('unpair')
    await mobile('state', {}, 401)
    await phone.locator('h2').getByText('Pair your phone').waitFor()
    assert.deepEqual(errors, [])
    console.log('Approved script execution, change detection, revocation and unpair passed')
  } finally {
    await browser.close()
    server.close()
  }
}
start().catch((e) => {
  console.error(e)
  process.exit(1)
})
