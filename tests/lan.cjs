const os = require('node:os'),
  fs = require('node:fs'),
  path = require('node:path'),
  assert = require('node:assert/strict'),
  https = require('node:https')
const { createHub } = require('../build/runtime/hub.cjs')
const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'AutoNetwork-'))
const { server, pcKey } = createHub(dir, 'build/runtime/web', 0)
server.on('listening', async () => {
  try {
    const pc = async (name, data = {}) => {
      const r = await fetch('http://127.0.0.1:' + server.address().port + '/api/' + name, {
        method: 'POST',
        body: JSON.stringify(data),
        headers: { authorization: 'Bearer ' + pcKey, 'content-type': 'application/json' },
      })
      const d = await r.json()
      if (!r.ok) throw Error(d.error)
      return d
    }
    const ip = (await pc('state')).addresses[0].ip
    const { link, image } = await pc('lan', { ip })
    if (fs.existsSync('build/Decode.class')) {
      const scanned = require('child_process').execFileSync(
        'C:/Program Files/Android/Android Studio/jbr/bin/java.exe',
        ['-cp', 'build;build/zxing.jar', 'Decode'],
        { input: Buffer.from(image.split(',')[1], 'base64') },
      )
      assert.ok(scanned.toString() === link)
      console.log('Android scanner library decoded QR accurately')
    }
    const [, addr, pin, code] = link.split('|')
    const cert = JSON.parse(fs.readFileSync(path.join(dir, 'phone-tls.json'))).cert
    assert.equal(
      pin,
      new (require('node:crypto').X509Certificate)(cert).fingerprint256
        .replaceAll(':', '')
        .toLowerCase(),
    )
    const send = (action, data, auth = '') =>
      new Promise((ok, fail) => {
        const req = https.request(
          {
            host: addr,
            port: 47832,
            path: '/api/' + action,
            method: 'POST',
            ca: cert,
            headers: { 'content-type': 'application/json', authorization: 'Bearer ' + auth },
          },
          (r) => {
            let s = ''
            r.on('data', (b) => (s += b))
            r.on('end', () => ok(JSON.parse(s)))
          },
        )
        req.on('error', fail)
        req.end(JSON.stringify(data))
      })
    const result = await send('pair', { code })
    assert.ok(result.token, result.error)
    assert.ok((await send('pair', { code })).error)
    assert.equal((await send('state', {}, result.token)).pc, false)
    assert.ok((await send('state', {}, pcKey)).error)
    await pc('unpair')
    console.log('TLS, pin, one-time pairing, phone role and disconnect passed')
  } finally {
    server.close()
  }
})
