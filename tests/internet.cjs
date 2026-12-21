const { createHub } = require(
  process.env.SYNK_PACKAGED_TEST
    ? '../build/portable/runtime/hub.cjs'
    : '../src/server.cjs',
)
const crypto = require('node:crypto')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const { once } = require('node:events')
const wait = (ms) => new Promise((r) => setTimeout(r, ms))

// Explicit integration check. Use disposable credentials and a synthetic workspace.
async function test() {
  const dir = fs.mkdtempSync('build/relay-test-')
  let hub, fired
  async function start() {
    hub = createHub(dir, 'build/runtime/web', 0, undefined, (id) => {
      fired = id
    })
    await once(hub.server, 'listening')
  }
  await start()
  async function pc(name, data = {}, status = 200) {
    const res = await fetch(
      'http://127.0.0.1:' + hub.server.address().port + '/api/' + name,
      {
        method: 'POST',
        headers: {
          Authorization: 'Bearer ' + hub.pcKey,
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(data),
      },
    )
    assert.equal(res.status, status)
    return res.json()
  }
  async function ready() {
    for (let i = 0; i < 230; i++) {
      if ((await pc('state')).listening) return
      await wait(400)
    }
    throw Error('Relay never connected')
  }
  try {
    const { link } = await pc('relay')
    const [, channel, secret, code] = link.split('|')
    await pc('pair', { code }, 401)
    await ready()
    const post = (d) =>
      fetch('https://synk-n7-relay.nawanshusharma05.workers.dev/exchange', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ channel, ...d }),
        signal: AbortSignal.timeout(30000),
      })
    let epoch = (await (await post({})).json()).epoch
    assert.ok(epoch)
    const key = Buffer.from(secret, 'base64url')
    let last,
      token = ''
    async function phone(name, data = {}, status = 200) {
      const iv = crypto.randomBytes(12)
      const enc = crypto.createCipheriv('aes-256-gcm', key, iv)
      enc.setAAD(Buffer.from('synk/1/request/' + epoch))
      const box = Buffer.concat([
        iv,
        enc.update(JSON.stringify({ time: Date.now(), name, data, token })),
        enc.final(),
        enc.getAuthTag(),
      ]).toString('base64url')
      last = { epoch, box }
      const res = await post(last)
      assert.equal(res.status, 200, name)
      const raw = Buffer.from((await res.json()).box, 'base64url')
      const dec = crypto.createDecipheriv(
        'aes-256-gcm',
        key,
        raw.subarray(0, 12),
      )
      dec.setAuthTag(raw.subarray(-16))
      dec.setAAD(
        Buffer.from('synk/1/reply/' + epoch + '/' + iv.toString('base64url')),
      )
      const result = JSON.parse(
        Buffer.concat([dec.update(raw.subarray(12, -16)), dec.final()]),
      )
      assert.equal(result.status, status, name)
      return result.body
    }
    const device = crypto.generateKeyPairSync('ec', {
      namedCurve: 'prime256v1',
    })
    const cmdKey = device.publicKey
      .export({ type: 'spki', format: 'der' })
      .toString('base64')
    token = (await phone('pair', { cmdKey, code })).token
    assert.ok(token)
    assert.equal((await post(last)).status, 400)
    const state = await phone('state')
    assert.ok(
      state.viaRelay && !state.pc && !JSON.stringify(state).includes(secret),
    )
    await phone('cmdchallenge', {}, 403)
    await phone('cmdaccess', { id: state.cmd.id, allow: true }, 403)
    await pc('cmdaccess', {id:state.cmd.id, allow:true})
    assert.ok((await phone('cmdchallenge')).challenge)
    await pc('cmdaccess', {id:state.cmd.id, allow:false})
    await phone('cmdchallenge', {}, 403)
    await phone('relaypause', { paused: true }, 403)
    hub.desktopUpdate({ available: [{ id: 'test', name: 'Synthetic flow' }] })
    await phone('mobile', { id: 'test' })
    assert.equal(fired, 'test')
    console.log(
      'PASS live encrypted pairing, replay rejection, PC permissions and phone trigger',
    )
    await pc('relaypause', { paused: true })
    await wait(1500)
    assert.equal((await post({})).status, 503)
    await pc('relaypause', { paused: false })
    await ready()
    assert.equal((await post(last)).status, 409)
    await new Promise((r) => hub.server.close(r))
    await start()
    await ready()
    const fresh = (await (await post({})).json()).epoch
    assert.ok(fresh && epoch !== fresh)
    epoch = fresh
    assert.equal((await phone('state')).paired, true)
    await phone('unpair')
    assert.equal((await pc('state')).paired, false)
    assert.ok(
      !fs.readFileSync(dir + '/workspace.json', 'utf8').includes(secret),
    )
    console.log('PASS pause, resume, restart, same pairing and revocation')
  } finally {
    hub.server.close()
    fs.rmSync(dir, { force: true, recursive: true })
  }
}
test().catch((e) => {
  console.error(e)
  process.exitCode = 1
})
