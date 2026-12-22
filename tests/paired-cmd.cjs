const { createHub } = require(
  process.env.SYNK_PACKAGED_TEST ? '../build/portable/runtime/hub.cjs' : '../src/server.cjs',
)
const assert = require('node:assert/strict'),
  fs = require('node:fs'),
  crypto = require('node:crypto'),
  https = require('node:https')
const { once } = require('node:events')
// Simulate the overlay on loopback only. Never bind the real network adapters.
const ip = '100.78.32.17'
let connected = true
require('node:os').networkInterfaces = () => ({
  WiFi: [{address:'192.168.1.15',family:'IPv4'}],
  Tailscale: connected ? [{ address: ip, family: 'IPv4' }] : [],
})
const create = https.createServer
https.createServer = (...args) => {
  const server = create(...args)
  server.listen = (_port, _host, cb) =>
    require('node:net').Server.prototype.listen.call(server, 47832, '127.0.0.1', cb)
  return server
}
async function test() {
  const dir = fs.mkdtempSync('build/cmd-test-')
  let fired
  const { server, pcKey, desktopUpdate } = createHub(dir, 'build/runtime/web', 0, undefined, id => { fired=id })
  await once(server, 'listening')
  const base = 'http://127.0.0.1:' + server.address().port
  const pc = async (name, body = {}, status = 200) => {
    const res = await fetch(base + '/api/' + name, {
      method: 'POST',
      headers: { Authorization: 'Bearer ' + pcKey, 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
    const data = await res.json()
    assert.equal(res.status, status, data.error)
    return data
  }
  try {
    await pc('lan', {ip:'192.168.1.15', internet:true},400)
    const { link } = await pc('lan', { ip, internet:true })
    const cert = JSON.parse(fs.readFileSync(dir + '/phone-tls.json')).cert
    let token = ''
    const phone = (name, body = {}, status = 200) =>
      new Promise((resolve, reject) => {
        const req = https.request(
          {
            ca: cert,
            checkServerIdentity: (_, c) => require('node:tls').checkServerIdentity(ip, c),
            hostname: '127.0.0.1',
            port: 47832,
            path: '/api/' + name,
            method: 'POST',
            headers: { 'content-type': 'application/json', authorization: 'Bearer ' + token },
          },
          (res) => {
            let data = ''
            res.on('data', (b) => (data += b))
            res.on('end', () =>
              res.statusCode === status
                ? resolve(JSON.parse(data))
                : reject(Error(name + ' ' + res.statusCode + ' ' + data)),
            )
          },
        )
        req.on('error', reject)
        req.end(JSON.stringify(body))
      })
    const key = () => crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' })
    const device = key()
    const cmdKey = device.publicKey.export({ format: 'der', type: 'spki' }).toString('base64')
    token = (await phone('pair', { cmdKey, code: link.split('|')[3] })).token
    assert.equal((await phone('state')).internet,true)
    async function switchAdapter(on){
      connected=on
      for(let n=0;n<30;n++){
        if ((await pc('state')).listening===on) return
        await new Promise(resolve=>setTimeout(resolve,250))
      }
      throw Error('Adapter transition timed out')
    }
    await switchAdapter(false)
    await switchAdapter(true)
    desktopUpdate({available:[{id:'example',name:'Test workflow'}]})
    await phone('mobile',{id:'example'})
    assert.equal(fired,'example')
    console.log('PASS internet selection, adapter loss, reconnection and workflow dispatch')
    const { id } = (await pc('state')).cmd
    await phone('cmdaccess', { id, allow: true }, 403)
    await phone('cmdchallenge', {}, 403)
    await pc('cmdaccess', { id: 'stale', allow: true }, 403)
    await pc('cmdaccess', { id, allow: true })
    const sign = async (k, line) => ({
      signature: crypto
        .sign(
          'sha256',
          Buffer.from('Synk CMD v1:' + (await phone('cmdchallenge',{line})).challenge),
          k.privateKey,
        )
        .toString('base64'),
    })
    await phone('cmdopen', await sign(key()), 403)
    const once=await sign(device,'echo Synk quick test')
    const quick=await phone('cmdonce',once)
    assert.equal(quick.ok,true)
    assert.equal(quick.output,'Synk quick test')
    assert.equal((await pc('state')).cmd.active,false)
    await phone('cmdonce',once,403)
    await phone('cmdonce',await sign(device),403)
    await phone('cmdopen',await sign(device,'ver'),403)
    console.log('PASS single command, signed approval and no PTY session')
    const proof = await sign(device)
    const session = await phone('cmdopen', proof)
    await phone('cmdopen', proof, 403)
    await phone('cmdwrite', { id: 'bad', text: 'ver\r' }, 403)
    await phone('cmdwrite', { ...session, text: 'set /a 1234*567\r' })
    let output = ''
    for (let n = 0; n < 40 && !output.includes('699678'); n++)
      output += (await phone('cmdread', session)).text
    assert.match(output, /699678/)
    assert.equal((await pc('state')).cmd.active, true)
    await pc('cmdaccess', { id, allow: false })
    await phone('cmdread', session, 403)
    await phone('cmdchallenge', {}, 403)
    await pc('unpair')
    assert.equal((await pc('state')).cmd, null)
    console.log('PASS approval, wrong key, replay, interactive CMD, revocation and unpair')
  } finally {
    server.close()
    server.closeAllConnections()
  }
}
test().catch((e) => {
  console.error(e)
  process.exitCode = 1
})
