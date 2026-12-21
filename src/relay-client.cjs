'use strict'
const crypto = require('node:crypto')
const WebSocket = require('ws')
const endpoint = 'wss://synk-n7-relay.nawanshusharma05.workers.dev/host'
const random = () => crypto.randomBytes(32).toString('base64url')

function invitation() {
  const owner = random()
  const channel = crypto.createHash('sha256').update(owner).digest('base64url')
  return { owner, channel, key: random() }
}

// A new epoch on every host connection invalidates all earlier request envelopes,
// even following a PC restart. Each request can be accepted only once per epoch.
function connect(pair, action, changed) {
  const key = Buffer.from(pair.key, 'base64url')
  let socket,
    stopped = false,
    ready = false,
    retry,
    delay = 1000
  function setReady(value) {
    if (ready !== value) {
      ready = value
      changed()
    }
  }
  function start() {
    const epoch = random(),
      used = new Set()
    const ws = (socket = new WebSocket(endpoint, {
      headers: { 'X-Synk-Owner': pair.owner, 'X-Synk-Epoch': epoch },
      handshakeTimeout: 90000,
      maxPayload: 411000,
      perMessageDeflate: false,
    }))
    let alive = true
    const heartbeat = setInterval(() => {
      if (ws.readyState !== WebSocket.OPEN) return
      if (!alive || !ready) return ws.terminate()
      alive = false
      ws.ping()
    }, 55000)
    ws.on('pong', () => {
      alive = true
    })
    ws.on('error', () => ws.terminate())
    ws.on('close', () => {
      clearInterval(heartbeat)
      setReady(false)
      if (stopped) return
      retry = setTimeout(start, delay + Math.random() * 500)
      delay = Math.min(30000, delay * 2)
    })
    ws.on('message', async (bytes) => {
      if (stopped || ws !== socket) return
      let request
      try {
        const msg = JSON.parse(bytes)
        if (msg.ready === true) {
          delay = 1000
          setReady(true)
          return
        }
        request = msg.request
        if (!ready || typeof request !== 'string' || request.length !== 36)
          return
        const raw = Buffer.from(msg.box, 'base64url')
        const iv = raw.subarray(0, 12),
          nonce = iv.toString('base64url')
        if (raw.length < 30 || used.has(nonce)) throw Error()
        const dec = crypto.createDecipheriv('aes-256-gcm', key, iv, {
          authTagLength: 16,
        })
        dec.setAAD(Buffer.from('synk/1/request/' + epoch))
        dec.setAuthTag(raw.subarray(-16))
        const body = Buffer.concat([
          dec.update(raw.subarray(12, -16)),
          dec.final(),
        ])
        if (body.length > 300000) throw Error()
        const { name, data, token, time } = JSON.parse(body)
        if (
          !Number.isSafeInteger(time) ||
          Math.abs(Date.now() - time) > 90000 ||
          typeof name !== 'string' ||
          !/^[a-z]+$/.test(name) ||
          typeof token !== 'string' ||
          !data ||
          typeof data !== 'object'
        )
          throw Error()
        used.add(nonce)
        let result
        try {
          result = {
            status: 200,
            body: await action(name, data, token, false, true, true),
          }
        } catch (e) {
          result = {
            status: e.status || 400,
            body: { error: e.status ? e.message : 'Request failed.' },
          }
        }
        let json = JSON.stringify(result)
        if (Buffer.byteLength(json) > 3100000)
          json = JSON.stringify({
            status: 413,
            body: { error: 'Response too large.' },
          })
        const responseIV = crypto.randomBytes(12)
        const enc = crypto.createCipheriv('aes-256-gcm', key, responseIV)
        enc.setAAD(Buffer.from('synk/1/reply/' + epoch + '/' + nonce))
        const box = Buffer.concat([
          responseIV,
          enc.update(json),
          enc.final(),
          enc.getAuthTag(),
        ]).toString('base64url')
        if (ws.readyState === WebSocket.OPEN)
          ws.send(JSON.stringify({ request, box }))
        if (used.size >= 50000) ws.close()
      } catch {
        if (
          typeof request === 'string' &&
          request.length === 36 &&
          ws.readyState === WebSocket.OPEN
        )
          ws.send(JSON.stringify({ request }))
      }
    })
  }
  start()
  return {
    get ready() {
      return ready
    },
    stop() {
      stopped = true
      clearTimeout(retry)
      // Flush an authenticated phone's final disconnect acknowledgement.
      const ws = socket
      setImmediate(() => {
        if (ws.readyState === WebSocket.OPEN)
          ws.send(JSON.stringify({ retire: true }))
        ws.close()
      })
    },
  }
}
module.exports = { invitation, connect }
