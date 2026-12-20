const { createHub } = require('../build/runtime/hub.cjs'),
  fs = require('node:fs'),
  path = require('node:path')
const { server, pcKey } = createHub(
  fs.mkdtempSync(path.join(process.env.TEMP, 'AutoCmd-')),
  'build/runtime/web',
  0,
)
async function call(name, data = {}) {
  const r = await fetch('http://127.0.0.1:' + server.address().port + '/api/' + name, {
    method: 'POST',
    body: JSON.stringify(data),
    headers: { authorization: 'Bearer ' + pcKey, 'content-type': 'application/json' },
  })
  const d = await r.json()
  if (!r.ok) throw Error(d.error)
  return d
}
server.on('listening', async () => {
  try {
    const state = await call('state')
    for (const key of Object.keys(require('../src/model.js').commands)) {
      let result = await call('run', { action: 'cmd', value: key, rev: state.rev })
      while (result.runs[0].status === 'Running') {
        await new Promise((r) => setTimeout(r, 180))
        result = await call('state')
      }
      const r = result.runs[0]
      console.log(key, r.status, r.lines[0].text.length, result.usage[key])
      if (r.status !== 'Completed') process.exitCode = 1
    }
  } finally {
    server.close()
  }
})
