const { createHub } = require('../src/server.cjs')
const fs = require('node:fs'),
  assert = require('node:assert/strict')
const { once } = require('node:events')
const { chromium } = require('playwright')
async function main() {
  const { server, desktopUpdate, pcKey } = createHub(
    fs.mkdtempSync('build/event-ui-'),
    'build/runtime/web',
    0,
  )
  await once(server, 'listening')
  let browser
  try {
    const base = 'http://127.0.0.1:' + server.address().port
    const post = async (name, body, auth = pcKey) => {
      const res = await fetch(base + '/api/' + name, {
        method: 'POST',
        headers: { 'content-type': 'application/json', Authorization: 'Bearer ' + auth },
        body: JSON.stringify(body),
      })
      assert.equal(res.status, 200)
      return res.json()
    }
    const { link } = await post('invite', { url: 'https://test.example.ts.net' })
    const { token } = await post('pair', { code: link.split('#pair=')[1] }, '')
    desktopUpdate({
      available: [
        {
          name: 'Study mode',
          key: 'A'.repeat(64),
          id: 'preview',
          start: 0,
          nodes: ['Mobile trigger', 'Launch app'],
          links: [{ From: 0, To: 1 }],
        },
      ],
    })
    browser = await chromium.launch({ channel: 'msedge' })
    const p = await browser.newPage({
      viewport: { width: 390, height: 844 },
      hasTouch: true,
      isMobile: true,
    })
    p.setDefaultTimeout(15000)
    const errors = []
    p.on('pageerror', (e) => errors.push(e.message))
    await p.addInitScript((token) => {
      let permission = false
      const read = () => JSON.parse(localStorage.getItem('rules') || '[]')
      window.Companion = {
        reset: () => {window.switchCount = (window.switchCount || 0) + 1},
        events: () => JSON.stringify({ active: true, rules: read(), location: true, permission }),
        wifiName: () => (permission ? 'Home Wi-Fi' : ''),
        wifiPermission: () => {
          permission = true
        },
        saveEvents: (text) => {
          localStorage.setItem('rules', text)
          return true
        },
        post: async (id, action, body) => {
          const result = await fetch('/api/' + action, {
            method: 'POST',
            headers: { Authorization: 'Bearer ' + token, 'content-type': 'application/json' },
            body,
          })
          window.receiveResult(id, result.status, await result.text())
        },
      }
    }, token)
    const tap = (name) => p.getByRole('button', { name, exact: true }).tap()
    const shot = async (name) => {
      await p.waitForTimeout(700)
      assert.ok(
        await p.evaluate(() =>
          [...document.querySelectorAll('dialog[open],.flow-home')].every(
            (el) => el.scrollWidth <= el.clientWidth + 1,
          ),
        ),
      )
      await p.screenshot({ path: 'build/preview-' + name + '.png' })
    }
    let offline = true
    await p.route('**/api/state', route=>offline ? route.fulfill({status:503,json:{error:'Offline'}}) : route.continue())
    await p.goto(base)
    await p.getByText('PC offline',{exact:true}).waitFor()
    assert.equal(await p.getByText('Pair again').count(),0)
    const switchPC = p.getByRole('button', { name: 'Switch PC', exact: true })
    const rect = await switchPC.boundingBox()
    assert.ok(Math.abs(rect.x + rect.width/2 - 195) < 2 && rect.y > 700 && rect.y + rect.height <= 844)
    await shot('offline')
    await tap('Switch PC')
    await tap('Cancel')
    assert.equal(await p.evaluate(()=>window.switchCount || 0),0)
    await tap('Switch PC')
    await tap('Switch and pair')
    assert.equal(await p.evaluate(()=>window.switchCount),1)
    await tap('Cancel')
    offline=false
    await tap('Retry now')
    await p.locator('.flow-name').first().waitFor()
    let polls = 0
    p.on('request', req => { if (req.url().endsWith('/api/state')) polls++ })
    const visibility = hidden => p.evaluate(value => {
      Object.defineProperty(document, 'hidden', { configurable: true, value })
      document.dispatchEvent(new Event('visibilitychange'))
    }, hidden)
    await visibility(true)
    await p.waitForTimeout(2800)
    assert.equal(polls, 0, 'Hidden phone must not poll the hub')
    await visibility(false)
    await p.waitForTimeout(1750)
    assert.equal(polls, 2, 'Resume once and schedule only one polling loop')
    console.log('PASS background idle and foreground polling')
    await shot('flows-home')
    assert.equal(await p.locator('.action-strip').count(),0)
    await tap('Open PC check-in graph')
    await tap('Add node')
    await tap('Run command')
    await p.getByLabel('CMD command').fill('ver')
    await tap('Close')
    assert.equal((await post('state',{})).flows[0].nodes.length,4)
    await tap('Back to flows')
    await tap('Run PC check-in')
    await p
      .locator('.flow-name')
      .getByText(/Completed/)
      .waitFor()
    assert.equal(await p.locator('.flow-home').count(), 1)
    await tap('Open PC check-in graph')
    await p.locator('footer').getByText('Completed').waitFor()
    await tap('Add node')
    await tap('Run script')
    assert.equal(await p.locator('.node.script').count(),0)
    await tap('Close')
    await tap('Back to flows')
    await tap('Open Study mode graph')
    await p.locator('.pc-steps').getByText('Launch app').waitFor()
    await tap('Close')
    await tap('Add trigger')
    await tap('Join Wi-Fi')
    assert.ok(await p.getByRole('button', { name: 'Enable trigger' }).isDisabled())
    await tap('Allow Wi-Fi detection')
    await tap('Use Home Wi-Fi')
    await tap('PC check-in')
    await shot('wifi-event')
    await tap('Enable trigger')
    await tap('Add trigger')
    await tap('Study mode')
    await tap('Enable trigger')
    await shot('event-saved')
    await p.locator('.event-title').first().tap()
    await p.locator('.flow-start strong').getByText('Join Wi-Fi · Home Wi-Fi').waitFor()
    await tap('Back to flows')
    await p.locator('.event-title').last().tap()
    await p.locator('.pc-steps').waitFor()
    await tap('Close')
    await tap('Manage Charger connected for Study mode')
    await tap('Pause')
    await p.getByText('Paused', { exact: true }).waitFor()
    await p.setViewportSize({ width: 320, height: 660 })
    await shot('small-home')
    await tap('Manage Charger connected for Study mode')
    await tap('Remove')
    assert.equal(await p.locator('.event-title').count(), 1)
    const state = await post('state', {})
    state.flows[0].nodes[1].value = 'large'
    await post('save', { rev: state.rev, flows: state.flows })
    await p.getByText('Review', { exact: true }).waitFor()
    await p.locator('.event-title').tap()
    assert.ok(await p.getByRole('button', { name: 'Save and enable' }).isDisabled())
    await tap('Remove')
    await p.setViewportSize({ width: 390, height: 844 })
    for (const [index, page] of [[1, 'devices'], [2, 'cmd'], [0, 'flows']]) {
      const item = p.locator('.handset > nav button').nth(index)
      await item.tap()
      const pane = p.locator(index ? '.page-' + page : '.flow-home')
      await pane.waitFor()
      assert.equal(await item.getAttribute('aria-current'), 'page')
      assert.equal(await pane.evaluate(el => getComputedStyle(el).animationName), 'synk-page')
      await shot('mobile-' + page)
    }
    assert.equal(await p.locator('.handset > nav button').count(), 4)
    assert.equal(await p.locator('.recent').count(), 0)
    await tap('Delete PC check-in')
    await tap('Delete workflow')
    await p.locator('.flow-name').filter({hasText:'PC check-in'}).waitFor({state:'detached'})
    await p.reload()
    await tap('Add trigger')
    assert.equal((await post('state',{})).flows.length,0)
    await tap('Charger disconnected')
    await tap('Custom command')
    await p.getByLabel('Workflow name').fill('Check Windows')
    await p.getByLabel('CMD command').fill('ver')
    await shot('quick-trigger')
    await tap('Save for PC approval')
    await p.getByRole('button',{name:'Run Check Windows'}).waitFor()
    await p.locator('.event-title').waitFor()
    const runner = p.getByRole('button',{name:'Run Check Windows'})
    assert.ok(await runner.isDisabled())
    const pc = await browser.newPage()
    pc.setDefaultTimeout(15000)
    await pc.goto(base+'/#pc='+pcKey+'&panel=devices')
    await pc.locator('.command-review pre').getByText('ver').waitFor()
    await pc.getByRole('button',{name:'Approve workflow commands'}).click()
    await pc.getByRole('button',{name:'Revoke workflow access'}).waitFor()
    await p.locator('.run-now:enabled[aria-label="Run Check Windows"]').waitFor()
    await runner.tap()
    await p.locator('.flow-name').getByText(/Completed/).waitFor()
    await pc.getByRole('button',{name:'Revoke workflow access'}).click()
    await p.locator('.run-now:disabled[aria-label="Run Check Windows"]').waitFor()
    await pc.close()
    console.log('PASS custom workflow command, PC approval, execution and revocation')
    await tap('Delete Check Windows')
    await tap('Delete workflow')
    await p.locator('.event-title').waitFor({state:'detached'})
    assert.equal((await post('state',{})).flows.length,0)
    await tap('Commands')
    assert.equal(await p.locator('.cmd-tool,.quickcmd').count(), 0)
    await tap('Add command')
    await p.getByLabel('Command name').fill('Local test')
    await p.getByLabel('CMD command').fill('echo hello')
    await tap('Save command')
    await tap('Options for Local test')
    await tap('Edit Local test')
    await p.getByLabel('CMD command').fill('echo changed')
    await tap('Save command')
    await p.reload()
    await tap('Commands')
    await p.getByText('echo changed',{exact:true}).waitFor()
    assert.ok(await p.getByRole('button',{name:'Run Local test'}).isDisabled())
    await shot('saved-cmd')
    await tap('Options for Local test')
    await tap('Delete Local test')
    await tap('Delete')
    await p.getByText('No saved commands').waitFor()
    console.log('PASS create, edit, persist, gate and delete local commands')
    await tap("Settings")
    await tap("Dark")
    assert.equal(await p.locator("html").getAttribute("data-theme"),"dark")
    await shot("dark-settings")
    await p.reload()
    await tap("Settings")
    assert.equal(await p.locator("html").getAttribute("data-theme"),"dark")
    await tap('Devices')
    await shot('dark-devices')
    await tap('Workflows')
    await tap('Add trigger')
    await shot('dark-trigger')
    await tap('Close')
    await tap('Settings')
    await tap("Light")
    assert.equal(await p.locator("html").getAttribute("data-theme"),"light")
    assert.deepEqual(errors, [])
    console.log('PASS mobile home, run, graph views, Wi-Fi permission, stale trigger, pause and removal')
  } finally {
    await browser?.close()
    server.close()
  }
}
main().catch((e) => {
  console.error(e)
  process.exitCode = 1
})
