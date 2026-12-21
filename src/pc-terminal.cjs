'use strict'
const crypto = require('node:crypto')
const os = require('node:os')
const path = require('node:path')

function requireAccess(ok, message = 'CMD access is not authorized.') {
  if (!ok) throw Object.assign(new Error(message), { status: 403 })
}
const secret = () => crypto.randomBytes(32).toString('base64url')
const fingerprint = (key) => crypto.createHash('sha256').update(key).digest('hex')
const dimensions = ({ cols, rows }) => ({
  cols: Number.isInteger(cols) ? Math.max(10, Math.min(300, cols)) : 80,
  rows: Number.isInteger(rows) ? Math.max(3, Math.min(120, rows)) : 24,
})

function deviceKey(encoded) {
  requireAccess(typeof encoded === 'string' && encoded.length < 200)
  const key = crypto.createPublicKey({
    key: Buffer.from(encoded, 'base64'),
    format: 'der',
    type: 'spki',
  })
  requireAccess(
    key.asymmetricKeyType === 'ec' && key.asymmetricKeyDetails.namedCurve === 'prime256v1',
  )
  return key.export({ format: 'der', type: 'spki' }).toString('base64')
}

function pcTerminal(db, changed) {
  let pending, current
  function stop() {
    pending = null
    const s = current
    if (!s) return
    current = null
    clearTimeout(s.timer)
    s.wake?.()
    try {
      s.pty.kill()
    } catch {}
    // node-pty 1.1 only disposes its ConPTY DLL worker on a final data event.
    // An idle prompt can close without sending that event.
    s.pty._agent?._conoutSocketWorker?.dispose()
    changed()
  }
  function touch(s) {
    clearTimeout(s.timer)
    s.timer = setTimeout(stop, 15000)
    s.timer.unref()
  }
  function status(pc) {
    if (!db.pair || !db.cmdKey) return null
    const id = fingerprint(db.cmdKey)
    return {
      id,
      approved: db.cmdGrant === db.pair,
      active: !!current,
      account: pc ? os.userInfo().username : undefined,
    }
  }
  function approve(p) {
    requireAccess(
      db.pair && db.cmdKey && p.id === fingerprint(db.cmdKey) && typeof p.allow === 'boolean',
      'Pairing changed. Check the phone code again.',
    )
    stop()
    db.cmdGrant = p.allow ? db.pair : null
  }
  async function handle(name, p) {
    requireAccess(
      db.cmdKey && db.pair && db.cmdGrant === db.pair,
      'Approve CMD in Devices on your PC.',
    )
    if (name === 'cmdchallenge') {
      pending = { value: secret(), until: Date.now() + 30000 }
      return { challenge: pending.value }
    }
    if (name === 'cmdopen') {
      const challenge = pending
      pending = null
      requireAccess(
        challenge &&
          challenge.until > Date.now() &&
          typeof p.signature === 'string' &&
          p.signature.length < 150,
      )
      requireAccess(
        crypto.verify(
          'sha256',
          Buffer.from('Synk CMD v1:' + challenge.value),
          { key: Buffer.from(db.cmdKey, 'base64'), format: 'der', type: 'spki' },
          Buffer.from(p.signature, 'base64'),
        ),
        'This phone key does not match. Pair again.',
      )
      stop()
      const pty = require('node-pty').spawn(
        path.join(process.env.SystemRoot, 'System32', 'cmd.exe'),
        ['/d'],
        {
          ...dimensions(p),
          cwd: os.homedir(),
          env: process.env,
          useConptyDll: true,
        },
      )
      const s = (current = { pty, id: secret(), out: '' })
      touch(s)
      pty.onData((text) => {
        if (s !== current) return
        s.out += text
        if (s.out.length > 1048576) return stop()
        s.wake?.()
      })
      pty.onExit(() => {
        if (current === s) stop()
      })
      changed()
      return { id: s.id }
    }
    const s = current
    requireAccess(s && s.id === p.id, 'Terminal session ended.')
    touch(s)
    if (name === 'cmdclose') stop()
    else if (name === 'cmdwrite') {
      requireAccess(typeof p.text === 'string' && p.text.length <= 65536)
      if (p.text) s.pty.write(p.text)
      if (p.cols && p.rows) {
        const { cols, rows } = dimensions(p)
        s.pty.resize(cols, rows)
      }
    } else if (name === 'cmdread') {
      requireAccess(!s.wake)
      if (!s.out)
        await new Promise((resolve) => {
          const timeout = setTimeout(resolve, 2000)
          s.wake = () => {
            clearTimeout(timeout)
            resolve()
          }
        })
      s.wake = null
      requireAccess(current === s, 'Terminal session ended.')
      const text = s.out.slice(0, 32768)
      s.out = s.out.slice(text.length)
      return { text }
    } else requireAccess(false)
    return { ok: true }
  }
  return { stop, status, approve, handle }
}
module.exports = { pcTerminal, deviceKey }
